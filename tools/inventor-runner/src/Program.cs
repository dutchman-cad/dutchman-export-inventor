using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;

namespace Dutchman.Export.Runner
{
    /// <summary>dutchman-inventor-runner.exe: no window and no arguments. Its settings.json lies beside it, and a file
    /// `stop` in the base folder ends it between two jobs.</summary>
    public static class Program
    {
        public static int Main()
        {
            bool first;
            using (Mutex one = new Mutex(true, "Local\\DutchmanInventorRunner", out first))
            {
                if (!first) return 3; // it runs already
                Settings settings;
                try
                {
                    settings = Settings.Read(Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "settings.json"));
                    Directory.CreateDirectory(settings.Base);
                }
                catch (Exception why)
                {
                    Console.Error.WriteLine("error: " + why.Message);
                    return 2;
                }
                Run(settings);
                GC.KeepAlive(one);
                return 0;
            }
        }

        private static void Run(Settings settings)
        {
            Beat beat = new Beat();
            Desktop desktop = new Desktop();
            BatchExporter exporter = new BatchExporter(settings.Exporter);
            InventorHost inventor = new InventorHost(settings.Inventor, new InteropConstants(settings.Interop));
            Runner runner = new Runner(settings, inventor, exporter, desktop, beat);
            int own;
            using (Process process = Process.GetCurrentProcess()) own = process.Id;
            Watch watch = new Watch(beat, desktop, exporter, settings.Base, own, runner.Log);
            string stop = Path.Combine(settings.Base, "stop");
            if (File.Exists(stop)) File.Delete(stop);
            runner.Log("runner started");
            Thread worker = new Thread(delegate() { Work(runner, stop); });
            worker.SetApartmentState(ApartmentState.STA);
            worker.IsBackground = true;
            worker.Start();
            while (!worker.Join(2000))
            {
                try { watch.Tick(); }
                catch (Exception why) { runner.Log("watch: " + why); }
            }
            File.Delete(Path.Combine(settings.Base, "heartbeat.json"));
            File.Delete(stop);
            runner.Log("runner stopped");
        }

        private static void Work(Runner runner, string stop)
        {
            Patience.Register();
            double asked = 0;
            while (!File.Exists(stop))
            {
                try
                {
                    if (runner.Once()) continue;
                    if (Clock.Now() - asked >= 10)
                    {
                        runner.Idle();
                        asked = Clock.Now();
                    }
                }
                catch (Exception why) { runner.Log("runner error: " + why); }
                Thread.Sleep(1000);
            }
        }
    }
}
