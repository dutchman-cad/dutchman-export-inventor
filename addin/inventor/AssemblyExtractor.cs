using System;
using System.Collections.Generic;
using Inventor;
namespace Dutchman.Export.Inv
{
    // Merge evaluated pattern elements with Occurrences exactly once per occurrence name.
    public sealed class AssemblyExtractor
    {
        private readonly Inventor.Application app;
        private string operation = "AssemblyDocument.ComponentDefinition";
        private readonly string snapshotFolder;
        private readonly JObj documents = new JObj();
        private readonly Dictionary<string, string> keys = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly JArr refusals = new JArr();
        private readonly JArr joints = new JArr();
        private bool volumeUnverifiable; // an occurrence could not be read, so the exported total cannot be compared
        public AssemblyExtractor(Inventor.Application application, string folder = null) { app = application; snapshotFolder = folder; }
        public JObj Extract(AssemblyDocument doc)
        {
            try
            {
                operation = "AssemblyDocument.ComponentDefinition"; Progress.Report(operation);
                var definition = doc.ComponentDefinition;
                var occurrences = Walk(definition, 0, AssemblyPlacement.Identity(), "", false);
                operation = "AssemblyComponentDefinition.MassProperties"; Progress.Report(operation);
                var mass = definition.MassProperties;
                operation = "MassProperties.Volume/Area and AssemblyDocument.DisplayName"; Progress.Report(operation);
                if (!volumeUnverifiable)
                {
                    try { AssemblyVolume.Validate(documents, occurrences, Units.Cm3ToMm3(mass.Volume)); }
                    catch (InvalidOperationException ex) { refusals.Add("assembly volume: " + ex.Message); }
                }
                var body = ModelBuilder.Body(doc.DisplayName, mass.Volume, mass.Area, null);
                try
                {
                    var center = mass.CenterOfMass;
                    body.Add("center_of_mass_mm", Units.Point3Mm(center.X, center.Y, center.Z));
                    var box = definition.RangeBox;
                    body.Add("range_box_mm", new JObj()
                        .Add("min", Units.Point3Mm(box.MinPoint.X, box.MinPoint.Y, box.MinPoint.Z))
                        .Add("max", Units.Point3Mm(box.MaxPoint.X, box.MaxPoint.Y, box.MaxPoint.Z)));
                }
                catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
                var bodies = new JArr(body);
                return ModelBuilder.Root("", doc.DisplayName, new JArr(), new JArr(), bodies, new List<string>(), new JArr())
                    .Add("assembly", new JObj().Add("documents", documents).Add("occurrences", occurrences).Add("refusals", refusals).Add("joints", joints));
            }
            catch (Exception ex) { throw new InvalidOperationException("Assembly extraction: " + operation + ": " + ex.Message, ex); }
        }
        // Inventor type names, trimmed from ObjectTypeEnum (kMateConstraintObject -> Mate).
        private static string TypeName(AssemblyConstraint c)
        {
            string t = c.Type.ToString();
            if (t.StartsWith("k", StringComparison.Ordinal)) t = t.Substring(1);
            if (t.EndsWith("Object", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 6);
            if (t.EndsWith("Constraint", StringComparison.Ordinal)) t = t.Substring(0, t.Length - 10);
            return t;
        }

        private static ConstraintRecord ReadConstraint(AssemblyConstraint c)
        {
            var r = new ConstraintRecord { Name = c.Name, Type = TypeName(c) };
            if (r.Type == "Angle")
            {
                try
                {
                    dynamic angle = c;
                    r.AngleSolutionType = angle.SolutionType.ToString();
                }
                catch (Exception ex)
                {
                    if (!(ex is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException || ex is System.Runtime.InteropServices.COMException || ex is InvalidCastException)) throw;
                    // Keep the named refusal even when the COM property cannot be read.
                }
                return r;
            }
            if (r.Type != "Mate" && r.Type != "Flush" && r.Type != "Insert") return r; // the mapper refuses these by name
            try
            {
                dynamic d = c;
                r.A = Entity((object)d.EntityOne);
                r.B = Entity((object)d.EntityTwo);
            }
            catch (Exception ex)
            {
                if (!(ex is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException || ex is System.Runtime.InteropServices.COMException || ex is InvalidCastException)) throw;
                r.A = null; r.B = null;
            }
            return r;
        }

        private static double[] Pt(dynamic p) { return new[] { (double)p.X * 10, (double)p.Y * 10, (double)p.Z * 10 }; }
        private static double[] Vec(dynamic v) { return new[] { (double)v.X, (double)v.Y, (double)v.Z }; }

        // Proxies report geometry in assembly space (cm); everything leaves here in mm.
        private static ConstraintEntity Entity(object e)
        {
            var f = e as FaceProxy;
            if (f != null)
            {
                dynamic g = f.Geometry;
                string st = f.SurfaceType.ToString();
                if (st == "kPlaneSurface") return Make("plane", Pt(g.RootPoint), Vec(g.Normal), f.ContainingOccurrence, "planar face");
                if (st == "kCylinderSurface") return Make("axis", Pt(g.BasePoint), Vec(g.AxisVector), f.ContainingOccurrence, "cylindrical face");
                return Make(st, null, null, f.ContainingOccurrence, st + " face");
            }
            var ed = e as EdgeProxy;
            if (ed != null)
            {
                dynamic g = ed.Geometry;
                string ct = ed.GeometryType.ToString();
                if (ct == "kCircleCurve") return Make("axis", Pt(g.Center), Vec(g.Normal), ed.ContainingOccurrence, "circular edge");
                if (ct == "kLineSegmentCurve")
                {
                    double[] s = Pt(g.StartPoint), t = Pt(g.EndPoint);
                    return Make("axis", s, new[] { t[0] - s[0], t[1] - s[1], t[2] - s[2] }, ed.ContainingOccurrence, "linear edge");
                }
                return Make(ct, null, null, ed.ContainingOccurrence, ct + " edge");
            }
            var wp = e as WorkPlaneProxy;
            if (wp != null) { dynamic g = wp.Plane; return Make("plane", Pt(g.RootPoint), Vec(g.Normal), wp.ContainingOccurrence, "work plane"); }
            var wa = e as WorkAxisProxy;
            if (wa != null) { dynamic g = wa.Line; return Make("axis", Pt(g.RootPoint), Vec(g.Direction), wa.ContainingOccurrence, "work axis"); }
            var wt = e as WorkPointProxy;
            if (wt != null) return Make("point", Pt(wt.Point), null, wt.ContainingOccurrence, "work point");
            var v = e as VertexProxy;
            if (v != null) return Make("point", Pt(v.Point), null, v.ContainingOccurrence, "vertex");
            return new ConstraintEntity { Kind = "other", Description = e == null ? "null operand" : e.GetType().Name };
        }

        private static ConstraintEntity Make(string kind, double[] p, double[] dir, ComponentOccurrence occ, string description)
        {
            return new ConstraintEntity { Kind = kind, Point = p, Dir = dir, Occurrence = occ == null ? null : occ.Name, Description = description };
        }

        private List<ComponentOccurrence> ExpandedOccurrences(AssemblyComponentDefinition def)
        {
            var all = new List<ComponentOccurrence>();
            operation = "AssemblyComponentDefinition.Occurrences enumeration"; Progress.Report(operation);
            foreach (ComponentOccurrence occ in def.Occurrences) all.Add(occ);
            operation = "AssemblyComponentDefinition.OccurrencePatterns enumeration"; Progress.Report(operation);
            foreach (dynamic pattern in def.OccurrencePatterns)
            {
                string name = (string)pattern.Name;
                try
                {
                    if (ElementSuppressed(pattern)) continue;
                    string type = PatternKind((object)pattern);
                    if (!OccurrencePatternCompatibility.Supported(type))
                        throw new InvalidOperationException(name + ": unsupported occurrence pattern " + type);
                    var elements = OccurrencePatternCompatibility.Collection(name, alias => {
                        if (alias == "OccurrencePatternElements") return (object)pattern.OccurrencePatternElements;
                        return (object)pattern.PatternElements;
                    }, "OccurrencePatternElements", "PatternElements");
                    foreach (dynamic element in elements)
                    {
                        if (ElementSuppressed(element)) continue;
                        var occurrences = OccurrencePatternCompatibility.Collection(name, alias => {
                            if (alias == "Occurrences") return (object)element.Occurrences;
                            return (object)element.ComponentOccurrences;
                        }, "Occurrences", "ComponentOccurrences");
                        foreach (object value in occurrences)
                        {
                            var occurrence = value as ComponentOccurrence;
                            if (occurrence == null) throw new InvalidOperationException(name + ": pattern element is not a ComponentOccurrence");
                            all.Add(occurrence);
                        }
                    }
                }
                catch (Exception ex) { refusals.Add(name + ": " + ex.Message); }
            }
            return OccurrencePatternCompatibility.Unique(all, occ => occ.Name);
        }

        private JArr Walk(AssemblyComponentDefinition def, int depth, double[] world, string path, bool flexible, System.Collections.IEnumerable resolved = null)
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
            var records = new List<ConstraintRecord>();
            operation = "AssemblyComponentDefinition.Constraints enumeration"; Progress.Report(operation);
            foreach (AssemblyConstraint constraint in def.Constraints)
            {
                operation = "AssemblyConstraint.Suppressed/ReadConstraint"; Progress.Report(operation);
                if (constraint.Suppressed) continue;
                if (flexible) { refusals.Add(path + "/" + constraint.Name + ": constraint inside a flexible subassembly was omitted; children grounded at resolved flexible positions"); continue; }
                var record = ReadConstraint(constraint);
                if (depth > 0)
                {
                    record.Name = path + "/" + record.Name;
                    AssemblyPlacement.ConstraintWorld(record.A, world, path);
                    AssemblyPlacement.ConstraintWorld(record.B, world, path);
                }
                records.Add(record);
            }
            var mapRefusals = new System.Collections.Generic.List<string>();
            ConstraintMapper.Map(records, joints, mapRefusals);
            foreach (string r in mapRefusals) refusals.Add(r);
            // Probe joints dynamically without requiring the interop member.
            try
            {
                operation = "AssemblyComponentDefinition.Joints enumeration"; Progress.Report(operation);
                dynamic d = def;
                foreach (dynamic joint in d.Joints)
                    {
                    if (joint.Suppressed) continue;
                    string name = (string)joint.Name;
                    try
                    {
                        if (flexible) throw new InvalidOperationException(path + "/" + name + ": joint omitted; children grounded at resolved flexible positions");
                        if (depth != 0) throw new InvalidOperationException("nested joint has no world placement context");
                        joints.Add(ReadJoint(joint));
                    }
                    catch (Exception ex) { refusals.Add(name + ": assembly joint: " + ex.Message); }
                }
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
            operation = "AssemblyComponentDefinition.Features enumeration"; Progress.Report(operation);
            try
            {
                dynamic owner = def;
                foreach (dynamic feature in owner.Features)
                    if (!feature.Suppressed) refusals.Add(AssemblyFeature.Refusal(path, (string)feature.Name));
            }
            catch (Exception ex)
            {
                if (!(ex is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException || ex is System.Runtime.InteropServices.COMException)) throw;
                refusals.Add(AssemblyFeature.Refusal(path, "assembly features unreadable (" + ex.Message + ")"));
            }
            var result = new JArr();
            foreach (dynamic occ in resolved ?? (System.Collections.IEnumerable)ExpandedOccurrences(def))
            {
                operation = "ComponentOccurrence.Name/Suppressed"; Progress.Report(operation);
                var item = new JObj().Add("name", occ.Name).Add("suppressed", occ.Suppressed);
                result.Add(item);
                if (occ.Suppressed) continue; // suppressed references can be unresolved
                double[] local;
                try
                {
                    operation = "ComponentOccurrence " + occ.Name + ": Visible/Grounded/Transformation.Cell(row=1..3,column=1..4)"; Progress.Report(operation);
                    local = resolved == null
                        ? AssemblyPlacement.Rows((r,c) => (double)occ.Transformation.Cell[r,c])
                        : FlexiblePlacement.Local((object)occ, world);
                    item.Add("visible", occ.Visible).Add("grounded", flexible || (bool)occ.Grounded)
                        .Add("matrix_mm", local);
                }
                catch (Exception ex) { refusals.Add((string)occ.Name + ": resolved placement unavailable: " + ex.Message); volumeUnverifiable = true; continue; }
                operation = "ComponentOccurrence " + occ.Name + ": BOMStructure"; Progress.Report(operation);
                // Reference geometry is emitted as solids by the target but excluded from Inventor mass.
                // occ is dynamic and Inventor 2016 returns BOMStructure as an int, so compare as ints;
                // an unreadable value is treated as not set, like the reads below.
                try
                {
                    if ((int)occ.BOMStructure == (int)BOMStructureEnum.kReferenceBOMStructure)
                        refusals.Add(occ.Name + ": reference occurrence cannot preserve assembly mass; exclude it or use a normal BOM structure before exporting");
                }
                catch (Exception) { }
                // Inventor 2016 throws E_FAIL reading these on some occurrences; both only add a
                // refusal when set, so an unreadable value is treated as not set.
                operation = "ComponentOccurrence " + occ.Name + ": AppearanceSourceType"; Progress.Report(operation);
                try
                {
                    if (occ.AppearanceSourceType.ToString().IndexOf("Occurrence", StringComparison.OrdinalIgnoreCase) >= 0)
                        refusals.Add(occ.Name + ": assembly occurrence appearance override is not translated");
                }
                catch (System.Runtime.InteropServices.COMException) { }
                operation = "ComponentOccurrence " + occ.Name + ": Flexible"; Progress.Report(operation);
                bool childFlexible = flexible;
                try
                {
                    childFlexible = flexible || occ.Flexible;

                }
                catch (System.Runtime.InteropServices.COMException) { }
                operation = "ComponentOccurrence " + occ.Name + ": DefinitionDocumentType"; Progress.Report(operation);
                int type = (int)occ.DefinitionDocumentType;
                operation = "ComponentOccurrence " + occ.Name + ": Definition"; Progress.Report(operation);
                if (type == (int)DocumentTypeEnum.kAssemblyDocumentObject)
                {
                    // Keep a distinct child tree per occurrence. Proxy transforms are in
                    // the root assembly context; the model requires parent-relative rows.
                    try
                    {
                        System.Collections.IEnumerable children = null;
                        children = (System.Collections.IEnumerable)occ.SubOccurrences;
                        if (children == null) throw new InvalidOperationException("SubOccurrences returned null");
                        item.Add("children", Walk((AssemblyComponentDefinition)occ.Definition, depth+1,
                            AssemblyPlacement.Compose(world, local), path.Length == 0 ? (string)occ.Name : path + "/" + (string)occ.Name, childFlexible, children));
                    }
                    catch (Exception ex)
                    {
                        refusals.Add((string)occ.Name + ": resolved flexible SubOccurrences unavailable: " + ex.Message);
                        volumeUnverifiable = true;
                    }
                    continue;
                }
                if (type != (int)DocumentTypeEnum.kPartDocumentObject)
                    throw new InvalidOperationException(occ.Name + ": unsupported referenced document " + (DocumentTypeEnum)type);
                operation = "ComponentOccurrence " + occ.Name + ": Definition.Document (PartDocument)"; Progress.Report(operation);
                PartDocument part;
                string identity;
                try
                {
                    part = ReadPartDocument(occ);
                    operation = "PartDocument.FullDocumentName"; Progress.Report(operation);
                    identity = part.FullDocumentName;
                }
                catch (Exception ex)
                {
                    if (!(ex is InvalidOperationException || ex is System.Runtime.InteropServices.COMException || ex is InvalidCastException)) throw;
                    refusals.Add(occ.Name + ": referenced part document cannot be read (unresolved or unavailable file): " + ex.Message);
                    volumeUnverifiable = true;
                    continue;
                }
                string key;
                if (!keys.TryGetValue(identity, out key))
                {
                    key = "part" + keys.Count;
                    keys.Add(identity, key);
                    operation = "ComponentOccurrence " + occ.Name + ": Extractor.Extract(PartDocument)"; Progress.Report(operation);
                    documents.Add(key, new Extractor(app, snapshotFolder).Extract(part));
                }
                item.Add("document", key);
            }
            return result;
        }

        private static PartDocument ReadPartDocument(dynamic occ)
        {
            Exception descriptorError;
            try
            {
                PartDocument part = (PartDocument)occ.ReferencedDocumentDescriptor.ReferencedDocument;
                if (part == null) throw new InvalidOperationException("not a PartDocument");
                return part;
            }
            catch (Exception ex) { descriptorError = ex; }
            try
            {
                PartDocument part = (PartDocument)occ.Definition.Document;
                if (part == null) throw new InvalidOperationException("not a PartDocument");
                return part;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(occ.Name + ": ReferencedDocumentDescriptor.ReferencedDocument: "
                    + descriptorError.Message + "; Definition.Document: " + ex.Message, ex);
            }
        }

        private static JObj ReadJoint(dynamic joint)
        {
            dynamic d = joint.Definition;
            // Cast the enum: late binding otherwise formats the raw COM integer in 2016.
            string kind = JointCompatibility.Kind(((AssemblyJointTypeEnum)d.JointType).ToString());
            JObj a = JointCompatibility.Frame(JointEntity(d.OriginOne), kind);
            JObj b = JointCompatibility.Frame(JointEntity(d.OriginTwo), kind);
            if ((string)a.Get("occurrence") == (string)b.Get("occurrence"))
                throw new InvalidOperationException("joint joins an occurrence to itself");
            JointCompatibility.CheckAsBuiltAxes(kind, a, b);
            var limits = new JArr();
            if (kind == "revolute" || kind == "cylindrical") limits.Add(JointLimits(d, true));
            if (kind == "slider" || kind == "cylindrical") limits.Add(JointLimits(d, false));
            if (kind == "planar" || kind == "ball") { limits.Add(null); limits.Add(null); limits.Add(null); }
            return new JObj().Add("name", (string)joint.Name).Add("type", kind)
                .Add("as_built", true).Add("a", a).Add("b", b).Add("limits", limits);
        }

        private static JArr JointLimits(dynamic d, bool angular)
        {
            return JointCompatibility.ReadLimits((object)d, angular);
        }

        private static ConstraintEntity JointEntity(dynamic intent)
        {
            // GeometryIntent geometry is a proxy, hence already in assembly space. The
            // intent's evaluated point matters for midpoints and points on curved geometry.
            ConstraintEntity entity = Entity((object)intent.Geometry);
            if (entity.Kind == "other") throw new InvalidOperationException("unsupported joint origin geometry " + entity.Description);
            dynamic point;
            try { point = intent.PointOnFace; }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { point = null; }
            if (point == null)
            {
                try { point = intent.PointOnEdge; }
                catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { point = null; }
            }
            if (point == null)
            {
                // Some intents (IntentType 58118 seen) carry the evaluated point itself as Intent.
                object direct = null;
                try { direct = (object)intent.Intent; }
                catch (Exception) { direct = null; }
                if (direct is Point) point = direct;
            }
            if (point != null) entity.Point = Pt(point);
            else if (entity.Kind != "point")
            {
                string type = "unknown", value = "unknown";
                try
                {
                    type = ((IntentTypeEnum)intent.IntentType).ToString();
                    object raw = intent.Intent;
                    // COM returns enum-valued variants as integers in Inventor 2016.
                    value = raw is int || raw is PointIntentEnum
                        ? ((PointIntentEnum)Convert.ToInt32(raw)).ToString()
                        : raw is Face ? "Face" : raw is Edge ? "Edge" : raw is Vertex ? "Vertex" : Convert.ToString(raw);
                }
                catch (Exception) { }
                throw new InvalidOperationException(JointCompatibility.MissingPoint(entity.Description, type, value));
            }
            return entity;
        }

        // Late-bound Type comes back as the raw ObjectTypeEnum number in Inventor 2016, so the
        // kind is read from the pattern's interop class instead.
        static string PatternKind(object pattern)
        {
            if (pattern is RectangularOccurrencePattern) return "kRectangularOccurrencePatternObject";
            if (pattern is CircularOccurrencePattern) return "kCircularOccurrencePatternObject";
            if (pattern is FeatureBasedOccurrencePattern) return "kFeatureBasedOccurrencePatternObject";
            return "an occurrence pattern of a kind not supported yet";
        }

        // Inventor 2016's occurrence patterns and their elements have no Suppressed property
        // through late binding; one without it is not suppressed.
        static bool ElementSuppressed(dynamic element)
        {
            try { return (bool)element.Suppressed; }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { return false; }
        }
    }
}
