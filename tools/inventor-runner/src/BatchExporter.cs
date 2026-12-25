using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Dutchman.Export.Runner
{
    /// <summary>Runs dutchman-export-inventor-batch.exe for one design. It is a program of its own, so each export takes the
    /// exporter that is installed now, and one that hangs can be stopped without Inventor.</summary>
    public sealed class BatchExporter : IExporter
    {
        private readonly string _program;
        private readonly object _lock = new object();
        private Process _now;
        private bool _stopped;

        public BatchExporter(string program) { _program = program; }

        public static string ResultPath(string outBase) { return outBase + ".runner.json"; }

        public ExportOutcome Run(string document, string outBase, double maxSteps)
        {
            if (!File.Exists(_program)) throw new Refused("the exporter isn't installed");
            string result = ResultPath(outBase);
            File.Delete(result); // of an earlier run that made nothing else
            List<string> args = new List<string>(new string[] { document, outBase, "--emit", "--save", "--result", result });
            if (!double.IsInfinity(maxSteps))
            {
                args.Add("--max-steps");
                args.Add(((long)Math.Min(maxSteps, 1000000)).ToString());
            }
            ProcessStartInfo start = new ProcessStartInfo(_program, Line(args));
            start.UseShellExecute = false;
            start.CreateNoWindow = true;
            start.RedirectStandardError = true;
            start.RedirectStandardOutput = true;
            string last = "";
            int code;
            using (Process process = new Process())
            {
                process.StartInfo = start;
                process.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs line) {
                    if (line.Data != null && line.Data.Trim().Length > 0) last = line.Data.Trim();
                };
                process.OutputDataReceived += delegate(object sender, DataReceivedEventArgs line) { };
                lock (_lock)
                {
                    _stopped = false;
                    process.Start();
                    _now = process;
                }
                process.BeginErrorReadLine();
                process.BeginOutputReadLine();
                process.WaitForExit();
                lock (_lock) _now = null;
                code = process.ExitCode;
            }
            if (_stopped) return Failed("the export was stopped");
            if (!File.Exists(result)) return Failed("the exporter stopped (code " + code + "): " + (last.Length > 0 ? last : "it gave no reason"));
            try
            {
                ExportOutcome outcome = Outcome(Folders.ReadJson(result));
                if (outcome.TooLarge) File.Delete(result);
                return outcome;
            }
            catch (FormatException why) { return Failed("the exporter's answer can't be read: " + why.Message); }
        }

        private static ExportOutcome Failed(string why)
        {
            ExportOutcome outcome = new ExportOutcome();
            outcome.Error = why;
            return outcome;
        }

        /// <summary>What the batch exporter wrote with --result.</summary>
        public static ExportOutcome Outcome(JObj said)
        {
            ExportOutcome outcome = new ExportOutcome();
            outcome.Steps = Whole(said.Get("steps"));
            outcome.Bodies = Whole(said.Get("bodies"));
            outcome.Unsupported = Whole(said.Get("unsupported"));
            outcome.Matches = said.Get("matches") as bool?;
            outcome.TooLarge = Equals(said.Get("too_large"), true);
            outcome.Model = said.Get("model") as string;
            outcome.Design = said.Get("sc") as string;
            outcome.Error = said.Get("error") as string;
            outcome.Note = said.Get("note") as string;
            return outcome;
        }

        private static int? Whole(object value) { return value is double ? (int?)(int)(double)value : null; }

        /// <summary>The arguments as Windows splits them again. A path has no quote in it.</summary>
        public static string Line(IEnumerable<string> args)
        {
            List<string> quoted = new List<string>();
            foreach (string arg in args)
            {
                if (arg.IndexOf('"') >= 0) throw new Refused("a path can't have a quote in it");
                int slashes = arg.Length - arg.TrimEnd('\\').Length; // before the closing quote, these count twice
                quoted.Add("\"" + arg + new string('\\', slashes) + "\"");
            }
            return string.Join(" ", quoted.ToArray());
        }

        public void Stop()
        {
            lock (_lock)
            {
                if (_now == null) return;
                _stopped = true;
                try
                {
                    // With what it started: the exporter's program, and SolidCraft.
                    ProcessStartInfo end = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/T /F /PID " + _now.Id);
                    end.UseShellExecute = false;
                    end.CreateNoWindow = true;
                    using (Process killer = Process.Start(end)) killer.WaitForExit(30000);
                }
                catch (Win32Exception) { }
                catch (InvalidOperationException) { } // it has just ended
            }
        }
    }
}
