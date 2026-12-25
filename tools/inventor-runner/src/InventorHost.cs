using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Dutchman.Export.Runner
{
    /// <summary>Reads Inventor's constants from the file that is installed with it.</summary>
    public sealed class InteropConstants : IConstants
    {
        private readonly string _path;
        private Assembly _file;

        public InteropConstants(string path) { _path = path; }

        public int Value(string type, string name)
        {
            if (_file == null)
            {
                if (string.IsNullOrEmpty(_path) || !File.Exists(_path)) throw new Refused("the file with Inventor's constants wasn't found: install the runner again");
                _file = Assembly.LoadFrom(_path);
            }
            Type found = _file.GetType("Inventor." + type);
            if (found == null || !found.IsEnum || !Enum.IsDefined(found, name)) throw new Refused("this Inventor has no " + type + "." + name);
            return Convert.ToInt32(Enum.Parse(found, name));
        }
    }

    /// <summary>The Inventor that is open on this computer. Late-bound, see PartBuilder. It never saves a document that it
    /// opened: the only thing it saves is a new made-up part.</summary>
    public sealed class InventorHost : IInventor
    {
        public const string ProcessName = "Inventor";
        private const double StartSeconds = 10 * 60;

        private readonly string _program;
        private readonly IConstants _names;
        private dynamic _app;
        private int _pid;

        [DllImport("ole32.dll", CharSet = CharSet.Unicode)] private static extern int CLSIDFromProgID(string name, out Guid id);
        [DllImport("oleaut32.dll")] private static extern int GetActiveObject(ref Guid id, IntPtr nothing, [MarshalAs(UnmanagedType.IUnknown)] out object found);

        public InventorHost(string program, IConstants names)
        {
            _program = program;
            _names = names;
        }

        public int Pid { get { return _pid; } }

        public bool Alive() { return _pid != 0 && Desktop.Inventors().Contains(_pid); }

        public void Connect(bool mayStart)
        {
            List<int> open = Desktop.Inventors();
            if (open.Count > 1) throw new Refused("Inventor is open more than once: close all but one");
            if (_app != null && open.Count == 1 && open[0] == _pid) return;
            _app = null;
            _pid = 0;
            if (open.Count == 0)
            {
                if (!mayStart) throw new Refused("Inventor isn't open");
                if (string.IsNullOrEmpty(_program) || !File.Exists(_program)) throw new Refused("Inventor.exe wasn't found: install the runner again");
                using (Process.Start(new ProcessStartInfo(_program) { UseShellExecute = true })) { }
            }
            double until = Clock.Now() + StartSeconds;
            string why = "it gave no reason";
            while (Clock.Now() < until)
            {
                try
                {
                    if (Attach()) return;
                }
                catch (COMException problem) { why = problem.Message.Trim(); } // it is still starting
                catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException problem) { why = problem.Message; }
                _app = null;
                _pid = 0;
                Clock.Sleep(3000);
                if (Desktop.Inventors().Count == 0 && Clock.Now() > until - StartSeconds + 60) throw new Refused("Inventor ended while it was starting");
            }
            throw new Refused("Inventor doesn't answer, so a person has to look at it. It may ask for a sign-in, or whether an add-in may be loaded (" + why + ")");
        }

        private bool Attach()
        {
            Guid id;
            object found;
            if (CLSIDFromProgID("Inventor.Application", out id) != 0) throw new Refused("Windows doesn't know Inventor: start Inventor once by hand");
            if (GetActiveObject(ref id, IntPtr.Zero, out found) != 0 || found == null) return false;
            dynamic app = found;
            int count = (int)app.Documents.Count; // answers only when Inventor is ready
            int pid = Desktop.ProcessOf(new IntPtr(Convert.ToInt64((object)app.MainFrameHWND)));
            if (pid == 0 || count < 0) return false;
            _app = app;
            _pid = pid;
            return true;
        }

        /// <summary>Let go of what a read left behind. Inventor has crashed when a part was closed while somebody still held
        /// something of it.</summary>
        private static void Release()
        {
            for (int i = 0; i < 2; i++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
            }
        }

        public string Version()
        {
            try { return (string)_app.SoftwareVersion.DisplayVersion; }
            finally { Release(); }
        }

        public List<OpenDocument> Documents()
        {
            try { return ReadDocuments(); }
            finally { Release(); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private List<OpenDocument> ReadDocuments()
        {
            List<OpenDocument> found = new List<OpenDocument>();
            dynamic documents = _app.Documents;
            for (int i = 1; i <= (int)documents.Count; i++)
            {
                dynamic document = documents[i];
                OpenDocument each = new OpenDocument();
                each.Key = KeyOf(document);
                each.Title = each.Saved ? Path.GetFileName(each.Key) : each.Key.Substring(4);
                each.Dirty = (bool)document.Dirty;
                try { each.HasWindow = (int)document.Views.Count > 0; }
                catch (COMException) { each.HasWindow = true; }
                catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { each.HasWindow = true; }
                found.Add(each);
            }
            return found;
        }

        private static string KeyOf(dynamic document)
        {
            string path = (string)document.FullFileName;
            return string.IsNullOrEmpty(path) ? "new:" + (string)document.DisplayName : path;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private dynamic Find(string key)
        {
            dynamic documents = _app.Documents;
            for (int i = 1; i <= (int)documents.Count; i++)
            {
                dynamic document = documents[i];
                if (string.Equals((string)KeyOf(document), key, StringComparison.OrdinalIgnoreCase)) return document;
            }
            return null;
        }

        public string Look(string key)
        {
            try { return ReadLook(key); }
            catch (COMException) { return null; }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { return null; }
            finally { Release(); }
        }

        /// <summary>The version of the shape, and the names and values that a person can change without changing the shape.
        /// What can't be read makes the whole look unknown, and then a changed document counts as changed by hand.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private string ReadLook(string key)
        {
            dynamic document = Find(key);
            if (document == null) return null;
            StringBuilder look = new StringBuilder();
            dynamic definition = document.ComponentDefinition;
            dynamic parameters = definition.Parameters;
            if (key.EndsWith(".iam", StringComparison.OrdinalIgnoreCase))
            {
                dynamic occurrences = definition.Occurrences;
                for (int i = 1; i <= (int)occurrences.Count; i++) look.Append((string)occurrences[i].Name).Append('\n');
                dynamic box = definition.RangeBox;
                foreach (dynamic corner in new object[] { box.MinPoint, box.MaxPoint })
                    look.Append(Fields.Plain((double)corner.X)).Append(' ').Append(Fields.Plain((double)corner.Y)).Append(' ')
                        .Append(Fields.Plain((double)corner.Z)).Append('\n');
            }
            else
            {
                look.Append((string)definition.ModelGeometryVersion).Append('\n');
                dynamic features = definition.Features;
                for (int i = 1; i <= (int)features.Count; i++) look.Append((string)features[i].Name).Append((bool)features[i].Suppressed ? "-\n" : "+\n");
                for (int i = 1; i <= (int)definition.Sketches.Count; i++)
                    look.Append((string)definition.Sketches[i].Name).Append(' ').Append((int)definition.Sketches[i].SketchEntities.Count).Append('\n');
            }
            for (int i = 1; i <= (int)parameters.Count; i++)
                look.Append((string)parameters[i].Name).Append('=').Append((string)parameters[i].Expression).Append('\n');
            return look.ToString();
        }

        public int? Open(string path)
        {
            try { return OpenNow(path); }
            finally { Release(); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int? OpenNow(string path)
        {
            dynamic document = _app.Documents.Open(path, true);
            if (document == null) throw new Refused("Inventor didn't open it");
            try
            {
                int steps = (int)document.ComponentDefinition.Features.Count;
                if (!path.EndsWith(".iam", StringComparison.OrdinalIgnoreCase)) return steps;
                dynamic parts = document.AllReferencedDocuments;
                for (int i = 1; i <= (int)parts.Count; i++) steps += (int)parts[i].ComponentDefinition.Features.Count;
                return steps;
            }
            catch (COMException) { return null; }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { return null; }
        }

        public void Close(string key)
        {
            try { CloseNow(key); }
            finally { Release(); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CloseNow(string key)
        {
            dynamic document = Find(key);
            if (document != null) document.Close(true); // true: without saving
        }

        public void Quiet(bool on) { _app.SilentOperation = on; }

        public BuildResult Build(BuildPlan plan, string path)
        {
            try { return new PartBuilder((object)_app, _names).Build(plan, path); }
            finally { Release(); }
        }

        public void Quit()
        {
            _app.Quit();
            _app = null;
            Release();
        }
    }
}
