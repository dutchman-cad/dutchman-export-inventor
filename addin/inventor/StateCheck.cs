using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Inventor;
using File = System.IO.File;
using Path = System.IO.Path;

namespace Dutchman.Export.Inv
{
    /// <summary>
    /// Developer-only: proves that an export leaves the open design unchanged. The batch tool runs it with --check-state;
    /// the add-in's button never does. See docs/state-check.md.
    /// </summary>
    public static class StateCheck
    {
        public const string FileSuffix = ".state.json";

        /// <summary>Read the design, export it, read it again, and write OUT-BASE.state.json. An export that fails is
        /// checked too, and its error goes on to the caller.</summary>
        public static ExportResult Run(Inventor.Application app, Document doc, string outBase, Func<ExportResult> export, Action<string> say)
        {
            string release = "Inventor";
            try { release = "Inventor " + app.SoftwareVersion.DisplayVersion; } catch (Exception) { }
            string design = NameOf(doc);
            List<string> notes = new List<string>();
            string exportError = null;
            Progress.Report("State check: before the export");
            DesignState before = Read(doc, release, notes);
            ExportService.ReleaseInventorObjects();
            try { return export(); }
            catch (Exception ex) { exportError = ex.Message; throw; }
            finally
            {
                Progress.Report("State check: after the export");
                DesignState after = Read(doc, release, null);
                ExportService.ReleaseInventorObjects();
                StateResult result = StateComparison.Compare(before, after);
                string path = outBase + FileSuffix;
                // Different for every compiled exporter, so two results never pass for one version's.
                string build = typeof(StateCheck).Module.ModuleVersionId.ToString();
                File.WriteAllText(path, Json.Write(StateComparison.Report(design, release, build, exportError, result, notes), true) + "\n",
                    new UTF8Encoding(false));
                say("state " + (result.Unchanged ? "unchanged" : "changed") + ", " + result.Differences.Count + " differences, "
                    + result.NotChecked.Count + " not checked: " + path);
            }
        }

        // Kept out of the caller, so nothing it read is still referenced when the objects are released.
        // notes is null for the reading after the export.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static DesignState Read(Document doc, string release, List<string> notes)
        {
            // An assembly's export also moves the end-of-part marker in the parts it places, so those are read too.
            List<StateDocument> documents = new List<StateDocument>();
            Add(documents, doc);
            foreach (Document referenced in doc.AllReferencedDocuments) Add(documents, referenced);
            StateReader reader = new StateReader(release, MassPropertiesAccuracyEnum.k_VeryHigh, BeyondEndOfPart());
            return notes != null ? reader.Before(documents, notes) : reader.After(documents);
        }

        // By name at run time, so a release without it gives a reason in the result instead of an add-in that does not build.
        private static int? BeyondEndOfPart()
        {
            Type type = typeof(PartFeature).Assembly.GetType("Inventor.HealthStatusEnum", false);
            if (type == null || !Enum.IsDefined(type, "kBeyondStopNodeHealth")) return null;
            return Convert.ToInt32(Enum.Parse(type, "kBeyondStopNodeHealth"));
        }

        private static void Add(List<StateDocument> documents, Document doc)
        {
            bool assembly = doc.DocumentType == DocumentTypeEnum.kAssemblyDocumentObject;
            if (!assembly && doc.DocumentType != DocumentTypeEnum.kPartDocumentObject) return;
            documents.Add(new StateDocument { Name = NameOf(doc), Document = doc, IsAssembly = assembly });
        }

        private static string NameOf(Document doc)
        {
            string file = Path.GetFileName(doc.FullFileName ?? "");
            return file.Length > 0 ? file : doc.DisplayName;
        }
    }
}
