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
        private readonly JArr links = new JArr();
        private readonly JArr notes = new JArr();
        private readonly List<Relation> relations = new List<Relation>();
        private readonly List<PatternCopy> copies = new List<PatternCopy>();
        private readonly HashSet<string> flexiblePaths = new HashSet<string>();
        private readonly HashSet<string> references = new HashSet<string>(); // left out of Inventor's mass
        private readonly HashSet<string> unreadableParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> limitsUnread = new List<string>();
        private bool volumeUnverifiable; // an occurrence could not be read, so the exported total cannot be compared
        public AssemblyExtractor(Inventor.Application application, string folder = null) { app = application; snapshotFolder = folder; }

        /// <summary>A constraint or joint, read in the document of the assembly at Path.</summary>
        private sealed class Relation
        {
            public ConstraintRecord Constraint;
            public JointRecord Joint;
            public string Path;
            public bool Flexible;
        }
        private sealed class PatternCopy { public string Pattern; public string Seed; public string Copy; }

        public JObj Extract(AssemblyDocument doc)
        {
            try
            {
                operation = "AssemblyDocument.ComponentDefinition"; Progress.Report(operation);
                var definition = doc.ComponentDefinition;
                ReadRepresentations(definition);
                var occurrences = Walk(definition, 0, AssemblyPlacement.Identity(), "", false);
                Relate(occurrences);
                operation = "AssemblyComponentDefinition.MassProperties"; Progress.Report(operation);
                var mass = definition.MassProperties;
                operation = "MassProperties.Volume/Area and AssemblyDocument.DisplayName"; Progress.Report(operation);
                if (!volumeUnverifiable)
                {
                    try { AssemblyVolume.Validate(documents, occurrences, Units.Cm3ToMm3(mass.Volume), references); }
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
                    .Add("assembly", new JObj().Add("documents", documents).Add("occurrences", occurrences).Add("refusals", refusals).Add("notes", notes).Add("joints", joints).Add("links", links));
            }
            catch (Exception ex) { throw new InvalidOperationException("Assembly extraction: " + operation + ": " + ex.Message, ex); }
        }

        // Relationships are mapped after the walk: only then is it known where every part stands and which parts
        // a subassembly holds together.
        private void Relate(JArr occurrences)
        {
            operation = "assembly relationships"; Progress.Report(operation);
            var members = new AssemblyMembers(occurrences, path => flexiblePaths.Contains(path));
            var refused = new List<string>();
            var said = new List<string>();
            var constraints = new List<ConstraintRecord>();
            foreach (Relation relation in relations)
            {
                ConstraintRecord c = relation.Constraint;
                JointRecord j = relation.Joint;
                string name = c != null ? c.Name + ": " + c.Type + " constraint " : j.Name + ": assembly joint: ";
                var ends = c != null ? new[] { c.A, c.B } : new[] { j.A, j.B, j.AlignA, j.AlignB };
                string why = null;
                for (int i = 0; i < ends.Length; i++)
                {
                    if (relation.Flexible) AssemblyPlacement.Relocate(ends[i], relation.Path, members.Stands);
                    else if (relation.Path.Length > 0)
                    {
                        double[] stands = members.Stands(relation.Path);
                        if (stands == null) { why = "its subassembly was not exported"; break; }
                        AssemblyPlacement.ConstraintWorld(ends[i], stands, relation.Path);
                    }
                    if (i < 2 && why == null) why = members.Resolve(ends[i]);
                }
                if (why != null) { refused.Add(name + why); continue; }
                if (c != null) { constraints.Add(c); continue; }
                try { joints.Add(JointCompatibility.Map(j, said)); }
                catch (InvalidOperationException ex) { refused.Add(name + ex.Message); }
            }
            ConstraintMapper.Map(constraints, joints, refused, said);
            MotionLinks.Map(constraints, joints, members.Fixed, links, refused);
            foreach (PatternCopy copy in copies) members.Follow(copy.Pattern, copy.Seed, copy.Copy);
            members.AddTies(joints);
            if (limitsUnread.Count > 0)
                said.Add("Limits could not be read for " + limitsUnread.Count + " constraints, starting with " + limitsUnread[0]
                    + "; each is exported as it stands, so a gap that has limits in Inventor is fixed here");
            foreach (string note in refused) refusals.Add(note);
            foreach (string note in said) notes.Add(note);
        }

        private void ReadRepresentations(AssemblyComponentDefinition definition)
        {
            operation = "AssemblyComponentDefinition.RepresentationsManager"; Progress.Report(operation);
            object manager;
            try { manager = EdgeCompatibility.Property(definition, "RepresentationsManager"); }
            catch (Exception) { return; } // nothing to name; the placements are the ones Inventor shows
            foreach (string[] kind in new[] {
                new[] { "design view", "ActiveDesignViewRepresentation", "DesignViewRepresentations" },
                new[] { "positional", "ActivePositionalRepresentation", "PositionalRepresentations" },
                new[] { "level of detail", "ActiveLevelOfDetailRepresentation", "LevelOfDetailRepresentations" } })
            {
                try
                {
                    var all = new List<string>();
                    foreach (object one in (System.Collections.IEnumerable)EdgeCompatibility.Property(manager, kind[2]))
                        all.Add((string)EdgeCompatibility.Property(one, "Name"));
                    string active = null;
                    try { active = (string)EdgeCompatibility.Property(EdgeCompatibility.Property(manager, kind[1]), "Name"); }
                    catch (Exception) { }
                    string note = AssemblyRepresentation.Note(kind[0], active, all);
                    if (note != null) notes.Add(note);
                }
                catch (Exception) { } // this release has no such representations
            }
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

        private ConstraintRecord ReadConstraint(AssemblyConstraint c, bool placed)
        {
            var r = new ConstraintRecord { Name = c.Name, Type = TypeName(c) };
            if (MotionLinks.Handles(r))
            {
                // Which way the second part moves (SameWay) has no confirmed reading yet, so it stays unknown.
                r.Ratio = r.Type == "RotateRotate" ? ReadNumber(c, 1, "Ratio") : ReadNumber(c, 10, "Distance");
                try
                {
                    dynamic pair = c;
                    r.A = Entity((object)pair.EntityOne, placed);
                    r.B = Entity((object)pair.EntityTwo, placed);
                }
                catch (Exception ex) { if (!Unreadable(ex)) throw; }
                return r;
            }
            bool angular = r.Type == "Angle";
            if (!angular && r.Type != "Mate" && r.Type != "Flush" && r.Type != "Insert" && r.Type != "Tangent") return r; // the mapper refuses these by name
            if (angular)
            {
                try
                {
                    dynamic angle = c;
                    r.AngleSolutionType = angle.SolutionType.ToString();
                }
                catch (Exception ex) { if (!Unreadable(ex)) throw; }
            }
            try
            {
                dynamic d = c;
                r.A = Entity((object)d.EntityOne, placed);
                r.B = Entity((object)d.EntityTwo, placed);
            }
            catch (Exception ex)
            {
                if (!Unreadable(ex)) throw;
                r.A = null; r.B = null;
                return r;
            }
            r.Value = ReadNumber(c, angular ? 180 / Math.PI : 10, angular ? new[] { "Angle" } : r.Type == "Insert" ? new[] { "Distance", "Offset" } : new[] { "Offset" });
            if (r.Type == "Insert")
            {
                try { r.LockRotation = Convert.ToBoolean(ThreadChamferCompatibility.Read("insert", c, "LockRotation", "RotationLocked")); }
                catch (Exception) { } // releases without the option have no locked inserts
            }
            object limits = null;
            try { limits = EdgeCompatibility.Property(c, "ConstraintLimits"); }
            catch (Exception) { }
            try { r.Limits = limits == null ? null : RelationLimits.Read(limits, angular); }
            catch (Exception) { limits = null; }
            if (limits == null) limitsUnread.Add(r.Name);
            return r;
        }

        private static bool Unreadable(Exception ex)
        {
            return ex is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException || ex is System.Runtime.InteropServices.COMException || ex is InvalidCastException;
        }

        // A number or a Parameter with a Value, in Inventor's units; null when no name reads.
        private static double? ReadNumber(object source, double scale, params string[] names)
        {
            try
            {
                object value = ThreadChamferCompatibility.Read("value", source, names);
                if (!(value is double)) value = EdgeCompatibility.Property(value, "Value");
                double number = Convert.ToDouble(value) * scale;
                return Double.IsNaN(number) || Double.IsInfinity(number) ? (double?)null : number;
            }
            catch (Exception) { return null; }
        }

        private static double[] Pt(dynamic p) { return new[] { (double)p.X * 10, (double)p.Y * 10, (double)p.Z * 10 }; }
        private static double[] Vec(dynamic v) { return new[] { (double)v.X, (double)v.Y, (double)v.Z }; }

        // Geometry is in the space of the assembly it is read from (cm); everything leaves here in mm. A proxy is
        // on a component. Work geometry that isn't a proxy is the assembly's own, such as its origin planes.
        private static ConstraintEntity Entity(object e, bool placed)
        {
            var f = e as FaceProxy;
            if (f != null)
            {
                dynamic g = f.Geometry;
                string st = f.SurfaceType.ToString();
                if (st == "kPlaneSurface") return Make("plane", Pt(g.RootPoint), Vec(g.Normal), f.ContainingOccurrence, "planar face", placed);
                if (st == "kCylinderSurface")
                {
                    ConstraintEntity round = Make("axis", Pt(g.BasePoint), Vec(g.AxisVector), f.ContainingOccurrence, "cylindrical face", placed);
                    round.Radius = ReadNumber((object)g, 10, "Radius") ?? 0;
                    return round;
                }
                if (st == "kConeSurface") return Make("axis", Pt(g.BasePoint), Vec(g.AxisVector), f.ContainingOccurrence, "conical face", placed);
                if (st == "kTorusSurface") return Make("axis", Pt(g.CenterPoint), Vec(g.AxisVector), f.ContainingOccurrence, "toroidal face", placed);
                if (st == "kSphereSurface")
                {
                    ConstraintEntity ball = Make("sphere", Pt(g.CenterPoint), null, f.ContainingOccurrence, "spherical face", placed);
                    ball.Radius = ReadNumber((object)g, 10, "Radius") ?? 0;
                    return ball;
                }
                return Make(st, null, null, f.ContainingOccurrence, st + " face", placed);
            }
            var ed = e as EdgeProxy;
            if (ed != null)
            {
                dynamic g = ed.Geometry;
                string ct = ed.GeometryType.ToString();
                if (ct == "kCircleCurve" || ct == "kCircularArcCurve") return Make("axis", Pt(g.Center), Vec(g.Normal), ed.ContainingOccurrence, "circular edge", placed);
                if (ct == "kLineSegmentCurve")
                {
                    double[] s = Pt(g.StartPoint), t = Pt(g.EndPoint);
                    return Make("axis", s, new[] { t[0] - s[0], t[1] - s[1], t[2] - s[2] }, ed.ContainingOccurrence, "linear edge", placed);
                }
                return Make(ct, null, null, ed.ContainingOccurrence, ct + " edge", placed);
            }
            var wp = e as WorkPlaneProxy;
            if (wp != null) { dynamic g = wp.Plane; return Make("plane", Pt(g.RootPoint), Vec(g.Normal), wp.ContainingOccurrence, "work plane", placed); }
            var wa = e as WorkAxisProxy;
            if (wa != null) { dynamic g = wa.Line; return Make("axis", Pt(g.RootPoint), Vec(g.Direction), wa.ContainingOccurrence, "work axis", placed); }
            var wt = e as WorkPointProxy;
            if (wt != null) return Make("point", Pt(wt.Point), null, wt.ContainingOccurrence, "work point", placed);
            var v = e as VertexProxy;
            if (v != null) return Make("point", Pt(v.Point), null, v.ContainingOccurrence, "vertex", placed);
            var ownPlane = e as WorkPlane;
            if (ownPlane != null) { dynamic g = ownPlane.Plane; return Own("plane", Pt(g.RootPoint), Vec(g.Normal), "work plane of the assembly"); }
            var ownAxis = e as WorkAxis;
            if (ownAxis != null) { dynamic g = ownAxis.Line; return Own("axis", Pt(g.RootPoint), Vec(g.Direction), "work axis of the assembly"); }
            var ownPoint = e as WorkPoint;
            if (ownPoint != null) return Own("point", Pt(ownPoint.Point), null, "work point of the assembly");
            return new ConstraintEntity { Kind = "other", Description = e == null ? "null operand" : e.GetType().Name };
        }

        private static ConstraintEntity Own(string kind, double[] p, double[] dir, string description)
        {
            return new ConstraintEntity { Kind = kind, Point = p, Dir = dir, Occurrence = ConstraintEntity.Design, Description = description };
        }

        private static ConstraintEntity Make(string kind, double[] p, double[] dir, ComponentOccurrence occ, string description, bool placed)
        {
            var entity = new ConstraintEntity { Kind = kind, Point = p, Dir = dir, Description = description };
            if (occ == null) return entity;
            entity.Occurrence = occ.Name;
            try
            {
                // A part inside a subassembly is named by its whole path, as the exported parts are.
                dynamic above = ((dynamic)occ).ParentOccurrence;
                string path = occ.Name;
                while (above != null) { path = (string)above.Name + "/" + path; above = above.ParentOccurrence; }
                entity.Occurrence = path;
            }
            catch (Exception) { entity.PathUnread = true; }
            if (placed)
            {
                try { dynamic at = occ; entity.Placement = AssemblyPlacement.Rows((r,c) => (double)at.Transformation.Cell[r,c]); }
                catch (Exception) { } // without it the operand is refused, not guessed
            }
            return entity;
        }

        private List<ComponentOccurrence> ExpandedOccurrences(AssemblyComponentDefinition def, string path, bool follow)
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
                    var members = new List<IList<string>>();
                    foreach (dynamic element in elements)
                    {
                        if (ElementSuppressed(element)) continue;
                        var names = new List<string>();
                        var occurrences = OccurrencePatternCompatibility.Collection(name, alias => {
                            if (alias == "Occurrences") return (object)element.Occurrences;
                            return (object)element.ComponentOccurrences;
                        }, "Occurrences", "ComponentOccurrences");
                        foreach (object value in occurrences)
                        {
                            var occurrence = value as ComponentOccurrence;
                            if (occurrence == null) throw new InvalidOperationException(name + ": pattern element is not a ComponentOccurrence");
                            all.Add(occurrence);
                            names.Add(occurrence.Name);
                        }
                        // An independent element no longer follows its pattern in Inventor either.
                        if (!Independent(element)) members.Add(names);
                    }
                    string prefix = path.Length == 0 ? "" : path + "/";
                    if (follow)
                        foreach (KeyValuePair<string, string> pair in OccurrencePatternCompatibility.Copies(members))
                            copies.Add(new PatternCopy { Pattern = prefix + name, Seed = prefix + pair.Key, Copy = prefix + pair.Value });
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
            ReadRelations(def, path, flexible);
            operation = "AssemblyComponentDefinition.Features enumeration"; Progress.Report(operation);
            try
            {
                dynamic owner = def;
                foreach (dynamic feature in owner.Features)
                    if (!feature.Suppressed) refusals.Add(AssemblyFeature.Refusal(path, (string)feature.Name, Participants((object)feature)));
            }
            catch (Exception ex)
            {
                if (!(ex is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException || ex is System.Runtime.InteropServices.COMException)) throw;
                refusals.Add(AssemblyFeature.Refusal(path, "assembly features unreadable (" + ex.Message + ")"));
            }
            var result = new JArr();
            // A rigid subassembly already holds its patterns; the design and a flexible subassembly don't.
            var expanded = resolved == null || flexible ? ExpandedOccurrences(def, path, depth == 0 || flexible) : null;
            foreach (dynamic occ in resolved ?? expanded)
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
                    item.Add("visible", occ.Visible).Add("grounded", (bool)occ.Grounded)
                        .Add("matrix_mm", local);
                }
                catch (Exception ex) { refusals.Add((string)occ.Name + ": resolved placement unavailable: " + ex.Message); volumeUnverifiable = true; continue; }
                string where = path.Length == 0 ? (string)occ.Name : path + "/" + (string)occ.Name;
                operation = "ComponentOccurrence " + occ.Name + ": BOMStructure"; Progress.Report(operation);
                // Reference and phantom components are placed like any other. Only the mass differs: Inventor
                // leaves a reference component out of it.
                // occ is dynamic and Inventor 2016 returns BOMStructure as an int, so compare as ints;
                // an unreadable value is treated as not set, like the reads below.
                try
                {
                    int structure = (int)occ.BOMStructure;
                    if (structure == (int)BOMStructureEnum.kReferenceBOMStructure)
                    {
                        references.Add(where);
                        item.Add("reference", true);
                        notes.Add(where + ": a reference component; it is exported in its place, and counts toward the mass in SolidCraft but not in Inventor");
                    }
                    else if (((BOMStructureEnum)structure).ToString() == "kPhantomBOMStructure")
                        notes.Add(where + ": a phantom component; it is exported in its place, and its parts list setting is not");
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
                // Only its own switch counts: a rigid subassembly inside a flexible one still moves as one.
                bool childFlexible = false;
                try { childFlexible = (bool)occ.Flexible; }
                catch (Exception ex) { if (!Unreadable(ex)) throw; }
                operation = "ComponentOccurrence " + occ.Name + ": DefinitionDocumentType"; Progress.Report(operation);
                int type;
                try { type = (int)occ.DefinitionDocumentType; }
                catch (Exception ex) { refusals.Add(Missing(occ, where, world, local, ex.Message)); volumeUnverifiable = true; continue; }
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
                        if (childFlexible) flexiblePaths.Add(where);
                        item.Add("children", Walk((AssemblyComponentDefinition)occ.Definition, depth+1,
                            AssemblyPlacement.Compose(world, local), where, childFlexible, children));
                    }
                    catch (Exception ex)
                    {
                        refusals.Add(Missing(occ, where, world, local, ex.Message));
                        volumeUnverifiable = true;
                    }
                    continue;
                }
                if (type != (int)DocumentTypeEnum.kPartDocumentObject)
                {
                    // A virtual component has no document and no shape, so there is nothing to place either.
                    result.Remove(item);
                    refusals.Add(where + ": has no part or assembly document (" + (DocumentTypeEnum)type + "), so it has no shape to export; it stands "
                        + AssemblyPlacement.Place(AssemblyPlacement.Compose(world, local)));
                    continue;
                }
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
                    refusals.Add(Missing(occ, where, world, local, ex.Message));
                    volumeUnverifiable = true;
                    continue;
                }
                if (unreadableParts.Contains(identity))
                {
                    refusals.Add(where + ": left out, because its part could not be read; it stands " + AssemblyPlacement.Place(AssemblyPlacement.Compose(world, local)));
                    continue;
                }
                string key;
                if (!keys.TryGetValue(identity, out key))
                {
                    key = "part" + keys.Count;
                    operation = "ComponentOccurrence " + occ.Name + ": Extractor.Extract(PartDocument)"; Progress.Report(operation);
                    try { documents.Add(key, new Extractor(app, snapshotFolder).Extract(part)); }
                    catch (Exception ex)
                    {
                        // One part that can't be read never takes the rest of the assembly with it.
                        unreadableParts.Add(identity);
                        volumeUnverifiable = true;
                        refusals.Add(where + ": left out, because its part could not be read: " + ex.Message + "; it stands "
                            + AssemblyPlacement.Place(AssemblyPlacement.Compose(world, local)));
                        continue;
                    }
                    keys.Add(identity, key);
                }
                item.Add("document", key);
            }
            return result;
        }

        // The components an assembly feature cuts, by name. They only make the note clearer, so unread is empty.
        private static List<string> Participants(object feature)
        {
            var names = new List<string>();
            try
            {
                foreach (object part in (System.Collections.IEnumerable)EdgeCompatibility.Property(feature, "Participants"))
                    names.Add((string)EdgeCompatibility.Property(part, "Name"));
            }
            catch (Exception) { }
            return names;
        }

        // Names a component whose file is missing or can't be opened, with the file and the place it leaves empty.
        private static string Missing(dynamic occ, string path, double[] world, double[] local, string reason)
        {
            string file = "";
            try { file = " (" + System.IO.Path.GetFileName((string)occ.ReferencedDocumentDescriptor.FullDocumentName) + ")"; }
            catch (Exception) { }
            return path + file + ": left out, because its file is missing or can't be read; it stands "
                + AssemblyPlacement.Place(AssemblyPlacement.Compose(world, local)) + ": " + reason;
        }

        private void ReadRelations(AssemblyComponentDefinition def, string path, bool flexible)
        {
            string prefix = path.Length == 0 ? "" : path + "/";
            operation = "AssemblyComponentDefinition.Constraints enumeration"; Progress.Report(operation);
            try
            {
                foreach (AssemblyConstraint constraint in def.Constraints)
                {
                    operation = "AssemblyConstraint.Suppressed/ReadConstraint"; Progress.Report(operation);
                    string name = "constraint";
                    try
                    {
                        name = constraint.Name;
                        if (constraint.Suppressed) continue;
                        ConstraintRecord record = ReadConstraint(constraint, flexible);
                        record.Name = prefix + record.Name;
                        relations.Add(new Relation { Constraint = record, Path = path, Flexible = flexible });
                    }
                    catch (Exception ex) { refusals.Add(prefix + name + ": constraint could not be read: " + ex.Message); }
                }
            }
            catch (Exception ex) { refusals.Add(prefix + "constraints could not be listed: " + ex.Message); }
            // Probe joints dynamically without requiring the interop member.
            try
            {
                operation = "AssemblyComponentDefinition.Joints enumeration"; Progress.Report(operation);
                dynamic d = def;
                foreach (dynamic joint in d.Joints)
                {
                    string name = "joint";
                    try
                    {
                        name = (string)joint.Name;
                        if (joint.Suppressed) continue;
                        JointRecord record = ReadJoint(joint, flexible);
                        record.Name = prefix + name;
                        relations.Add(new Relation { Joint = record, Path = path, Flexible = flexible });
                    }
                    catch (Exception ex) { refusals.Add(prefix + name + ": assembly joint: " + ex.Message); }
                }
            }
            catch (Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
            catch (System.Runtime.InteropServices.COMException ex) { refusals.Add(prefix + "joints could not be listed: " + ex.Message); }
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

        private static JointRecord ReadJoint(dynamic joint, bool placed)
        {
            dynamic d = joint.Definition;
            // Cast the enum: late binding otherwise formats the raw COM integer in 2016.
            string kind = JointCompatibility.Kind(((AssemblyJointTypeEnum)d.JointType).ToString());
            var record = new JointRecord { Kind = kind, A = JointEntity(d.OriginOne, placed), B = JointEntity(d.OriginTwo, placed) };
            // The gap and the flips need no reading of their own: the parts already stand by them.
            object source = (object)d;
            if (kind == "revolute" || kind == "cylindrical")
            {
                record.TurnLimits = JointCompatibility.ReadLimits(source, true);
                record.Turn = ReadNumber(source, 180 / Math.PI, "AngularPosition");
                record.AlignA = Alignment(source, "AlignmentOne", placed);
                record.AlignB = Alignment(source, "AlignmentTwo", placed);
            }
            if (kind == "slider" || kind == "cylindrical")
            {
                record.TravelLimits = JointCompatibility.ReadLimits(source, false);
                record.Travel = ReadNumber(source, 10, "LinearPosition");
                record.Gap = ReadNumber(source, 10, "Gap");
            }
            try { record.Locked = Convert.ToBoolean(EdgeCompatibility.Property((object)joint, "Locked")); }
            catch (Exception) { } // a joint without the property can't be locked
            return record;
        }

        // The direction a joint side is turned by. It only shows which way a limit counts, so an unread one is null.
        private static ConstraintEntity Alignment(object definition, string member, bool placed)
        {
            try
            {
                object value = EdgeCompatibility.Property(definition, member);
                ConstraintEntity entity = Entity(value, placed);
                if (entity.Kind == "other") entity = Entity(EdgeCompatibility.Property(value, "Geometry"), placed);
                return entity.Dir == null ? null : entity;
            }
            catch (Exception) { return null; }
        }

        private static ConstraintEntity JointEntity(dynamic intent, bool placed)
        {
            // GeometryIntent geometry is a proxy, hence already in assembly space. The
            // intent's evaluated point matters for midpoints and points on curved geometry.
            ConstraintEntity entity = Entity((object)intent.Geometry, placed);
            if (entity.Kind == "other") throw new InvalidOperationException("unsupported joint origin geometry " + entity.Description);
            if (entity.Kind == "sphere") entity.Kind = "point"; // a joint on a sphere is at its centre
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

        static bool Independent(dynamic element)
        {
            try { return (bool)element.Independent; }
            catch (Exception) { return false; }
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
