using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Inventor;
using Path = System.IO.Path;
using File = System.IO.File;

namespace Dutchman.Export.Inv
{
    /// <summary>
    /// A command-line entry point for tests: attach to the Inventor that is already running, open one part (hidden),
    /// export it, and close only that document.
    ///   dutchman-export-inventor-batch.exe DOCUMENT.ipt|DOCUMENT.iam OUT-BASE [--emit] [--save] [--max-steps N] [--result FILE]
    /// writes OUT-BASE.model.json (and with --emit the script via the module program, with --save also the .sc design).
    /// --max-steps leaves a design with more features alone (exit code 6). --result writes what happened as JSON, for
    /// tools/inventor-runner.
    /// It never starts or quits Inventor and never closes a document it did not open.
    /// </summary>
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.Error.WriteLine("usage: dutchman-export-inventor-batch DOCUMENT.ipt|DOCUMENT.iam OUT-BASE [--emit] [--save] [--max-steps N] [--result FILE]");
                return 2;
            }
            string part = Path.GetFullPath(args[0]);
            string outBase = Path.GetFullPath(args[1]);
            bool emit = false, save = false;
            int maxSteps = int.MaxValue;
            string resultPath = null;
            for (int i = 2; i < args.Length; i++)
            {
                if (args[i] == "--emit") emit = true;
                else if (args[i] == "--save") emit = save = true;
                else if (args[i] == "--result" && i + 1 < args.Length) resultPath = Path.GetFullPath(args[++i]);
                else if (args[i] == "--max-steps" && i + 1 < args.Length && int.TryParse(args[i + 1], out maxSteps) && maxSteps > 0) i++;
                else
                {
                    Console.Error.WriteLine("error: unknown or incomplete option " + args[i]);
                    return 2;
                }
            }
            JObj said = new JObj();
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
                    said.Add("error", "not a part or assembly document");
                    return 4;
                }
                if (resultPath != null || maxSteps != int.MaxValue)
                {
                    operation = "Features.Count and SurfaceBody.RangeBox"; Progress.Report(operation);
                    int steps = Describe(doc, said);
                    if (steps > maxSteps)
                    {
                        said.Add("too_large", true);
                        // Let go of what was read before the document is closed, as ExportService does.
                        for (int i = 0; i < 2; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
                        Console.WriteLine("note more than " + maxSteps + " steps: " + steps);
                        return 6;
                    }
                }
                string script = outBase + ExportService.ScriptSuffix;
                operation = "ExportService: " + part; Progress.Report(operation);
                ExportResult r = emit ? ExportService.Export(app, doc, script) : ExportService.ExportModel(app, doc, script);
                Console.WriteLine("model " + r.ModelPath);
                foreach (string m in r.Messages) Console.WriteLine("note " + m);
                if (r.Validated.HasValue) Console.WriteLine("validated " + (r.Validated.Value ? "true" : "false"));
                Count(r.Model, said);
                said.Add("model", Path.GetFileName(r.ModelPath)).Add("matches", r.Validated.HasValue ? (object)r.Validated.Value : null);
                if (emit && !r.Emitted) said.Add("error", r.Messages.Count > 0 ? string.Join("; ", r.Messages.ToArray()) : "no script was made");
                else if (save)
                {
                    operation = "ExportService.SaveDesign: " + part; Progress.Report(operation);
                    string sentence = ExportService.SaveDesign(r.ScriptPath);
                    if (File.Exists(outBase + ".sc")) said.Add("sc", Path.GetFileName(outBase) + ".sc");
                    else said.Add("note", sentence);
                    Console.WriteLine("design " + sentence.Replace("\n", " "));
                }
                return emit && !r.Emitted ? 5 : 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("error: " + operation + ": " + ex.ToString());
                said.Add("error", ex.Message);
                return 1;
            }
            finally
            {
                if (weOpened && doc != null)
                {
                    try { doc.Close(true); }
                    catch (Exception ex) { Console.Error.WriteLine("error: Document.Close(SkipSave=true): " + part + ": " + ex.ToString()); }
                }
                if (resultPath != null) File.WriteAllText(resultPath, Json.Write(said, true) + "\n", new UTF8Encoding(false));
            }
        }

        /// <summary>How many features the design has, with those of its parts, and the box of each solid in mm: the model
        /// has no boxes. Read before the export, which lets go of Inventor's objects at its end.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Describe(Document doc, JObj said)
        {
            int steps = Features(doc);
            foreach (Document referenced in doc.AllReferencedDocuments) steps += Features(referenced);
            said.Add("steps", steps);
            PartDocument part = doc as PartDocument;
            if (part == null) return steps;
            JArr boxes = new JArr();
            try
            {
                foreach (SurfaceBody body in part.ComponentDefinition.SurfaceBodies)
                {
                    if (!body.IsSolid) continue;
                    Box box = body.RangeBox;
                    boxes.Add(new JObj().Add("name", body.Name)
                        .Add("min", Units.Point3Mm(box.MinPoint.X, box.MinPoint.Y, box.MinPoint.Z))
                        .Add("max", Units.Point3Mm(box.MaxPoint.X, box.MaxPoint.Y, box.MaxPoint.Z)));
                }
                said.Add("boxes", boxes);
            }
            catch (Exception ex) { Console.Error.WriteLine("note: the boxes of the bodies couldn't be read: " + ex.Message); }
            return steps;
        }

        private static int Features(Document doc)
        {
            PartDocument part = doc as PartDocument;
            return part == null ? 0 : part.ComponentDefinition.Features.Count;
        }

        /// <summary>The bodies and the refused steps of the model, also of the parts of an assembly.</summary>
        private static void Count(JObj model, JObj said)
        {
            int bodies = 0, unsupported = 0;
            JObj assembly = model.Get("assembly") as JObj;
            JObj documents = assembly == null ? null : assembly.Get("documents") as JObj;
            JArr parts = new JArr();
            if (documents == null) parts.Add(model);
            else foreach (System.Collections.Generic.KeyValuePair<string, object> item in documents.Items) parts.Add(item.Value);
            foreach (object part in parts)
            {
                JObj each = part as JObj;
                if (each == null) continue;
                JArr found = each.Get("bodies") as JArr;
                if (found != null) bodies += found.Count;
                foreach (string list in new string[] { "timeline", "replaced_timeline" })
                {
                    JArr steps = each.Get(list) as JArr;
                    if (steps == null) continue;
                    foreach (object step in steps)
                    {
                        JObj item = step as JObj;
                        if (item != null && Equals(item.Get("kind"), "unsupported") && !Equals(item.Get("suppressed"), true)) unsupported++;
                    }
                }
            }
            said.Add("bodies", bodies).Add("unsupported", unsupported);
        }
    }
}
