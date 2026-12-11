using System;
using System.Collections.Generic;
using Inventor;
namespace Dutchman.Export.Inv
{
    // Occurrences includes expanded pattern elements; never walk OccurrencePatterns too.
    public sealed class AssemblyExtractor
    {
        private readonly Inventor.Application app;
        private readonly string snapshotFolder;
        private readonly JObj documents = new JObj();
        private readonly Dictionary<string, string> keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly JArr refusals = new JArr();
        public AssemblyExtractor(Inventor.Application application, string folder = null) { app = application; snapshotFolder = folder; }
        public JObj Extract(AssemblyDocument doc)
        {
            var occurrences = Walk(doc.ComponentDefinition, 0);
            var mass = doc.ComponentDefinition.MassProperties;
            var bodies = new JArr(ModelBuilder.Body(doc.DisplayName, mass.Volume, mass.Area, null));
            return ModelBuilder.Root("", doc.DisplayName, new JArr(), new JArr(), bodies, new List<string>(), new JArr())
                .Add("assembly", new JObj().Add("documents", documents).Add("occurrences", occurrences).Add("refusals", refusals));
        }
        private JArr Walk(AssemblyComponentDefinition def, int depth)
        {
            dynamic memberDefinition = def;
            bool isMember;
            try { isMember = memberDefinition.IsiAssemblyMember; }
            catch (Exception ex)
            {
                refusals.Add("iAssembly member detection: tried IsiAssemblyMember: " + ex.Message);
                return new JArr();
            }
            if (isMember)
            {
                refusals.Add((string)memberDefinition.Document.DisplayName + ": iAssembly member: stored assembly BRep unavailable; tried IsiAssemblyMember; SurfaceBodies; occurrence traversal refused to avoid linked files");
                return new JArr();
            }
            if (depth > 60) throw new InvalidOperationException("assembly nesting exceeds 60");
            foreach (AssemblyConstraint constraint in def.Constraints)
                if (!constraint.Suppressed) refusals.Add(constraint.Name + ": " + constraint.Type + " requires verified face/edge joint frames");
            // Joints were added after Inventor 2016; probe without requiring newer interop.
            try
            {
                dynamic d = def;
                foreach (dynamic joint in d.Joints)
                    if (!joint.Suppressed) refusals.Add((string)joint.Name + ": assembly joint has no verified frame mapping");
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
            var result = new JArr();
            foreach (ComponentOccurrence occ in def.Occurrences)
            {
                var item = new JObj().Add("name", occ.Name).Add("suppressed", occ.Suppressed);
                result.Add(item);
                if (occ.Suppressed) continue; // suppressed references can be unresolved
                item.Add("visible", occ.Visible).Add("grounded", occ.Grounded)
                    .Add("matrix_mm", AssemblyPlacement.Rows((r,c) => occ.Transformation.Cell[r,c]));
                if (occ.AppearanceSourceType.ToString().IndexOf("Occurrence", StringComparison.OrdinalIgnoreCase) >= 0)
                    refusals.Add(occ.Name + ": assembly occurrence appearance override is not translated");
                if (occ.Flexible) refusals.Add(occ.Name + ": flexible subassembly cannot preserve definition-level placements");
                var sub = occ.Definition as AssemblyComponentDefinition;
                if (sub != null) { item.Add("children", Walk(sub, depth+1)); continue; }
                var part = occ.Definition.Document as PartDocument;
                if (part == null) throw new InvalidOperationException(occ.Name + ": unsupported referenced document");
                string identity = part.FullDocumentName;
                string key;
                if (!keys.TryGetValue(identity, out key))
                {
                    key = "part" + keys.Count;
                    keys.Add(identity, key);
                    documents.Add(key, new Extractor(app, snapshotFolder).Extract(part));
                }
                item.Add("document", key);
            }
            return result;
        }
    }
}
