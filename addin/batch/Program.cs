using System;
using System.IO;
using Inventor;
using Path = System.IO.Path;

namespace Dutchman.Export.Inv
{
    /// <summary>
    /// A command-line entry point for tests: attach to the Inventor that is already running, open one part (hidden),
    /// export it, and close only that document.
    ///   dutchman-export-inventor-batch.exe DOCUMENT.ipt|DOCUMENT.iam OUT-BASE [--emit]
    /// writes OUT-BASE.model.json (and with --emit the script via the module program).
    /// It never starts or quits Inventor and never closes a document it did not open.
    /// </summary>
    public static class Program
    {
        // .NET 8 has no Marshal.GetActiveObject. Resolve the ProgID and query
        // the Windows running object table; PreserveSig=false converts HRESULTs
        // to exceptions, matching the Framework attach failure path.
#if NET8_0_OR_GREATER
        [System.Runtime.InteropServices.DllImport("ole32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, PreserveSig = false)]
        private static extern void CLSIDFromProgID(string progId, out Guid clsid);
        [System.Runtime.InteropServices.DllImport("oleaut32.dll", PreserveSig = false)]
        private static extern void GetActiveObject(ref Guid clsid, IntPtr reserved,
            [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.IUnknown)] out object value);
#endif
        private static object ActiveInventor()
        {
#if NET8_0_OR_GREATER
            Guid clsid;
            CLSIDFromProgID("Inventor.Application", out clsid);
            object value;
            GetActiveObject(ref clsid, IntPtr.Zero, out value);
            return value;
#else
            return System.Runtime.InteropServices.Marshal.GetActiveObject("Inventor.Application");
#endif
        }

        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.Error.WriteLine("usage: dutchman-export-inventor-batch DOCUMENT.ipt|DOCUMENT.iam OUT-BASE [--emit]");
                return 2;
            }
            string part = Path.GetFullPath(args[0]);
            string outBase = Path.GetFullPath(args[1]);
            bool emit = args.Length > 2 && args[2] == "--emit";
            Inventor.Application app;
            try
            {
                app = (Inventor.Application)ActiveInventor();
            }
            catch (Exception)
            {
                Console.Error.WriteLine("error: Inventor is not running");
                return 3;
            }
            Document doc = null;
            bool weOpened = false;
            Progress.Sink = step => { Console.Error.WriteLine("progress: " + step); Console.Error.Flush(); };
            string operation = "Application.Documents enumeration";
            try
            {
                foreach (Document d in app.Documents)
                {
                    if (string.Equals(d.FullFileName, part, StringComparison.OrdinalIgnoreCase)) { doc = d; break; }
                }
                if (doc == null)
                {
                    operation = "Documents.Open(FullDocumentName, OpenVisible=false): " + part; Progress.Report(operation);
                    // Silent: a missing reference must fail the open, not wait on a hidden
                    // resolve-file dialog until the runner's time limit.
                    bool silent = app.SilentOperation;
                    app.SilentOperation = true;
                    try { doc = app.Documents.Open(part, false); }
                    finally { app.SilentOperation = silent; }
                    weOpened = true;
                }
                // The runner keeps every document this open loaded as its own.
                operation = "Document.AllReferencedDocuments"; Progress.Report(operation);
                foreach (Document referenced in doc.AllReferencedDocuments)
                    Console.WriteLine("refdoc " + referenced.FullFileName);
                operation = "Document.DocumentType"; Progress.Report(operation);
                DocumentTypeEnum type = doc.DocumentType;
                if (type != DocumentTypeEnum.kPartDocumentObject && type != DocumentTypeEnum.kAssemblyDocumentObject)
                {
                    Console.Error.WriteLine("error: not a part or assembly document");
                    return 4;
                }
                string script = outBase + ExportService.ScriptSuffix;
                operation = "ExportService: " + part; Progress.Report(operation);
                ExportResult r = emit ? ExportService.Export(app, doc, script) : ExportService.ExportModel(app, doc, script);
                Console.WriteLine("model " + r.ModelPath);
                foreach (string m in r.Messages) Console.WriteLine("note " + m);
                if (r.Validated.HasValue) Console.WriteLine("validated " + (r.Validated.Value ? "true" : "false"));
                return emit && !r.Emitted ? 5 : 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("error: " + operation + ": " + ex.ToString());
                return 1;
            }
            finally
            {
                if (weOpened && doc != null)
                {
                    try { doc.Close(true); }
                    catch (Exception ex) { Console.Error.WriteLine("error: Document.Close(SkipSave=true): " + part + ": " + ex.ToString()); }
                }
            }
        }
    }
}
