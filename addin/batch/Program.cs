using System;
using System.Collections.Generic;
using System.IO;
using Inventor;
using Path = System.IO.Path;

namespace Dutchman.Export.Inv
{
    /// <summary>
    /// A command-line entry point for tests: attach to the Inventor that is already running, open one part (hidden),
    /// export it, and close only that document.
    ///   dutchman-export-inventor-batch.exe DOCUMENT.ipt|DOCUMENT.iam OUT-BASE [--emit] [--check-state]
    /// writes OUT-BASE.model.json (and with --emit the script via the module program).
    /// --check-state is for our own test runs: it also writes OUT-BASE.state.json, which says whether the export left the
    /// design unchanged. It refuses a document that is already open. See docs/state-check.md.
    /// It never starts or quits Inventor and never closes a document it did not open.
    /// </summary>
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            bool emit = false, checkState = false, known = true;
            for (int i = 2; i < args.Length; i++)
            {
                if (args[i] == "--emit") emit = true;
                else if (args[i] == "--check-state") checkState = true;
                else known = false; // a mistyped switch must not look like a run that made the check
            }
            if (args.Length < 2 || !known)
            {
                Console.Error.WriteLine("usage: dutchman-export-inventor-batch DOCUMENT.ipt|DOCUMENT.iam OUT-BASE [--emit] [--check-state]");
                return 2;
            }
            string part = Path.GetFullPath(args[0]);
            string outBase = Path.GetFullPath(args[1]);
            Inventor.Application app;
            try
            {
                app = (Inventor.Application)System.Runtime.InteropServices.Marshal.GetActiveObject("Inventor.Application");
            }
            catch (Exception)
            {
                Console.Error.WriteLine("error: Inventor is not running");
                return 3;
            }
            Document doc = null;
            bool weOpened = false;
            HashSet<string> alreadyOpen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Progress.Sink = step => { Console.Error.WriteLine("progress: " + step); Console.Error.Flush(); };
            string operation = "Application.Documents enumeration";
            try
            {
                foreach (Document d in app.Documents)
                {
                    alreadyOpen.Add(d.FullFileName);
                    if (string.Equals(d.FullFileName, part, StringComparison.OrdinalIgnoreCase)) doc = d;
                }
                if (checkState && doc != null) return NotFresh(part);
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
                string reused = null;
                foreach (Document referenced in doc.AllReferencedDocuments)
                {
                    Console.WriteLine("refdoc " + referenced.FullFileName);
                    if (alreadyOpen.Contains(referenced.FullFileName)) reused = referenced.FullFileName;
                }
                if (checkState && reused != null) return NotFresh(reused);
                operation = "Document.DocumentType"; Progress.Report(operation);
                DocumentTypeEnum type = doc.DocumentType;
                if (type != DocumentTypeEnum.kPartDocumentObject && type != DocumentTypeEnum.kAssemblyDocumentObject)
                {
                    Console.Error.WriteLine("error: not a part or assembly document");
                    return 4;
                }
                string script = outBase + ExportService.ScriptSuffix;
                operation = "ExportService: " + part; Progress.Report(operation);
                Func<ExportResult> export = delegate {
                    return emit ? ExportService.Export(app, doc, script) : ExportService.ExportModel(app, doc, script); };
                ExportResult r = checkState ? StateCheck.Run(app, doc, outBase, export, Console.WriteLine) : export();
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

        // An earlier export of a document that stayed open would count as part of its state.
        private static int NotFresh(string path)
        {
            Console.Error.WriteLine("error: the state check needs a freshly opened document, and this one was already open: " + path);
            return 6;
        }
    }
}
