using System;
using System.Collections.Generic;
using Dutchman.Export;

namespace Dutchman.Export.Tests
{
    /// <summary>A tiny test runner, so CI and the Windows test machine need no test framework.</summary>
    public static class Program
    {
        public sealed class SetbackChamfer { public double SetbackDistance { get { return 0.2; } } }
        public sealed class NoSetbackChamfer { public double SetbackDistance { get { return 0; } } }
        public sealed class LegacyThreadInfo { public string Designation { get { return "M20"; } } }
        public sealed class LimitParameter { public double Value { get; set; } }
        public sealed class LinearLimits
        {
            public bool LinearPositionStartLimitEnabled { get; set; }
            public bool LinearPositionEndLimitEnabled { get; set; }
            public LimitParameter LinearPositionStartLimit { get; set; }
            public LimitParameter LinearPositionEndLimit { get; set; }
        }
        public sealed class Inventor2016Limits
        {
            public bool HasAngularPositionLimits { get; set; }
            public LimitParameter AngularPositionStartLimit { get; set; }
            public LimitParameter AngularPositionEndLimit { get; set; }
            public bool HasLinearPositionStartLimit { get; set; }
            public bool HasLinearPositionEndLimit { get; set; }
            public LimitParameter LinearPositionStartLimit { get; set; }
            public LimitParameter LinearPositionEndLimit { get; set; }
        }
        private static void AssemblyJointTests()
        {
            var unlimited = new Inventor2016Limits();
            Check(JointCompatibility.ReadLimits(unlimited, true) == null, "2016 joint without angle limits maps nothing");
            Check(JointCompatibility.ReadLimits(unlimited, false) == null, "2016 joint without linear limits maps nothing");
            var limited = new Inventor2016Limits { HasAngularPositionLimits = true,
                AngularPositionStartLimit = new LimitParameter { Value = -Math.PI / 2 },
                AngularPositionEndLimit = new LimitParameter { Value = Math.PI / 4 },
                HasLinearPositionStartLimit = true, HasLinearPositionEndLimit = true,
                LinearPositionStartLimit = new LimitParameter { Value = 0 },
                LinearPositionEndLimit = new LimitParameter { Value = 5 } };
            JArr angle2016 = JointCompatibility.ReadLimits(limited, true);
            Check(Math.Abs((double)angle2016[0] + 90) < 1e-9 && Math.Abs((double)angle2016[1] - 45) < 1e-9, "2016 single angle-limit switch reads both ends");
            JArr slide = JointCompatibility.ReadLimits(limited, false);
            Check((double)slide[0] == 0 && (double)slide[1] == 50, "2016 separate linear limit switches");
            limited.HasLinearPositionEndLimit = false;
            try { JointCompatibility.ReadLimits(limited, false); Check(false, "2016 one-sided linear limit refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("one-sided"), "2016 one-sided linear limit named"); }
            var bounded = new LinearLimits { LinearPositionStartLimitEnabled = true,
                LinearPositionEndLimitEnabled = true, LinearPositionStartLimit = new LimitParameter { Value = -2 },
                LinearPositionEndLimit = new LimitParameter { Value = 3 } };
            JArr read = JointCompatibility.ReadLimits(bounded, false);
            Check((double)read[0] == -20 && (double)read[1] == 30, "separate Inventor linear limit switches");
            bounded.LinearPositionEndLimitEnabled = false;
            try { JointCompatibility.ReadLimits(bounded, false); Check(false, "one-sided limit refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("one-sided"), "one-sided limit named"); }
            bounded.LinearPositionStartLimitEnabled = false;
            Check(JointCompatibility.ReadLimits(bounded, false) == null, "disabled endpoints do not read parameters");
            try { JointCompatibility.ReadLimits(new object(), false); Check(false, "missing switches refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("LinearPosition"), "missing switch named"); }
            string[] types = { "Rigid", "Rotational", "Slider", "Cylindrical", "Planar", "Ball" };
            string[] kinds = { "rigid", "revolute", "slider", "cylindrical", "planar", "ball" };
            for (int i = 0; i < types.Length; ++i)
            {
                string kind = JointCompatibility.Kind("k" + types[i] + "JointType");
                Check(kind == kinds[i], "joint type " + types[i]);
                foreach (double[] axis in new[] { new[] { 1.0, 0, 0 }, new[] { 0.0, 0, -2 }, new[] { 2.0, 3, 4 } })
                {
                    var e = new ConstraintEntity { Kind = "axis", Point = new[] { 12.0, -34, 56 }, Dir = axis, Occurrence = "Block:2" };
                    JObj frame = JointCompatibility.Frame(e, kind);
                    double[] x = (double[])frame.Get("x"), z = (double[])frame.Get("z");
                    double dot = 0, xx = 0, zz = 0;
                    for (int j = 0; j < 3; ++j) { dot += x[j]*z[j]; xx += x[j]*x[j]; zz += z[j]*z[j]; }
                    Check(Math.Abs(dot) < 1e-12 && Math.Abs(xx-1) < 1e-12 && Math.Abs(zz-1) < 1e-12, types[i] + " orthonormal frame");
                    Check(((double[])frame.Get("point"))[1] == -34, types[i] + " assembly space point");
                    Check((string)frame.Get("occurrence") == "Block:2", types[i] + " owner");
                }
            }
            Check(JointCompatibility.Kind("kSlideJointType") == "slider", "Inventor 2016 slide maps to slider");
            foreach (string kind in new[] { "slider", "cylindrical" })
            {
                JObj a = JointCompatibility.Frame(new ConstraintEntity { Kind = "axis", Point = new double[3], Dir = new[] { 0.0, 0, 1 }, Occurrence = "Block:1" }, kind);
                foreach (double offset in new[] { -20.0, 0, 30 })
                {
                    JObj b = JointCompatibility.Frame(new ConstraintEntity { Kind = "axis", Point = new[] { 0.0, 0, offset }, Dir = new[] { 0.0, 0, 2 }, Occurrence = "Block:2" }, kind);
                    JointCompatibility.CheckAsBuiltAxes(kind, a, b);
                }
                foreach (bool reversed in new[] { false, true })
                {
                    JObj b = JointCompatibility.Frame(new ConstraintEntity { Kind = "axis", Point = new[] { reversed ? 0.0 : 1, 0, 0 }, Dir = new[] { 0.0, 0, reversed ? -1.0 : 1 }, Occurrence = "Block:2" }, kind);
                    try { JointCompatibility.CheckAsBuiltAxes(kind, a, b); Check(false, "conflicting joint axes refused"); }
                    catch (InvalidOperationException ex) { Check(ex.Message.Contains(kind), "axis refusal identifies joint kind"); }
                }
            }
            string missing = JointCompatibility.MissingPoint("planar face", "kPointIntent", "kCenterPointIntent");
            Check(missing.Contains("kCenterPointIntent") && missing.Contains("no exact"), "face centroid refused by enum without approximation");
            try { JointCompatibility.Kind("kUnknownJointType"); Check(false, "unknown joint refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("kUnknownJointType"), "unknown joint refused by name"); }
            JArr angle = JointCompatibility.Bounds(true, -Math.PI/2, Math.PI, true);
            Check(Math.Abs((double)angle[0]+90) < 1e-10 && Math.Abs((double)angle[1]-180) < 1e-10, "joint radians to degrees");
            JArr distance = JointCompatibility.Bounds(true, -2, 3, false);
            Check((double)distance[0] == -20 && (double)distance[1] == 30, "joint cm to mm");
            Check(JointCompatibility.Bounds(false, 0, 0, false) == null, "unbounded channel");
            foreach (string geometry in new[] { "other", "point", "axis" })
            {
                try
                {
                    JointCompatibility.Frame(new ConstraintEntity { Kind = geometry, Point = new double[3], Dir = new double[3], Occurrence = "Block:1" }, "slider");
                    Check(false, "ambiguous or degenerate origin refused");
                }
                catch (InvalidOperationException) { }
            }
        }

        private static void ThreadChamferTests()
        {
            ThreadChamferCompatibility.CheckSetback("Chamfer1", new NoSetbackChamfer());
            try { ThreadChamferCompatibility.CheckSetback("Chamfer1", new SetbackChamfer()); Check(false, "setback refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Chamfer1") && ex.Message.Contains("SetbackDistance"), "setback named"); }
            Check((string)ThreadChamferCompatibility.Read("Thread1", new LegacyThreadInfo(),
                "ThreadDesignation", "Designation") == "M20", "legacy thread designation");
            try { ThreadChamferCompatibility.Read("Chamfer1", new object(), "Face1", "Face", "ReferenceFace");
                Check(false, "missing reference refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Chamfer1") && ex.Message.Contains("Face1")
                && ex.Message.Contains("Face:") && ex.Message.Contains("ReferenceFace"), "all reference probes named"); }
            Check(ThreadChamferCompatibility.Thread("t", "Thread1", false, "10-32 UNF", false,
                "Body1", new[] { 1.952158007, -1.418325814, 10.0 }) == null, "cosmetic thread has no timeline item");
            string loss = ThreadChamferCompatibility.CosmeticLoss("Thread1", "10-32 UNF");
            Check(loss.Contains("Thread1") && loss.Contains("10-32 UNF") && loss.Contains("cosmetic"), "cosmetic loss named");
            try { ThreadChamferCompatibility.Thread("t", "Thread1", false, "M20", true, "Body1", new[] { 1.0, 0.0, 0.5 });
                Check(false, "modeled thread refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Thread1") && ex.Message.Contains("Modeled"), "modeled refusal named"); }
            try { ThreadChamferCompatibility.Thread("t", "Thread1", false, "M20", false, "Body1", new[] { double.NaN, 0.0, 0.5 });
                Check(false, "invalid thread point refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("ThreadedFace"), "invalid selector named"); }
        }

        private static void ExtrudeTaperTests()
        {
            var regions = new List<Region>();
            foreach (double degrees in new[] { -5.0, 0.0, 5.0 })
            {
                double angle = Units.RadToDeg(degrees * Math.PI / 180);
                foreach (string direction in new[] { "positive", "negative", "symmetric" })
                {
                    string json = W(ModelBuilder.Extrude("e", "Taper", false, "s", regions, "new",
                        ModelBuilder.DistanceExtent(1, direction), angle));
                    Check(json.Contains("\"taper_deg\":" + degrees.ToString(System.Globalization.CultureInfo.InvariantCulture)), "signed taper " + direction);
                    Check(!json.Contains("taper2_deg"), "single side has no inherited second angle");
                }
            }
            foreach (string direction in new[] { "positive", "negative" })
            foreach (bool flip in new[] { false, true })
            foreach (double second in new[] { 0.0, 3.0 })
            {
                bool reverse = (direction == "positive") == flip;
                string json = W(ModelBuilder.Extrude("e", "Taper", false, "s", regions, "new",
                    ModelBuilder.InventorTwoSidesExtent(1, 2, direction, flip), -5, second, reverse));
                Check(json.Contains("\"taper_deg\":" + (reverse ? second : -5)), "taper follows positive distance");
                Check(json.Contains("\"taper2_deg\":" + (reverse ? -5 : second)), "second taper follows negative distance, including zero");
            }
            foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            foreach (bool second in new[] { false, true })
            {
                try {
                    ModelBuilder.Extrude("e", "Taper", false, "s", regions, "new",
                        ModelBuilder.TwoSidesExtent(1, 2), second ? 0 : bad, second ? bad : 0);
                    Check(false, "nonfinite taper refused");
                } catch (InvalidOperationException ex) {
                    Check(ex.Message.Contains(second ? "second side" : "first side"), "invalid source side named");
                }
            }
        }

        private static void BooleanBodyScopeTests()
        {
            object a = new object(), b = new object(), c = new object();
            SolidFeatureCompatibility.CheckAffectedBodies(new[] { a, b }, new[] { b, a });
            foreach (var selected in new[] { new object[0], new[] { b }, new[] { a, c }, new[] { a, a } })
            {
                try { SolidFeatureCompatibility.CheckAffectedBodies(selected, new[] { a, b });
                    Check(false, "subset or invalid scope refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("BooleanBodyScope"), "scope warning named"); }
            }
            // Subset selections name their bodies when every one is established.
            var known = new HashSet<string> { "Solid1", "Solid2" };
            Check(SolidFeatureCompatibility.AffectedBodyTargets(new[] { "Solid1", "Solid2" }, new[] { "Solid2", "Solid1" }, known) == null,
                "all bodies affected needs no targets");
            var subset = SolidFeatureCompatibility.AffectedBodyTargets(new[] { "Solid2" }, new[] { "Solid1", "Solid2" }, known);
            Check(subset.Count == 1 && subset[0] == "Solid2", "subset names its body");
            foreach (var bad in new[] { new string[0], new[] { "Solid3" }, new[] { "Solid2", "Solid2" }, new[] { "" } })
            {
                try { SolidFeatureCompatibility.AffectedBodyTargets(bad, new[] { "Solid1", "Solid2", "Solid3" }, known);
                    Check(false, "unestablished or invalid affected bodies refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("BooleanBodyScope"), "named-body scope refusal named"); }
            }
            Check(SolidFeatureCompatibility.ReplayBodyNameAllowed("Solid3", known), "plain Inventor body name allowed");
            Check(!SolidFeatureCompatibility.ReplayBodyNameAllowed("Body2", known), "engine default name refused");
            Check(!SolidFeatureCompatibility.ReplayBodyNameAllowed("Solid1", known), "duplicate name refused");
            try { EdgeCompatibility.Property(null, "Count"); Check(false, "null source refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Count"), "null read names the member"); }
            // P20b: two 2000 mm3 blocks, but only Solid2 participates in Extrusion3.
            // An unscoped replay cuts both to 1750 mm3 instead of preserving Solid1.
            foreach (string operation in new[] { "join", "cut", "intersect" })
            {
                SolidFeatureCompatibility.CheckBooleanBodyScope(operation, 1);
                foreach (int count in new[] { 0, 2, 3 })
                {
                    bool refused = false;
                    try { SolidFeatureCompatibility.CheckBooleanBodyScope(operation, count); }
                    catch (InvalidOperationException ex) { refused = ex.Message.Contains("BooleanBodyScope")
                        && ex.Message.Contains(operation) && ex.Message.Contains("affected-body selection"); }
                    Check(refused, "ambiguous boolean target refused by name");
                }
            }
            SolidFeatureCompatibility.CheckBooleanBodyScope("new", 2);
        }

        public sealed class StoredBody { }
        public sealed class BodyCollection
        {
            public readonly List<object> Bodies = new List<object>();
            public void Add(object body) { Bodies.Add(body); }
        }
        public sealed class TransientObjects
        {
            public readonly BodyCollection Collection = new BodyCollection();
            public BodyCollection CreateObjectCollection() { return Collection; }
        }
        public sealed class TransientBRep
        {
            public object Source;
            public readonly StoredBody CopyBody = new StoredBody();
            public StoredBody Copy(object body) { Source = body; return CopyBody; }
        }
        public sealed class BaseDefinition
        {
            public BodyCollection BRepEntities;
            public int OutputType;
        }
        public sealed class BaseFeatures
        {
            public BaseDefinition Received;
            public BaseDefinition CreateDefinition() { return new BaseDefinition(); }
            // Inventor 2016 takes a transient body only through a definition.
            public void AddByDefinition(BaseDefinition definition) { Received = definition; }
        }
        private static void StoredBodyTransferTests()
        {
            var source = new StoredBody();
            var objects = new TransientObjects();
            var brep = new TransientBRep();
            var features = new BaseFeatures();
            Dutchman.Export.Inv.StoredBodyTransfer.Add(objects, brep, features, source, 7);
            Check(Object.ReferenceEquals(brep.Source, source), "copy the stored body");
            Check(Object.ReferenceEquals(features.Received.BRepEntities, objects.Collection), "the definition holds the collection");
            Check(features.Received.OutputType == 7, "the definition makes the output asked for");
            Check(features.Received.BRepEntities.Bodies.Count == 1 &&
                Object.ReferenceEquals(features.Received.BRepEntities.Bodies[0], brep.CopyBody),
                "collection contains only the transient copy");
        }

        private static void StoredFallbackTests()
        {
            Func<JObj> shape = delegate { return new JObj().Add("id", "t9").Add("kind", "base_step"); };
            Func<string, string, bool, JObj> refused = delegate(string name, string type, bool suppressed) {
                return ModelBuilder.Unsupported("t2", name, suppressed, type, "not supported yet");
            };
            var timeline = new JArr(new JObj().Add("kind", "sketch"), new JObj().Add("kind", "extrude"),
                refused("Loft1", "LoftFeature", false));
            var warnings = new List<string> { "Loft1: LoftFeature skipped: not supported yet", "Loft1: LoftFeature: not supported yet", "Loft10: LoftFeature skipped: x" };
            var replaced = new JArr();
            JObj loft = (JObj)timeline[2];
            loft.Add("source_values", new JObj().Add("replayable", false));
            Check(StoredFallback.Apply("P1.ipt", timeline, replaced, warnings, shape), "a refused shaping step keeps the shape");
            Check(replaced.Count == 3 && Object.ReferenceEquals(replaced[2], loft) && loft.Get("source_values") != null,
                "the replaced history keeps every step and the refused step's source values");
            JObj root = ModelBuilder.Root("1", "P1.ipt", new JArr(), timeline, new JArr(), warnings, null, replaced);
            Check(Object.ReferenceEquals(root.Get("replaced_timeline"), replaced), "the model has the replaced history");
            Check(ModelBuilder.Root("1", "P1.ipt", new JArr(), timeline, new JArr(), warnings, null, new JArr()).Get("replaced_timeline") == null,
                "a model with its own history has no replaced one");
            Check(timeline.Count == 1 && Object.Equals(((JObj)timeline[0]).Get("kind"), "base_step"), "the shape replaces the history");
            Check(warnings.Count == 2 && warnings[0] == "Loft10: LoftFeature skipped: x" &&
                warnings[1] == "P1.ipt/Loft1: LoftFeature: not supported yet; kept as stored geometry", "the refused step is named once");

            foreach (JObj harmless in new[] { refused("Loft1", "LoftFeature", true), refused("Thread1", "ThreadFeature", false),
                refused("Decal1", "DecalFeature", false) })
            {
                var kept = new JArr(new JObj().Add("kind", "extrude"), harmless);
                Check(!StoredFallback.Apply("P1.ipt", kept, new JArr(), new List<string>(), delegate { throw new Exception("not read"); })
                    && kept.Count == 2, "a suppressed step or one without a shape keeps the history");
            }

            var unread = new JArr(refused("Loft1", "LoftFeature", false));
            var notes = new List<string>();
            var none = new JArr();
            Check(!StoredFallback.Apply("P1.ipt", unread, none, notes, delegate { throw new InvalidOperationException("two bodies"); })
                && unread.Count == 1 && none.Count == 0 && notes.Count == 1 && notes[0].StartsWith("the part's shape is not right: ") && notes[0].EndsWith("two bodies"),
                "an unreadable shape keeps the history and says why");
        }

        public sealed class Shell { public bool IsVoid { get; set; } }
        public sealed class Shells
        {
            public readonly List<Shell> Items = new List<Shell>();
            public int Count { get { return Items.Count; } }
            public Shell this[int i] { get { return Items[i - 1]; } }
        }
        public sealed class LumpedBody { public readonly Shells Lumps = new Shells(); public Shells FaceShells { get { return Lumps; } } }

        private static void LumpTests()
        {
            var body = new LumpedBody();
            body.Lumps.Items.Add(new Shell());
            body.Lumps.Items.Add(new Shell { IsVoid = true });
            var one = Dutchman.Export.Inv.LumpSplit.Pieces(new TransientBRep(), body);
            Check(one.Count == 1 && Object.ReferenceEquals(one[0], body), "one lump with a void stays the body");

            body.Lumps.Items.Add(new Shell());
            bool refused = false;
            try { Dutchman.Export.Inv.LumpSplit.Pieces(new TransientBRep(), body); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "several lumps with a void refuse");

            body.Lumps.Items.RemoveAt(1);
            var brep = new TransientBRep();
            var two = Dutchman.Export.Inv.LumpSplit.Pieces(brep, body);
            Check(two.Count == 2 && Object.ReferenceEquals(brep.Source, body.Lumps.Items[1]), "each lump is copied");

            Func<string, JObj> snapshot = delegate(string bodyName) {
                return StoredShapeCompatibility.Snapshot("t1", "P", bodyName,
                    "ISO-10303-21;\n#1=MANIFOLD_SOLID_BREP('',#2);\nEND-ISO-10303-21;");
            };
            JObj stored = StoredShapeCompatibility.Combine("t1", "P", new[] { snapshot("Solid1"), snapshot("Solid1 (2)") });
            Check(((JArr)stored.Get("step_bodies")).Count == 2, "one stored entry for each solid");
            refused = false;
            try { StoredShapeCompatibility.Combine("t1", "P", new[] { snapshot("Solid1"), snapshot("Solid1") }); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "two solids of one name refuse");

            StoredShapeCompatibility.CheckPieces("Solid1", 2.0, new[] { 1.0, 1.0 });
            refused = false;
            try { StoredShapeCompatibility.CheckPieces("Solid1", 2.0, new[] { 2.0, 2.0 }); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "lumps that don't add up refuse");
        }

        private static void StoredShapeTests()
        {
            string step = "ISO-10303-21;\n#1=MANIFOLD_SOLID_BREP('translator',#2);\nEND-ISO-10303-21;";
            string result = W(StoredShapeCompatibility.Snapshot("t0", "Derived1", "Member's body", step));
            Check(result.Contains("base_step"), "stored shape uses exact STEP kind");
            Check(result.Contains("Member''s body"), "STEP body identity escapes apostrophe");
            Check(!result.Contains("'translator'"), "translator root name replaced");
            foreach (string invalid in new[] { "", step.Replace("END-ISO-10303-21;", ""),
                step + "#3=MANIFOLD_SOLID_BREP('second',#4);" })
            {
                bool refused = false;
                try { StoredShapeCompatibility.Snapshot("t0", "Derived1", "Body", invalid); }
                catch (InvalidOperationException ex) { refused = ex.Message.Contains("Derived1"); }
                Check(refused, "invalid stored shape refuses by name");
            }
        }

        private static void OccurrencePatternTests()
        {
            foreach (string type in new[] { "Rectangular", "Circular", "FeatureBased" })
                Check(OccurrencePatternCompatibility.Supported("k" + type + "OccurrencePatternObject"), type + " supported");
            Check(!OccurrencePatternCompatibility.Supported("kUnknownOccurrencePatternObject"), "unknown pattern refused");
            var unique = OccurrencePatternCompatibility.Unique(new[] { "seed:1", "copy:1", "seed:1", "COPY:1", "mirror:1" }, x => x);
            Check(unique.Count == 3, "seed and expanded duplicates emitted once; mirror retained");
            var fallback = OccurrencePatternCompatibility.Collection("Rectangular:1", alias => {
                if (alias == "OccurrencePatternElements") throw new InvalidOperationException("missing");
                return new object[0];
            }, "OccurrencePatternElements", "PatternElements");
            Check(fallback != null, "legacy collection fallback");
            try {
                OccurrencePatternCompatibility.Collection("Circular:1", alias => null, "Occurrences", "ComponentOccurrences");
                Check(false, "missing collection refused");
            } catch (InvalidOperationException ex) {
                Check(ex.Message.Contains("Circular:1") && ex.Message.Contains("Occurrences") && ex.Message.Contains("ComponentOccurrences"), "refusal names pattern and every probe");
            }
            double[,] mirror = { {-1,0,0,4}, {0,1,0,0}, {0,0,1,0} };
            try { AssemblyPlacement.Rows((r,c) => mirror[r-1,c-1]); Check(false, "reflection refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("mirrored"), "reflection refusal explains body mapping"); }
        }

        public sealed class FlexibleMatrix
        {
            public double[,] Cell { get; set; }
        }
        public sealed class FlexibleProxy
        {
            public FlexibleMatrix Transformation { get; set; }
        }
        private static void FlexiblePlacementTests()
        {
            // Two proxies of the same native child, resolved differently by Inventor.
            var first = new FlexibleProxy { Transformation = new FlexibleMatrix {
                Cell = new double[,] { {0,0,0,0,0}, {0,0,-1,0,12}, {0,1,0,0,4}, {0,0,0,1,0} } } };
            var second = new FlexibleProxy { Transformation = new FlexibleMatrix {
                Cell = new double[,] { {0,0,0,0,0}, {0,0,-1,0,20}, {0,1,0,0,9}, {0,0,0,1,0} } } };
            double[] parent = new double[] {0,-1,0,100, 1,0,0,20, 0,0,1,0};
            double[] firstLocal = Dutchman.Export.Inv.FlexiblePlacement.Local(first, parent);
            double[] secondLocal = Dutchman.Export.Inv.FlexiblePlacement.Local(second, parent);
            Check(Math.Abs(firstLocal[3] - 20) < 1e-8 && Math.Abs(firstLocal[7] + 20) < 1e-8,
                "flexible child converted from root to rotated parent space");
            Check(Math.Abs(secondLocal[3] - 70) < 1e-8 && Math.Abs(secondLocal[7] + 100) < 1e-8,
                "second flexible instance retains its distinct resolved position");
            double[] recomposed = AssemblyPlacement.Compose(parent, secondLocal);
            Check(Math.Abs(recomposed[3] - 200) < 1e-8 && Math.Abs(recomposed[7] - 90) < 1e-8,
                "flexible placement composes back to root context without double translation");
        }

        private static void AssemblyPlacementTests()
        {
            double[,] m = { {0,-1,0,4}, {1,0,0,2}, {0,0,1,3}, {0,0,0,1} };
            double[] rows = AssemblyPlacement.Rows((r,c) => m[r-1,c-1]);
            Near(rows[1], -1, "rotation row order");
            Near(rows[4], 1, "rotation column order");
            Near(rows[3], 40, "X cm to mm");
            Near(rows[7], 20, "Y cm to mm");
            Near(rows[11], 30, "Z cm to mm");
            foreach (double bad in new[] { 0.0, 2.0 })
            {
                try { AssemblyPlacement.Rows((r,c) => c == 4 ? 0 : (r == c ? bad : 0)); Check(false, "non-rigid refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("non-rigid"), "scale/singular refusal"); }
            }
            var docs = new JObj().Add("p", new JObj().Add("bodies", new JArr(new JObj().Add("volume_mm3", 1000.0))));
            var leaf = new JObj().Add("name", "P:1").Add("document", "p").Add("visible", true);
            var items = new JArr(leaf, new JObj().Add("children", new JArr(leaf)),
                new JObj().Add("suppressed", true));
            Check(AssemblyFeature.Refusal("", "Hole1") == "Hole1: assembly feature is not translated; the parts arrive without it", "assembly feature named");
            Check(AssemblyFeature.Refusal("sub:1", "Cut1").StartsWith("sub:1/Cut1: "), "subassembly feature named with its path");
            AssemblyVolume.Validate(docs, items, 2000.0);
            AssemblyVolume.Validate(docs, items, 2000.1);
            try { AssemblyVolume.Validate(docs, items, 3000); Check(false, "volume mismatch refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("2000.000000") && ex.Message.Contains("3000.000000"), "volume refusal includes both rounded totals"); }
            leaf.Add("visible", false);
            AssemblyVolume.Validate(docs, items, 2000); // a hidden occurrence still counts toward mass; visibility does not remove geometry

        }
        public sealed class FlatHole { public bool FlatBottom { get { return true; } } }
        public sealed class AngleParameter { public double Value { get { return Math.PI * 118 / 180; } } }
        public sealed class DrilledHole
        {
            public bool FlatBottom { get { return false; } }
            public object BottomTipAngle { get { return new AngleParameter(); } }
        }
        public sealed class LegacyHole
        {
            public bool FlatBottomed { get { return false; } }
            public double DrillPointAngle { get { return Math.PI / 2; } }
        }
        public sealed class InvalidHole
        {
            public bool FlatBottom { get { return false; } }
            public double BottomTipAngle { get { return double.NaN; } }
        }
        private static void HoleTests()
        {
            Near(HoleCompatibility.TipAngleDegrees(new FlatHole(), "counterbore"), 180, "flat bottom");
            Near(HoleCompatibility.TipAngleDegrees(new DrilledHole(), "simple"), 118, "parameter angle radians");
            Near(HoleCompatibility.TipAngleDegrees(new LegacyHole(), "simple"), 90, "legacy angle fallback");
            try { HoleCompatibility.TipAngleDegrees(new object(), "simple"); Check(false, "missing flat bottom refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("FlatBottom") && ex.Message.Contains("FlatBottomed"), "all flat probes named"); }
            try { HoleCompatibility.TipAngleDegrees(new InvalidHole(), "simple"); Check(false, "invalid angle refused"); }
            catch (InvalidOperationException) { Check(true, "invalid angle refused"); }
            try { HoleCompatibility.TipAngleDegrees(new DrilledHole(), "countersink"); Check(false, "conical countersink refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("countersink"), "conical variant named"); }
            try { HoleCompatibility.Read(new object(), "SpotFaceDepth", "CBoreDepth"); Check(false, "missing depth refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("SpotFaceDepth") && ex.Message.Contains("CBoreDepth"), "all depth probes named"); }
        }
        private static int _failed;
        private static int _passed;

        private static void Check(bool condition, string what)
        {
            if (condition) { _passed++; return; }
            _failed++;
            Console.Error.WriteLine("FAIL: " + what);
        }

        private static void Near(double actual, double expected, string what)
        {
            Check(Math.Abs(actual - expected) < 1e-9, what + ": expected " + expected + " got " + actual);
        }

        private static string W(object v) { return Json.Write(v, false); }

        private static void CurvedRegionTests()
        {
            var cap = new Region(); var outer = new Loop(true); cap.Loops.Add(outer);
            ModelBuilder.AddArcBoundary(outer, 0, 0, 1, 0, Math.PI);
            outer.Boundary.Add(new[] { -1.0,0,1,0 });
            double[] p = ModelBuilder.InteriorPoint(cap);
            Check(p[1] > 1e-6 && p[0]*p[0]+p[1]*p[1] < 1-1e-6, "circle with chord interior");
            var lens = new Region(); outer = new Loop(true); lens.Loops.Add(outer);
            ModelBuilder.AddArcBoundary(outer, 0, 0, 1, -Math.PI/3, 2*Math.PI/3);
            ModelBuilder.AddArcBoundary(outer, 1, 0, 1, 2*Math.PI/3, 2*Math.PI/3);
            p = ModelBuilder.InteriorPoint(lens);
            Check(p[0]*p[0]+p[1]*p[1] < 1 && (p[0]-1)*(p[0]-1)+p[1]*p[1] < 1, "crossed arcs interior");
            var ring = new Region(); outer = new Loop(true); var hole = new Loop(false);
            ring.Loops.Add(outer); ring.Loops.Add(hole);
            ModelBuilder.AddArcBoundary(outer, 0, 0, 2, 0, 2*Math.PI);
            ModelBuilder.AddArcBoundary(hole, 0, 0, 1, 0, 2*Math.PI);
            p = ModelBuilder.InteriorPoint(ring);
            double r = p[0]*p[0]+p[1]*p[1];
            Check(r > 1+1e-6 && r < 4-1e-6, "annulus avoids hole and boundaries");
        }

        private static bool InsidePolygon(IList<double[]> edges, double x, double y)
        {
            bool inside = false;
            foreach (double[] e in edges)
                if ((e[1]>y) != (e[3]>y) && x < e[0]+(y-e[1])*(e[2]-e[0])/(e[3]-e[1])) inside = !inside;
            return inside;
        }

        private static void NurbsInteriorTests()
        {
            // Closed spline in the shape of X09a: clamped, degree 4, 20 poles around a loop.
            double[] poles = new double[40];
            for (int i = 0; i < 19; i++)
            {
                double a = 2*Math.PI*i/19;
                poles[2*i] = 3*Math.Cos(a); poles[2*i+1] = 2*Math.Sin(a);
            }
            poles[38] = poles[0]; poles[39] = poles[1];
            double[] knots = new double[25];
            for (int i = 5; i < 20; i++) knots[i] = (i-4)/16.0;
            for (int i = 20; i < 25; i++) knots[i] = 1;
            NurbsData spline = SketchCurveCompatibility.Data(4, poles, knots, new double[0], false);
            var region = new Region(); var loop = new Loop(true); region.Loops.Add(loop);
            ModelBuilder.AddNurbsBoundary(loop, spline, 0);
            Check(loop.Boundary.Count > 16 && loop.BoundaryError > 0 && loop.BoundaryError <= 6e-6*1.0001,
                "spline boundary has chords and a bound within tolerance");
            // Chords start and end on the curve's end poles.
            Near(loop.Boundary[0][0], poles[0], "spline chord starts at first pole");
            Near(loop.Boundary[loop.Boundary.Count-1][2], poles[38], "spline chord ends at last pole");
            double[] p = ModelBuilder.InteriorPoint(region);
            Check(InsidePolygon(loop.Boundary, p[0], p[1]), "spline interior point inside");
            double nearest = double.MaxValue;
            foreach (double[] e in loop.Boundary)
            {
                double vx=e[2]-e[0], vy=e[3]-e[1], d=vx*vx+vy*vy;
                double t=d==0 ? 0 : Math.Max(0, Math.Min(1, ((p[0]-e[0])*vx+(p[1]-e[1])*vy)/d));
                double ax=p[0]-e[0]-t*vx, ay=p[1]-e[1]-t*vy;
                nearest = Math.Min(nearest, Math.Sqrt(ax*ax+ay*ay));
            }
            Check(nearest > 4*loop.BoundaryError, "spline interior point clears four times the bound");

            // Thin crescent: two cubic Bezier curves sharing end points, 0.02 apart at the middle.
            double[] upper = { -5,0, -2,0.9, 2,0.9, 5,0 }, lower = { -5,0, -2,0.88, 2,0.88, 5,0 };
            double[] bez = { 0,0,0,0,1,1,1,1 };
            var crescent = new Region(); var cl = new Loop(true); crescent.Loops.Add(cl);
            ModelBuilder.AddNurbsBoundary(cl, SketchCurveCompatibility.Data(3, upper, bez, new double[0], false), 0);
            ModelBuilder.AddNurbsBoundary(cl, SketchCurveCompatibility.Data(3, lower, bez, new double[0], false), 0);
            p = ModelBuilder.InteriorPoint(crescent);
            Check(InsidePolygon(cl.Boundary, p[0], p[1]) && p[1] > 0 && p[1] < 0.9, "crescent interior point inside");

            // Ellipse as rational NURBS (positive weights, homogeneous subdivision).
            NurbsData ellipse = SketchCurveCompatibility.EllipseData(1, -1, 3, 4, 5, 2, 0, 2*Math.PI);
            var disk = new Region(); var el = new Loop(true); disk.Loops.Add(el);
            ModelBuilder.AddNurbsBoundary(el, ellipse, 0);
            p = ModelBuilder.InteriorPoint(disk);
            double ux = (p[0]-1)*0.6+(p[1]+1)*0.8, uy = -(p[0]-1)*0.8+(p[1]+1)*0.6; // axis frame
            Check(ux*ux/25+uy*uy/4 < 1-1e-6, "ellipse interior point inside the exact ellipse");
            // Every chord end lies on the exact ellipse.
            bool onCurve = true;
            foreach (double[] e in el.Boundary)
            {
                double qx = (e[0]-1)*0.6+(e[1]+1)*0.8, qy = -(e[0]-1)*0.8+(e[1]+1)*0.6;
                if (Math.Abs(qx*qx/25+qy*qy/4-1) > 1e-9) onCurve = false;
            }
            Check(onCurve, "ellipse chord ends lie on the ellipse");

            // Segment cap: an absurd tolerance demand refuses by name.
            var capLoop = new Loop(true);
            Check(Refusal(delegate { ModelBuilder.AddNurbsBoundary(capLoop, spline, 1e-300); })
                .Contains("nurbs_boundary_segment_cap"), "segment cap names its refusal");
            // Interior knot above the degree is refused by name.
            double[] k2 = { 0,0,0,0.5,0.5,0.5,1,1,1 };
            double[] c2 = { 0,0, 1,1, 2,0, 3,1, 4,0, 5,1 };
            Check(Refusal(delegate { ModelBuilder.AddNurbsBoundary(new Loop(true),
                SketchCurveCompatibility.Data(2, c2, k2, new double[0], false), 0); }).Contains("nurbs_boundary_knots"),
                "over-multiple interior knot named");
        }

        public sealed class OldChamfer { public double Distance { get { return 0.2; } } }
        public sealed class NewChamfer { public string ChamferType { get { return "new-kind"; } } }
        public sealed class Inventor2016Chamfer
        {
            public string Kind;
            public string DefinitionType { get { return Kind; } }
        }
        public sealed class FeatureChamfer { public string DefinitionType { get { return "feature-kind"; } } }
        public sealed class TwoChamfer
        {
            public double Distance1 { get { return 1; } }
            public double Distance2 { get { return 2; } }
        }
        public sealed class AngleChamfer { public double Angle { get { return 0.5; } } }
        public sealed class DistanceChamferDefinition { }
        public sealed class TwoDistancesChamferDefinition { }
        public sealed class DistanceAndAngleChamferDefinition { }
        public sealed class DistanceChamferDef { }
        public sealed class TwoDistancesChamferDef { }
        public sealed class DistanceAndAngleChamferDef { }
        public sealed class DirectEdges { public object Edges { get { return this; } } }
        public sealed class OldEdges { public object ChamferedEdgesValue = new object();
            public object ChamferedEdges { get { return ChamferedEdgesValue; } } }
        public sealed class CollectionEdges { public object EdgeCollection { get { return this; } } }
        public sealed class RollbackChamfer
        {
            public bool Before;
            public readonly object Selection = new object();
            public object ChamferedEdges { get { return Before ? Selection : null; } }
        }
        public sealed class RollbackEdgeSet
        {
            public bool RolledBack;
            public int Edges { get { if (!RolledBack) throw new InvalidOperationException("consumed"); return 3; } }
        }
        private static void CompatibilityTests()
        {
            var failures = new List<string>();
            Func<object, string> name = delegate(object value) { return (string)value; };
            Check(EdgeCompatibility.ChamferKind(new FeatureChamfer(), new NewChamfer(), name, failures) == "new-kind" && failures.Count == 0, "definition type takes priority");
            Check(EdgeCompatibility.ChamferKind(new FeatureChamfer(), new OldChamfer(), name, failures) == "feature-kind", "feature type fallback");
            failures.Clear();
            Check(EdgeCompatibility.ChamferKind(new object(), new OldChamfer(), name, failures) == "kEqualDistanceChamfer", "2016 Distance signature");
            Check(failures[0].Contains("Definition.ChamferType"), "failed property and step retained");
            Check(EdgeCompatibility.ChamferKind(new object(), new TwoChamfer(), name, failures) == "kTwoDistancesChamfer", "two distance signature");
            Check(EdgeCompatibility.ChamferKind(new object(), new AngleChamfer(), name, failures) == "kDistanceAndAngleChamfer", "angle signature");
            try { EdgeCompatibility.ChamferKind(new object(), new object(), name, failures); Check(false, "missing kind refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Definition.Distance"), "missing kind names probes"); }
            object[] definitions = { new DistanceChamferDefinition(), new TwoDistancesChamferDefinition(), new DistanceAndAngleChamferDefinition() };
            string[] kinds = { "kEqualDistanceChamfer", "kTwoDistancesChamfer", "kDistanceAndAngleChamfer" };
            for (int i = 0; i < definitions.Length; i++)
                Check(EdgeCompatibility.ChamferKind(new object(), definitions[i], name, failures) == kinds[i], "runtime subtype " + kinds[i]);
            object[] definitions2016 = { new DistanceChamferDef(), new TwoDistancesChamferDef(), new DistanceAndAngleChamferDef() };
            for (int i = 0; i < definitions2016.Length; i++)
                Check(EdgeCompatibility.ChamferKind(new object(), definitions2016[i], name, failures) == kinds[i], "2016 runtime subtype " + kinds[i]);
            string[] inventorKinds = { "kDistance", "kTwoDistances", "kDistanceAndAngle" };
            for (int i = 0; i < inventorKinds.Length; i++)
            {
                var feature = new Inventor2016Chamfer { Kind = inventorKinds[i] };
                Check(EdgeCompatibility.ChamferKind(feature, new object(), delegate(object value) {
                    return EdgeCompatibility.ChamferDefinitionKind((string)value);
                }, failures) == kinds[i], "2016 DefinitionType mapping " + inventorKinds[i]);
            }
            Check(EdgeCompatibility.ChamferDefinitionKind("unknown") == "unknown",
                "unknown definition kind preserved for explicit refusal");
            // Distinct wrappers with the same transient key represent the same face.
            Func<object, object> faceKey = delegate(object face) { return ((double[])face)[0]; };
            Func<object, double> faceNormal = delegate(object face) { return ((double[])face)[1]; };
            object top = new double[] { 10, 1 }, side = new double[] { 20, 0 };
            foreach (bool reverse in new[] { false, true })
            {
                object first = reverse ? side : top, other = reverse ? top : side;
                Check(!EdgeCompatibility.ChamferReferenceFlip(new double[] { 10, 1 }, first, other, faceKey, faceNormal), "top reference independent of edge face enumeration");
                Check(EdgeCompatibility.ChamferReferenceFlip(new double[] { 20, 0 }, first, other, faceKey, faceNormal), "side reference independent of edge face enumeration");
            }
            try { EdgeCompatibility.ChamferReferenceFlip(new double[] { 30, 1 }, top, side, faceKey, faceNormal); Check(false, "non-adjacent reference refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("not adjacent"), "non-adjacent reference named"); }
            var selected = new OldEdges();
            failures.Clear();
            Check(object.ReferenceEquals(EdgeCompatibility.SelectedEdges(selected, new DirectEdges(), failures),
                selected.ChamferedEdgesValue) && failures.Count == 0, "2016 feature selection without guessed definition members");
            try { EdgeCompatibility.SelectedEdges(new DirectEdges(), new OldEdges(), failures); Check(false, "missing feature edges refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Feature.ChamferedEdges")
                && !ex.Message.Contains("Definition.Edges"), "only actual 2016 member named"); }
            selected.ChamferedEdgesValue = null;
            try { EdgeCompatibility.SelectedEdges(selected, new DirectEdges(), failures); Check(false, "null consumed selection refused"); }
            catch (InvalidOperationException) { Check(true, "no fabricated edge fallback"); }
            var consumed = new RollbackChamfer();
            object recovered = EdgeCompatibility.WithRollback(delegate { consumed.Before = true; },
                delegate { consumed.Before = false; }, delegate {
                    return EdgeCompatibility.SelectedEdges(consumed, new object(), new List<string>());
                });
            Check(object.ReferenceEquals(recovered, consumed.Selection) && !consumed.Before,
                "2016 consumed chamfer selection recovered and marker restored");
            var edges = new RollbackEdgeSet();
            try { int unused = edges.Edges; Check(unused < 0, "final edges should fail"); }
            catch (InvalidOperationException) { Check(true, "consumed edges fail before rollback"); }
            int count = EdgeCompatibility.WithRollback(delegate { edges.RolledBack = true; },
                delegate { edges.RolledBack = false; }, delegate { return edges.Edges; });
            Check(count == 3 && !edges.RolledBack, "rollback reads edges and restores");
            try { EdgeCompatibility.WithRollback<int>(delegate { edges.RolledBack = true; },
                delegate { edges.RolledBack = false; }, delegate { throw new InvalidOperationException("read"); }); }
            catch (InvalidOperationException) { Check(!edges.RolledBack, "failed read restores"); }
            try { EdgeCompatibility.WithRollback<int>(delegate { edges.RolledBack = true; throw new InvalidOperationException("move"); },
                delegate { edges.RolledBack = false; }, delegate { return 0; }); }
            catch (InvalidOperationException) { Check(!edges.RolledBack, "failed marker move restores"); }
        }

        public sealed class LegacyPatternInput { public int XCount { get { return 4; } } }
        public sealed class PartialPatternInput
        {
            public object Definition { get { return new object(); } }
            public int XCount { get { return 5; } }
        }
        public sealed class ModernPatternDefinition { public int XCount { get { return 6; } } }
        // Inventor 2016 rectangular patterns spell the spacing mode XDirectionSpacingType.
        public sealed class LegacyRectInput { public string XDirectionSpacingType { get { return "kFitted"; } } }
        public sealed class ModernPatternInput
        {
            public object Definition { get { return new ModernPatternDefinition(); } }
            public int XCount { get { return 99; } }
        }

        // Inventor 2016 has neither Definition nor MirrorPlane on MirrorFeature.
        public sealed class LegacyMirrorInput
        {
            public object MirrorPlaneEntity { get; set; }
        }

        private static void FeatureInputTests()
        {
            object planeEntity = new object();
            var mirror = new LegacyMirrorInput { MirrorPlaneEntity = planeEntity };
            Check(object.ReferenceEquals(EdgeCompatibility.FeatureInput(mirror, "MirrorPlaneEntity"), planeEntity),
                "Inventor 2016 mirror reads exact plane entity without Definition");
            try { EdgeCompatibility.FeatureInput(new LegacyMirrorInput(), "MirrorPlaneEntity");
                Check(false, "missing mirror plane refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("MirrorPlaneEntity"),
                "missing mirror plane diagnostic names actual member"); }
            ModelBuilder.MirrorFeatureSources("kIdenticalCompute", new[] { "ExtrudeFeature", "RevolveFeature" });
            Check(ModelBuilder.MirrorBodyCombine(false, false), "body mirror joins original");
            Check(!ModelBuilder.MirrorBodyCombine(false, true), "body mirror creates new body");
            try { ModelBuilder.MirrorBodyCombine(true, true); Check(false, "source removal refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Mirror_remove_original"), "source removal refusal named"); }
            Check(true, "identical extrude/revolve feature mirror accepted");
            try { ModelBuilder.MirrorFeatureSources("kAdjustToModelCompute", new[] { "ExtrudeFeature" }); Check(false, "adjust compute refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Mirror_features") && ex.Message.Contains("kAdjustToModelCompute"), "adjust compute refusal named"); }
            ModelBuilder.MirrorFeatureSources("kIdenticalCompute", new[] { "HoleFeature", "FilletFeature", "ChamferFeature" });
            Check(true, "identical hole/fillet/chamfer feature mirror accepted");
            try { ModelBuilder.MirrorFeatureSources("kIdenticalCompute", new[] { "ExtrudeFeature", "FlangeFeature" }); Check(false, "flange source refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("FlangeFeature"), "unreplayable source kind named"); }
            var mirrorTimeline = new JArr(new JObj().Add("name", "Hole1").Add("kind", "hole"));
            ModelBuilder.MirrorExportedSource("Hole1", mirrorTimeline);
            Check(true, "exported mirror source accepted");
            foreach (string state in new[] { "missing", "unsupported", "suppressed", "duplicate" })
            {
                var entries = new JArr();
                if (state != "missing") entries.Add(new JObj().Add("name", "Source")
                    .Add("kind", state == "unsupported" ? "unsupported" : "hole")
                    .Add("suppressed", state == "suppressed"));
                if (state == "duplicate") entries.Add(new JObj().Add("name", "Source").Add("kind", "hole"));
                try { ModelBuilder.MirrorExportedSource("Source", entries); Check(false, "invalid source refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("Source") && ex.Message.Contains("not supported yet"), "mirror source refusal " + state); }
            }
            string oblique = W(ModelBuilder.MirrorPlane(new[] { 0.5, -1.0, 2.0 }, new[] { 0.0, 3.0, 4.0 }));
            Check(oblique.Contains("\"origin\":[5,-10,20]") && oblique.Contains("\"normal\":[0,0.6,0.8]"),
                "mirror preserves offset and oblique geometry in millimetres");
            Check((int)EdgeCompatibility.FeatureInput(new LegacyPatternInput(), "XCount") == 4, "legacy direct input");
            Check((int)EdgeCompatibility.FeatureInput(new PartialPatternInput(), "XCount") == 5, "partial definition fallback");
            Check((int)EdgeCompatibility.FeatureInput(new ModernPatternInput(), "XCount") == 6, "definition wins");
            try { EdgeCompatibility.FeatureInput(new object(), "XCount"); Check(false, "missing input refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Definition.XCount") && ex.Message.Contains("Feature.XCount"), "both read failures retained"); }
            Check(ModelBuilder.MirrorPrincipalPlane(new[] { 0.0, 4, 2 }, new[] { -1.0, 0, 0 }) == "YZ", "mirror plane ignores tangential origin and normal sign");
            Check(ModelBuilder.MirrorPrincipalPlane(new double[3], new[] { 0.0, 1, 0 }) == "XZ", "mirror XZ");
            Check(ModelBuilder.MirrorPrincipalPlane(new double[3], new[] { 0.0, 0, 1 }) == "XY", "mirror XY");
            foreach (double[] origin in new[] { new[] { 1.0, 0, 0 }, new[] { double.NaN, 0, 0 } })
            {
                try { ModelBuilder.MirrorPrincipalPlane(origin, new[] { 1.0, 0, 0 }); Check(false, "offset mirror refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("Mirror_plane"), "mirror refusal named"); }
            }
            try { ModelBuilder.MirrorPrincipalPlane(new double[3], new[] { 1.0, 1, 0 }); Check(false, "oblique mirror refused"); }
            catch (InvalidOperationException) { }
        }

        // A stand-in for a mirror in Inventor: every field can be made to fail on its own.
        private static JObj MirrorValues(JArr timeline, string compute, string failing, params string[] parents)
        {
            Func<string, object, object> give = delegate(string field, object value) {
                if (field == failing) throw new InvalidOperationException(field + " unavailable");
                return value;
            };
            return ModelBuilder.MirrorSourceValues(delegate(string field) {
                if (field == "origin") return give(field, new[] { 0.5, -1.0, 2.0 });
                if (field == "normal") return give(field, new[] { 0.0, 3.0, 4.0 });
                return give(field, field == "count" ? (object)parents.Length : compute);
            }, delegate(int index, string field) {
                string[] parent = parents[index - 1].Split(':');
                return give(field + index, field == "name" ? parent[0] : parent[1]);
            }, timeline);
        }

        private static void MirrorSourceValueTests()
        {
            const string plane = "\"plane\":{\"origin\":[5,-10,20],\"normal\":[0,0.6,0.8]}";
            const string identical = ",\"compute_type\":\"kIdenticalCompute\"";
            const string flange = "{\"id\":\"f2\",\"name\":\"Flange1\",\"type\":\"FlangeFeature\"}";
            const string hole = "{\"id\":\"f3\",\"name\":\"Hole1\",\"type\":\"HoleFeature\"}";
            Func<JArr> parts = delegate { return new JArr(
                new JObj().Add("id", "f1").Add("name", "Face1").Add("kind", "sheet_face"),
                new JObj().Add("id", "f2").Add("name", "Flange1").Add("kind", "flange"),
                new JObj().Add("id", "f3").Add("name", "Hole1").Add("kind", "hole")); };
            JArr timeline = parts();

            string one = W(MirrorValues(timeline, "kIdenticalCompute", null, "Flange1:FlangeFeature"));
            Check(one == "{\"replayable\":false," + plane + identical + ",\"features\":[" + flange + "],\"unread\":[]}",
                "mirrored flange keeps plane, compute type, and source: " + one);
            string two = W(MirrorValues(timeline, "kIdenticalCompute", null, "Hole1:HoleFeature", "Flange1:FlangeFeature"));
            Check(two.Contains("\"features\":[" + hole + "," + flange + "]") && two.Contains("\"unread\":[]"),
                "mirrored hole and flange keep Inventor's order, not the timeline's: " + two);
            Check(W(MirrorValues(timeline, "kAdjustToModelCompute", null, "Hole1:HoleFeature")).Contains("\"compute_type\":\"kAdjustToModelCompute\""),
                "a refused compute type keeps its Inventor name");

            string noNormal = W(MirrorValues(timeline, "kIdenticalCompute", "normal", "Flange1:FlangeFeature"));
            Check(noNormal.Contains("\"plane\":{\"origin\":[5,-10,20]}") && noNormal.Contains(flange)
                && noNormal.Contains("\"unread\":[\"plane.normal: normal unavailable\"]"), "an unread normal keeps the origin: " + noNormal);
            JObj noPlane = ModelBuilder.MirrorSourceValues(delegate(string field) {
                if (field == "count") return 1;
                if (field == "compute_type") return "kIdenticalCompute";
                throw new InvalidOperationException("expected a work plane or planar face");
            }, delegate(int index, string field) { return field == "name" ? "Flange1" : "FlangeFeature"; }, timeline);
            Check(!noPlane.Has("plane") && W(noPlane).Contains(identical + ",\"features\":[" + flange + "]")
                && ((JArr)noPlane.Get("unread")).Count == 2, "an unreadable plane keeps everything else: " + W(noPlane));
            foreach (double[] bad in new[] { null, new double[3], new[] { double.NaN, 0, 1 }, new[] { double.PositiveInfinity, 0, 0 }, new double[2] })
            {
                double[] vector = bad;
                // Writing it proves that no NaN reaches the file.
                string text = W(ModelBuilder.MirrorSourceValues(delegate(string field) {
                    return field == "normal" ? vector : field == "origin" ? new double[3] : field == "count" ? (object)1 : "kIdenticalCompute";
                }, delegate(int index, string field) { return field == "name" ? "Flange1" : "FlangeFeature"; }, timeline));
                Check(text.Contains("\"plane\":{\"origin\":[0,0,0]}") && text.Contains("\"plane.normal: "), "an invalid normal is unread: " + text);
            }

            string missing = W(MirrorValues(timeline, "kIdenticalCompute", null, "Flange9:FlangeFeature", "Hole1:HoleFeature"));
            Check(missing.Contains("\"features\":[{\"name\":\"Flange9\",\"type\":\"FlangeFeature\"}," + hole + "]")
                && missing.Contains("\"unread\":[\"features[1].id: Flange9 has no exported timeline entry\"]"),
                "a source without an entry is named and keeps its place: " + missing);
            timeline.Add(new JObj().Add("id", "f4").Add("name", "Hole1").Add("kind", "hole"));
            Check(W(MirrorValues(timeline, "kIdenticalCompute", null, "Hole1:HoleFeature")).Contains("features[1].id: Hole1 has 2 timeline entries"),
                "an ambiguous source gets no guessed id");
            timeline = parts();
            timeline.Add(new JObj().Add("id", "f4").Add("name", "Solid1").Add("kind", "hole"));
            string body = W(MirrorValues(timeline, "kIdenticalCompute", null, "Solid1:SurfaceBody"));
            Check(body.Contains("{\"name\":\"Solid1\",\"type\":\"SurfaceBody\"}") && body.Contains("Solid1 is a body, not a feature"),
                "a mirrored body never gets a feature's id: " + body);

            foreach (string failing in new[] { "compute_type", "count", "name1", "type1" })
            {
                string text = W(MirrorValues(timeline, "kIdenticalCompute", failing, "Flange1:FlangeFeature", "Hole1:HoleFeature"));
                Check(text.Contains(failing + " unavailable") && text.Contains(plane), failing + " fails alone: " + text);
                Check(text.Contains(identical) == (failing != "compute_type"), "compute type unless it failed: " + failing);
                Check(text.Contains(hole) == (failing != "count"), "the other source survives " + failing);
            }
            Check(W(MirrorValues(timeline, "47399", null, "Flange1:FlangeFeature")).Contains("compute_type: Inventor has no name for the value 47399"),
                "an unknown compute type is unread, not a number");
            Check(W(MirrorValues(timeline, "kIdenticalCompute", null)).Contains("features: the list of mirrored features is empty"),
                "an empty list is unread");

            // The refusal and the entry around the values stay as they were.
            string why = Refusal(delegate { ModelBuilder.MirrorFeatureSources("kIdenticalCompute", new[] { "FlangeFeature" }); });
            Check(why == "Mirror_features: mirrored FlangeFeature is not supported yet: no exact replay path", "flange mirror refusal text");

            // A replayable mirror: still accepted, its plane is written as before, and looking changes no timeline.
            timeline = parts();
            string before = W(timeline);
            ModelBuilder.MirrorExportedSource("Hole1", timeline);
            ModelBuilder.MirrorFeatureSources("kIdenticalCompute", new[] { "HoleFeature" });
            Check(W(ModelBuilder.MirrorPlane(new[] { 0.5, -1.0, 2.0 }, new[] { 0.0, 3.0, 4.0 })) == "{\"origin\":[5,-10,20],\"normal\":[0,0.6,0.8]}",
                "a replayable mirror's plane is unchanged");
            MirrorValues(timeline, "kIdenticalCompute", null, "Hole1:HoleFeature");
            Check(W(timeline) == before, "reading source values leaves the timeline alone");
        }

        public sealed class Shell2016
        {
            public int FaceSetCount { get; set; }
            public object InputFaces { get; set; }
        }

        private static string Refusal(Action a)
        {
            try { a(); return null; } catch (InvalidOperationException ex) { return ex.Message; }
        }

        public sealed class SplitFeature2016
        {
            public bool SplitBody { get { return true; } }
            public object SplitTool { get { return "plane"; } }
        }

        private static void ShellThickenSplitTests()
        {
            Check(SolidFeatureCompatibility.ShellDirection(41217) == "inside", "shell inside");
            Check(SolidFeatureCompatibility.ShellDirection(41218) == "outside", "shell outside");
            Check(SolidFeatureCompatibility.ShellDirection(41219) == "both", "shell both sides");
            Check(Refusal(delegate { SolidFeatureCompatibility.ShellDirection(1); }) != null, "unknown shell direction refused");
            JArr top = new JArr(new JArr(20.0, 15.0, 20.0));
            string both = W(SolidFeatureCompatibility.Shell("t2", "Shell1", false, 1.0, 41219, top));
            Check(both.Contains("\"kind\":\"shell\"") && both.Contains("\"direction\":\"both\"") && both.Contains("\"thickness_mm\":1"), "shell both: " + both);
            string closed = W(SolidFeatureCompatibility.Shell("t2", "Shell1", false, 1.0, 41217, new JArr()));
            Check(closed.Contains("\"faces\":[]"), "closed void shell keeps an empty face list: " + closed);
            Check(Refusal(delegate { SolidFeatureCompatibility.Shell("t2", "Shell1", false, 0.0, 41217, top); }) != null, "zero wall refused");

            string join = W(SolidFeatureCompatibility.ThickenAsOffset("t3", "Thicken1", false, 2.0, 20993, 20481, false, false, false, top));
            Check(join.Contains("\"kind\":\"offset_faces\"") && join.Contains("\"distance_mm\":2"), "thicken join positive: " + join);
            string cut = W(SolidFeatureCompatibility.ThickenAsOffset("t3", "Thicken1", false, 2.0, 20994, 20482, false, false, false, top));
            Check(cut.Contains("\"distance_mm\":-2"), "thicken cut negative: " + cut);
            int[][] refused = { new[] { 20995, 20481 }, new[] { 20993, 20484 }, new[] { 20993, 20485 }, new[] { 20994, 20481 }, new[] { 20993, 20482 }, new[] { 7, 20481 } };
            foreach (int[] r in refused)
            {
                int[] c = r;
                Check(Refusal(delegate { SolidFeatureCompatibility.ThickenAsOffset("t3", "T", false, 2.0, c[0], c[1], false, false, false, top); }) != null,
                    "thicken " + c[0] + "/" + c[1] + " refused");
            }
            Check(Refusal(delegate { SolidFeatureCompatibility.ThickenAsOffset("t3", "T", false, 2.0, 20993, 20481, true, false, false, top); }) != null, "face chain refused");
            Check(Refusal(delegate { SolidFeatureCompatibility.ThickenAsOffset("t3", "T", false, 2.0, 20993, 20481, false, false, true, top); }) != null, "blending refused");

            string used;
            var feature = new SplitFeature2016();
            object mode = SolidFeatureCompatibility.FirstInput(feature, "Split mode", new[] { "SplitType", "SplitBody" }, out used);
            Check(used == "SplitBody" && SolidFeatureCompatibility.SplitMode(mode, null) == "body", "split mode falls back past a missing name");
            string missing = Refusal(delegate { string u; SolidFeatureCompatibility.FirstInput(feature, "Split tool", new[] { "ToolA", "ToolB" }, out u); });
            Check(missing != null && missing.Contains("ToolA") && missing.Contains("ToolB"), "every name tried is listed: " + missing);
            Check(SolidFeatureCompatibility.SplitMode("kTrimSolidSplit", null) == "trim", "trim mode");
            // kTrimSolid and kSplitPart are both 32769: the number decides, and it is a trim.
            Check(SolidFeatureCompatibility.SplitMode(32769, delegate(object v) { return "kSplitPart"; }) == "trim", "E03b/E03c shared 32769 is a trim, not a split part");
            Check(SolidFeatureCompatibility.SplitMode(32770, null) == "face", "split faces number");
            Check(SolidFeatureCompatibility.SplitMode(32771, delegate(object v) { return "kSplitPart"; }) == "body", "split body number");
            Check(SolidFeatureCompatibility.SplitMode(7, null).StartsWith("other"), "unknown split number is not a body split");
            SolidFeatureCompatibility.CheckSplitBodies(1, 2);
            foreach (int[] counts in new[] { new[] { 1, 1 }, new[] { 2, 3 }, new[] { 1, 3 }, new[] { 0, 1 } })
                Check(Refusal(delegate { SolidFeatureCompatibility.CheckSplitBodies(counts[0], counts[1]); }).Contains("Split"),
                    "split body count " + counts[0] + "->" + counts[1] + " refused");
            Check(SolidFeatureCompatibility.SplitMode("kSplitFacesSplit", null) == "face", "face mode");
            double[] o = { 20, 0, 0 }; double[] n = { 1, 0, 0 };
            Check(SolidFeatureCompatibility.TrimSide(o, n, new[] { 20.0, -3, -4 }, new[] { 30.0, 3, 4 }) == "positive", "trim positive side");
            Check(SolidFeatureCompatibility.TrimSide(o, n, new[] { 10.0, -3, -4 }, new[] { 20.0, 3, 4 }) == "negative", "trim negative side");
            Check(Refusal(delegate { SolidFeatureCompatibility.TrimSide(o, n, new[] { 10.0, -3, -4 }, new[] { 30.0, 3, 4 }); }).Contains("Split_trim"), "ambiguous trim refused");
            string split = W(SolidFeatureCompatibility.SplitBody("t4", "Split1", false, "body", "Body1", o, n));
            Check(split.Contains("\"kind\":\"split\"") && split.Contains("\"body\":\"Body1\"") && split.Contains("\"normal\":[1,0,0]"), "split body: " + split);
            Check(Refusal(delegate { SolidFeatureCompatibility.SplitBody("t4", "S", false, "trim", "Body1", o, n); }) != null, "trim refused");
            Check(Refusal(delegate { SolidFeatureCompatibility.SplitBody("t4", "S", false, "face", "Body1", o, n); }) != null, "face mode is not a body split");
            JArr pts = new JArr(); pts.Add(new JArr(1.0, 2.0, 3.0));
            string sf = W(SolidFeatureCompatibility.SplitFace("t5", "Split1", false, "Body1", pts, o, n, null));
            Check(sf.Contains("\"kind\":\"split_face\"") && sf.Contains("\"faces\":[[1,2,3]]") && sf.Contains("\"plane\""), "face split by plane");
            string sfs = W(SolidFeatureCompatibility.SplitFace("t5", "Split1", false, "Body1", pts, null, null, "t2"));
            Check(sfs.Contains("\"sketch\":\"t2\"") && !sfs.Contains("\"plane\""), "face split by sketch");
            Check(Refusal(delegate { SolidFeatureCompatibility.SplitFace("t5", "S", false, "Body1", new JArr(), o, n, null); }) != null, "face split without faces refused");
            Check(Refusal(delegate { SolidFeatureCompatibility.SplitFace("t5", "S", false, "Body1", pts, o, n, "t2"); }) != null, "face split with two tools refused");
            Check(SolidFeatureCompatibility.SplitFaceToolRefusal("SurfaceBody").Contains("SurfaceBody"), "unsupported face-split tool named");
            Check(Refusal(delegate { SolidFeatureCompatibility.SplitBody("t4", "S", false, "body", null, o, n); }) != null, "multi-body split refused");
        }

        private static void SolidFeatureTests()
        {
            var faces = new object();
            var shell = new Shell2016 { FaceSetCount = 0, InputFaces = faces };
            Check(SolidFeatureCompatibility.ShellFaceSetCount(shell) == 0, "2016 shell default thickness");
            Check(object.ReferenceEquals(SolidFeatureCompatibility.ShellInputFaces(shell), faces), "2016 shell input faces preserved");
            shell.FaceSetCount = 2;
            Check(SolidFeatureCompatibility.ShellFaceSetCount(shell) == 2, "shell overrides cannot be lost");
            shell.InputFaces = null;
            try { SolidFeatureCompatibility.ShellInputFaces(shell); Check(false, "null shell faces refused"); }
            catch (InvalidOperationException) { Check(true, "null shell faces refused"); }
            foreach (string kind in new[] { "CoilFeature", "SweepFeature" })
            {
                int reads = 0;
                string reason = ModelBuilder.FeatureReadRefusal(kind, delegate(string path) {
                    reads++; throw new InvalidOperationException("unavailable"); });
                Check(reads >= 7 && reason.Contains("Operation=unavailable"), "all solid feature options audited despite dispatch failures");
            }
        }

        private static void LoftWallTests()
        {
            Func<object, string, object> none = delegate(object o, string n) { throw new InvalidOperationException("unavailable"); };
            try { LoftWallCompatibility.Read("RibFeature", new object(), none, "Thickness", "RibThickness"); Check(false, "missing rib thickness refused"); }
            catch (InvalidOperationException ex)
            {
                Check(ex.Message.Contains("Thickness | Definition.Thickness | RibThickness | Definition.RibThickness"), "rib refusal names every spelling tried");
            }
            Func<object, string, object> second = delegate(object o, string n) {
                if (n == "RibThickness") return 0.2; throw new InvalidOperationException("x"); };
            Check((double)LoftWallCompatibility.Read("RibFeature", new object(), second, "Thickness", "RibThickness") == 0.2, "fallback spelling read");
            Check(LoftWallCompatibility.Optional(new object(), none, "CenterLine") == null, "optional miss is null");
            LoftWallCompatibility.RequireMatchingSectionEdges(new[] { 3, 3 });
            LoftWallCompatibility.RequireMatchingSectionEdges(new[] { 1, 1 });
            foreach (int[] counts in new[] { new[] { 3, 1 }, new[] { 1, 3 }, new[] { 3, 3, 1 }, new[] { 4, 6 }, new[] { 4, 4, 6, 4 } })
            {
                try { LoftWallCompatibility.RequireMatchingSectionEdges(counts); Check(false, "mixed loft refused"); }
                catch (InvalidOperationException ex)
                {
                    int mismatch = 1;
                    while (counts[mismatch] == counts[0]) mismatch++;
                    Check(ex.Message.Contains("LoftFeature") && ex.Message.Contains("not supported yet")
                        && ex.Message.Contains("section 1 has " + counts[0] + " edges")
                        && ex.Message.Contains("section " + (mismatch + 1) + " has " + counts[mismatch] + " edges")
                        && ex.Message.Contains("Split the section with fewer edges")
                        && ex.Message.Contains("same number of edges")
                        && ex.Message.Contains("automatic section mapping") && ex.Message.Contains("mass may differ"),
                        "mixed loft names both counts, sections, and corrective action");
                }
            }
            JArr profiles = new JArr(new JObj().Add("point", new JArr(1, 1)));
            IList<JObj> two = new List<JObj> { LoftWallCompatibility.Section("a", profiles), LoftWallCompatibility.Section("b", profiles) };
            string loft = W(LoftWallCompatibility.Loft("l", "Loft1", false, two,
                new List<JObj> { LoftWallCompatibility.Rail("a", new[] { "c1" }) }, null, false, "new"));
            Check(loft.Contains("\"kind\":\"loft\"") && loft.Contains("\"rails\"") && loft.Contains("\"operation\":\"new\""), "loft with rail serialized");
            try { LoftWallCompatibility.Loft("l", "L", false, two, new List<JObj>(), null, true, "new"); Check(false, "closed loft refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Closed"), "closed loft refused by name"); }
            try { LoftWallCompatibility.Loft("l", "L", false, new List<JObj> { two[0] }, new List<JObj>(), null, false, "new"); Check(false, "one section refused"); }
            catch (InvalidOperationException) { Check(true, "one section refused"); }
            try { LoftWallCompatibility.RequireFreeCondition("LoftFeature", "section 1", "kTangentCondition"); Check(false, "tangent condition refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("kTangentCondition"), "tangent condition refused by name"); }
            LoftWallCompatibility.RequireFreeCondition("LoftFeature", "section 1", "kFreeCondition");
            LoftWallCompatibility.RegularLoftOptions("kRegularLoft", "kFreeLoftCondition", "kFreeLoftCondition",
                false, null, null);
            LoftWallCompatibility.RegularLoftOptions("kLoftWithRails", "kFreeLoftCondition", "kFreeLoftCondition",
                false, null, null);
            Check(W(LoftWallCompatibility.EndpointConnector("line", 0, 1)).Contains("\"at\":0"), "map start endpoint at zero");
            Check(W(LoftWallCompatibility.EndpointConnector("line", 1, 0)).Contains("\"at\":1"), "map end endpoint at one");
            Check(Refusal(delegate { LoftWallCompatibility.EndpointConnector("line", 1, 1); }) != null, "interior map point refused");
            Check(Refusal(delegate { LoftWallCompatibility.EndpointConnector("line", 0, 0); }) != null, "degenerate map point refused");
            Check(Refusal(delegate { LoftWallCompatibility.EndpointConnector(null, 0, 1); }) != null, "missing map curve refused");
            foreach (string condition in new[] { "", "kSharpPointLoftCondition", "kSmoothLoftCondition", "kDirectionLoftCondition", "34305" })
                Check(Refusal(delegate { LoftWallCompatibility.RequireFreeCondition("LoftFeature", "LastSectionCondition", condition); }) != null,
                    "unknown or constrained loft condition refused: " + condition);
            foreach (string type in new[] { "kLoftWithCenterline", "kLoftWithAreaGraphSections", "unknown" })
                Check(Refusal(delegate { LoftWallCompatibility.RegularLoftOptions(type, "kFreeLoftCondition", "kFreeLoftCondition",
                    false, null, null); }) != null, "loft topology refused: " + type);
            Check(Refusal(delegate { LoftWallCompatibility.RegularLoftOptions("kRegularLoft", "kFreeLoftCondition", "kTangentLoftCondition",
                false, null, null); }).Contains("LastSectionCondition"), "definition last condition retained");
            Check(Refusal(delegate { LoftWallCompatibility.RegularLoftOptions("kRegularLoft", "kFreeLoftCondition", "kFreeLoftCondition",
                false, new object(), null); }).Contains("MapPointCurves"), "mapping curves never silently dropped");
            Check(Refusal(delegate { LoftWallCompatibility.RegularLoftOptions("kRegularLoft", "kFreeLoftCondition", "kFreeLoftCondition",
                true, null, null); }).Contains("Closed"), "closed option retained");
            Check(Refusal(delegate { LoftWallCompatibility.RegularLoftOptions("kRegularLoft", "kFreeLoftCondition", "kFreeLoftCondition",
                false, null, new object()); }).Contains("Centerline"), "centerline never silently dropped");
            Check(Refusal(delegate { LoftWallCompatibility.RegularLoftOptions("kRegularLoft", "kFreeLoftCondition", "kFreeLoftCondition",
                false, null, null); }) == null, "unmerged tangent faces do not refuse a regular loft");
            Check(LoftWallCompatibility.MergeTangentFacesNote("Loft1", true) == null, "merged tangent faces need no note");
            Check(LoftWallCompatibility.MergeTangentFacesNote("Loft1", false).Contains("MergeTangentFaces=false"), "unmerged tangent faces are recorded as a note");
            string rib = W(LoftWallCompatibility.Wall("r", "Rib1", false, false, "s", new[] { "p1" }, 0.2, 1.2, true, false, true, false));
            Check(rib.Contains("\"kind\":\"rib\"") && rib.Contains("\"direction\":\"normal\"") && rib.Contains("\"thickness_mm\":2")
                && rib.Contains("\"depth_mm\":12") && rib.Contains("\"symmetric\":true"), "rib serialized in mm");
            Check(W(LoftWallCompatibility.Wall("r", "Web1", false, true, "s", new[] { "p1" }, 0.2, null, false, false, false, true))
                .Contains("\"kind\":\"web\""), "web kind");
            try { LoftWallCompatibility.Wall("r", "R", false, false, "s", new[] { "p1" }, 0, null, false, false, false, false); Check(false, "zero thickness refused"); }
            catch (InvalidOperationException) { Check(true, "zero thickness refused"); }
            Check(LoftWallCompatibility.EmbossMode("kEmbossFromFace") == "emboss", "emboss mode");
            Check(LoftWallCompatibility.EmbossMode("kEngraveFromFace") == "engrave", "engrave mode");
            try { LoftWallCompatibility.EmbossMode("kEmbossAndEngraveFromFace"); Check(false, "combined emboss refused"); }
            catch (InvalidOperationException) { Check(true, "combined emboss refused"); }
            try { LoftWallCompatibility.EmbossMode("7"); Check(false, "unknown emboss type refused"); }
            catch (InvalidOperationException) { Check(true, "unknown emboss type refused"); }
            string emboss = W(LoftWallCompatibility.Emboss("e", "Emboss1", false, "s",
                new List<IList<string>> { new List<string> { "l1", "l2" } }, new[] { 2.0, 1.5, 1.0 }, 0.1, "engrave"));
            Check(emboss.Contains("\"kind\":\"emboss\"") && emboss.Contains("\"mode\":\"engrave\"") && emboss.Contains("\"depth\":1")
                && emboss.Contains("\"face\":[20,15,10]"), "emboss serialized in mm");
        }

        // Stand-ins for the documented loft members. Fail names one member that throws, as a COM read can.
        public class LoftFake
        {
            public static string Fail;
            public string Type { get; set; }
            protected static T Get<T>(string member, T value)
            {
                if (Fail == member) throw new InvalidOperationException(member + " failed");
                return value;
            }
        }
        public sealed class LoftFakeList
        {
            private readonly object[] _items;
            public LoftFakeList(params object[] items) { _items = items; }
            public int Count { get { return _items.Length; } }
            public object this[int index] { get { return _items[index - 1]; } }
        }
        public sealed class LoftFakePoint
        {
            public double X { get; set; }
            public double Y { get; set; }
            public double Z { get; set; }
        }
        public sealed class LoftFakePointEntity : LoftFake
        {
            public LoftFakePoint At = new LoftFakePoint { X = 1, Y = 2, Z = 3 };
            public object Geometry3d { get { if (Type != "kSketchPointObject") throw new MissingMemberException("Geometry3d"); return At; } }
            public object Geometry { get { if (Type != "kSketchPoint3DObject") throw new MissingMemberException("Geometry"); return At; } }
            public object Point { get { if (Type != "kWorkPointObject" && Type != "kVertexObject") throw new MissingMemberException("Point"); return At; } }
        }
        public sealed class LoftFakePlane : LoftFake
        {
            public object Plane { get { return Get("Plane", this); } }
            public object Geometry { get { return this; } }
            public object RootPoint { get { return new LoftFakePoint { Z = 4 }; } }
            public object Normal { get { return new LoftFakePoint { Z = 1 }; } }
        }
        public sealed class LoftFakeRail : LoftFake
        {
            public object Curve = new LoftFake { Type = "kProfileObject" };
            public bool Conditions;
            public object Rail { get { return Get("Rail", Curve); } }
            public object HasConditions { get { return Get("HasConditions", (object)Conditions); } }
            public object Condition { get { return Get("RailCondition", "kSmoothLoftCondition"); } }
            public object Impact { get { return Get("RailImpact", new LimitParameter { Value = 1.5 }); } }
        }
        public sealed class LoftFakeMap : LoftFake
        {
            public object[] Entities;
            public object PointCount { get { return Get("PointCount", (object)Entities.Length); } }
            public object GetPositionPoint(int index) { return Get("GetPositionPoint", new LoftFakePoint { X = index }); }
            public void GetPosition(int index, out object entity, out double result)
            {
                entity = Get("GetPosition", Entities[index - 1]);
                result = 0.25;
            }
        }
        public sealed class LoftFakeFace : LoftFake
        {
            public object Evaluator { get { return this; } }
            public object Area { get { return Get("Area", (object)1.5); } }
        }
        public sealed class LoftFakeBody : LoftFake
        {
            public bool Solid = true;
            public object IsSolid { get { return Get("IsSolid", (object)Solid); } }
            public object Faces { get { return Get("Faces", new LoftFakeList(new LoftFakeFace(), new LoftFakeFace())); } }
            [System.Runtime.CompilerServices.IndexerName("Volume")]
            public double this[double precision] { get { return Get("Volume", 2.0); } }
        }
        public sealed class LoftFakeDefinition : LoftFake
        {
            public object SectionList, RailList = new LoftFakeList(), Maps, Angle = new LimitParameter { Value = Math.PI / 6 };
            public string Kind = "kRegularLoft", First = "kFreeLoftCondition", Last = "kFreeLoftCondition";
            public object LoftType { get { return Get("LoftType", Kind); } }
            public object Operation { get { return Get("Operation", "kJoinOperation"); } }
            public object Closed { get { return Get("Closed", (object)false); } }
            public object MergeTangentFaces { get { return Get("MergeTangentFaces", (object)true); } }
            public object Sections { get { return Get("Sections", SectionList); } }
            public object LoftRails { get { return Get("LoftRails", RailList); } }
            public object CenterPath = new LoftFake { Type = "kPathObject" };
            public object Centerline { get { return Get("Centerline", CenterPath); } }
            public object MapPointCurves { get { return Get("MapPointCurves", Maps); } }
            public object FirstSectionCondition { get { return Get("FirstSectionCondition", First); } }
            public object LastSectionCondition { get { return Get("LastSectionCondition", Last); } }
            public object FirstSectionAngle { get { return Get("FirstSectionAngle", Angle); } }
            public object LastSectionAngle { get { return Get("LastSectionAngle", (object)(Math.PI / 2)); } }
            public object FirstSectionImpact { get { return Get("FirstSectionImpact", new LimitParameter { Value = 2 }); } }
            public object LastSectionImpact { get { return Get("LastSectionImpact", (object)0.5); } }
            public object FirstSectionDirectionReversed { get { return Get("FirstSectionDirectionReversed", (object)true); } }
            public object LastSectionDirectionReversed { get { return Get("LastSectionDirectionReversed", (object)false); } }
            public object LastSectionTangentPlane { get { return Get("LastSectionTangentPlane", new LoftFakePlane { Type = "kWorkPlaneObject" }); } }
        }
        public sealed class LoftFakeFeature : LoftFake
        {
            public LoftFakeDefinition Loft;
            public object Bodies = new LoftFakeList(new LoftFakeBody());
            public object Definition { get { return Get("Definition", Loft); } }
            public object SurfaceBodies { get { return Get("SurfaceBodies", Bodies); } }
        }

        private static LoftSourceHost LoftHost()
        {
            return new LoftSourceHost {
                EnumName = delegate(object value, string type) { return (string)value; },
                Profile = delegate(object section) { return new JObj().Add("sketch", "t1"); },
                Path = delegate(object path) { return new JObj().Add("sketch", "t2"); },
                Curve = delegate(object entity) { return new JObj().Add("sketch", "t1").Add("curve", "l1"); },
                ResultNote = delegate { return null; }
            };
        }

        private static string LoftUnread(JObj values)
        {
            List<string> all = new List<string>();
            foreach (object entry in (JArr)values.Get("unread")) all.Add((string)entry);
            return string.Join("\n", all.ToArray());
        }

        private static LoftFake LoftProfile() { return new LoftFake { Type = "kProfileObject" }; }

        // Every value the reader knows: a point section, a rail with conditions, two constrained ends, and a map curve.
        private static LoftFakeFeature FullLoft()
        {
            return new LoftFakeFeature { Loft = new LoftFakeDefinition {
                Kind = "kLoftWithRails", First = "kAngleLoftCondition", Last = "kTangentToPlaneLoftCondition",
                SectionList = new LoftFakeList(LoftProfile(), LoftProfile(), new LoftFakePointEntity { Type = "kWorkPointObject" }),
                RailList = new LoftFakeList(new LoftFakeRail { Conditions = true }),
                Maps = new LoftFakeList(new LoftFakeMap { Entities = new object[] { new LoftFake { Type = "kSketchLineObject" },
                    new LoftFake { Type = "kSketchLineObject" }, new LoftFakePointEntity { Type = "kWorkPointObject" } } }) } };
        }

        private static void LoftSourceTests()
        {
            LoftFake.Fail = null;
            // Unequal sections: the case the replay refuses.
            LoftFakeFeature plain = new LoftFakeFeature { Loft = new LoftFakeDefinition {
                SectionList = new LoftFakeList(LoftProfile(), LoftProfile()) } };
            string text = W(LoftSourceValues.Read(plain, LoftHost()));
            Check(text == "{\"replayable\":false,\"loft_type\":\"kRegularLoft\",\"operation\":\"kJoinOperation\",\"closed\":false,"
                + "\"merge_tangent_faces\":true,\"sections\":[{\"sketch\":\"t1\"},{\"sketch\":\"t1\"}],\"rails\":[],"
                + "\"first_condition\":\"kFreeLoftCondition\",\"last_condition\":\"kFreeLoftCondition\",\"map_curves\":[],"
                + "\"result\":[{\"solid\":true,\"volume_mm3\":2000,\"area_mm2\":300}],\"unread\":[]}", "plain loft source values: " + text);

            JObj full = LoftSourceValues.Read(FullLoft(), LoftHost());
            text = W(full);
            Check(LoftUnread(full) == "", "complete loft leaves nothing unread: " + LoftUnread(full));
            Check(text.Contains("{\"point\":[10,20,30]}],\"rails\""), "point section in model space, last");
            Check(text.Contains("\"rails\":[{\"sketch\":\"t2\",\"condition\":\"kSmoothLoftCondition\",\"weight\":1.5}]"), "rail with its condition");
            Check(text.Contains("\"first_condition\":\"kDirectionLoftCondition\",\"first_angle_deg\":30,\"first_weight\":2,\"first_direction_reversed\":true"),
                "first end; the two names of one enum value are written as one");
            Check(text.Contains("\"last_condition\":\"kTangentToPlaneLoftCondition\",\"last_angle_deg\":90,\"last_weight\":0.5,"
                + "\"last_direction_reversed\":false,\"last_tangent_plane\":{\"point\":[0,0,40],\"normal\":[0,0,1]}"), "last end with its plane");
            Check(text.Contains("\"map_curves\":[{\"points\":[{\"point\":[10,0,0],\"sketch\":\"t1\",\"curve\":\"l1\",\"position\":0.25},"
                + "{\"point\":[20,0,0],\"sketch\":\"t1\",\"curve\":\"l1\",\"position\":0.25},{\"point\":[30,0,0]}]}]"), "map points in section order: " + text);

            foreach (string point in new[] { "kSketchPointObject", "kSketchPoint3DObject", "kWorkPointObject", "kVertexObject" })
            {
                plain.Loft.SectionList = new LoftFakeList(new LoftFakePointEntity { Type = point }, LoftProfile());
                Check(W(LoftSourceValues.Read(plain, LoftHost())).Contains("\"sections\":[{\"point\":[10,20,30]},{\"sketch\":\"t1\"}]"), point + " section");
            }

            // One failing member is named, and every other value stays.
            string[,] cases = {
                { "LoftType", "loft_type" }, { "Operation", "operation" }, { "Closed", "closed" }, { "MergeTangentFaces", "merge_tangent_faces" },
                { "Sections", "sections" }, { "LoftRails", "rails" }, { "Rail", "rails[0]" }, { "HasConditions", "rails[0].has_conditions" },
                { "RailCondition", "rails[0].condition" }, { "RailImpact", "rails[0].weight" },
                { "FirstSectionCondition", "first_condition" }, { "FirstSectionAngle", "first_angle_deg" }, { "FirstSectionImpact", "first_weight" },
                { "FirstSectionDirectionReversed", "first_direction_reversed" }, { "LastSectionCondition", "last_condition" },
                { "LastSectionAngle", "last_angle_deg" }, { "LastSectionImpact", "last_weight" },
                { "LastSectionDirectionReversed", "last_direction_reversed" }, { "LastSectionTangentPlane", "last_tangent_plane" },
                { "Plane", "last_tangent_plane" }, { "MapPointCurves", "map_curves" }, { "PointCount", "map_curves[0]" },
                { "SurfaceBodies", "result" }, { "IsSolid", "result[0].solid" }, { "Volume", "result[0].volume_mm3" },
                { "Faces", "result[0].area_mm2" }, { "Area", "result[0].area_mm2" } };
            for (int i = 0; i < cases.GetLength(0); i++)
            {
                LoftFake.Fail = cases[i, 0];
                JObj partial = LoftSourceValues.Read(FullLoft(), LoftHost());
                LoftFake.Fail = null;
                Check(LoftUnread(partial) == cases[i, 1] + ": " + cases[i, 0] + " failed", "only " + cases[i, 1] + " is unread: " + LoftUnread(partial));
                foreach (KeyValuePair<string, object> value in full.Items)
                    Check(partial.Has(value.Key) || value.Key == cases[i, 1] || cases[i, 0] == "LastSectionCondition" && value.Key == "last_tangent_plane",
                        value.Key + " survives a failing " + cases[i, 0]);
            }
            LoftFake.Fail = "GetPosition";
            JObj mapped = LoftSourceValues.Read(FullLoft(), LoftHost());
            LoftFake.Fail = "GetPositionPoint";
            JObj unmapped = LoftSourceValues.Read(FullLoft(), LoftHost());
            LoftFake.Fail = "Definition";
            JObj nothing = LoftSourceValues.Read(FullLoft(), LoftHost());
            LoftFake.Fail = null;
            Check(W(mapped).Contains("{\"point\":[10,0,0]}") && LoftUnread(mapped).Contains("map_curves[0].points[2].position: GetPosition failed"),
                "map points survive without their curves");
            Check(W(unmapped).Contains("{\"sketch\":\"t1\",\"curve\":\"l1\",\"position\":0.25}")
                && LoftUnread(unmapped).Contains("map_curves[0].points[0].point: GetPositionPoint failed"), "map curves survive without their points");
            foreach (string key in new[] { "definition", "sections", "rails", "operation", "closed", "first_condition", "last_condition", "map_curves" })
                Check(("\n" + LoftUnread(nothing)).Contains("\n" + key + ": "), key + " is named when there is no definition");
            Check(nothing.Has("result"), "the result doesn't need the definition");

            // A section that can't be written keeps its place.
            LoftFakeFeature edges = new LoftFakeFeature { Loft = new LoftFakeDefinition { SectionList = new LoftFakeList(LoftProfile(),
                new LoftFake { Type = "kEdgeLoopObject" }, LoftProfile()) } };
            JObj gap = LoftSourceValues.Read(edges, LoftHost());
            Check(W(gap.Get("sections")) == "[{\"sketch\":\"t1\"},{},{\"sketch\":\"t1\"}]" && LoftUnread(gap).StartsWith("sections[1]: ")
                && LoftUnread(gap).Contains("kEdgeLoopObject"), "edge section named in its place");
            LoftSourceHost host = LoftHost();
            host.Profile = delegate { throw new InvalidOperationException("open profile path"); };
            Check(LoftUnread(LoftSourceValues.Read(edges, host)).Contains("sections[2]: open profile path"), "every unreadable section is named");
            host = LoftHost();
            host.EnumName = delegate(object value, string type) { return type == "LoftConditionEnum" ? "34999" : (string)value; };
            JObj unknown = LoftSourceValues.Read(edges, host);
            Check(!unknown.Has("first_condition") && LoftUnread(unknown).Contains("first_condition: LoftConditionEnum has no name for 34999"), "unknown enum value");

            // Values without a clear number, an odd map, and rails that should be there.
            LoftFakeFeature odd = FullLoft();
            odd.Loft.Angle = "30 deg";
            odd.Loft.RailList = new LoftFakeList();
            odd.Loft.Maps = new LoftFakeList(new LoftFakeMap { Entities = new object[] { LoftProfile() } });
            string gaps = LoftUnread(LoftSourceValues.Read(odd, LoftHost()));
            Check(gaps.Contains("first_angle_deg: ") && gaps.Contains("rails: ") && gaps.Contains("map_curves[0]: it has 1 points"), "odd values are named: " + gaps);
            odd.Loft.Angle = double.NaN;
            JObj notFinite = LoftSourceValues.Read(odd, LoftHost());
            Check(LoftUnread(notFinite).Contains("first_angle_deg: FirstSectionAngle is not finite") && W(notFinite).Length > 0, "a bad number can't stop the export");
            odd.Loft.RailList = null;
            Check(LoftUnread(LoftSourceValues.Read(odd, LoftHost())).Contains("rails: LoftRails is null"), "missing rail list named");

            odd.Loft.Kind = "kLoftWithCenterline";
            JObj centered = LoftSourceValues.Read(odd, LoftHost());
            Check(W(centered.Get("centerline")) == "{\"sketch\":\"t2\"}" && W(centered.Get("rails")) == "[]", "center line instead of rails");
            odd.Loft.Kind = "kLoftWithAreaGraphSections";
            Check(LoftUnread(LoftSourceValues.Read(odd, LoftHost())).Contains("section_dimensions: "), "area graph sections are never dropped silently");

            // Later features change the bodies, so the loft's own result can't be measured.
            host = LoftHost();
            host.ResultNote = delegate { return "Hole1 comes after the loft"; };
            JObj buried = LoftSourceValues.Read(plain, host);
            Check(!buried.Has("result") && (string)buried.Get("result_note") == "Hole1 comes after the loft" && LoftUnread(buried) == "", "result note is not a gap");
            plain.Bodies = new LoftFakeList(new LoftFakeBody { Solid = false });
            Check(W(LoftSourceValues.Read(plain, LoftHost()).Get("result")) == "[{\"solid\":false,\"area_mm2\":300}]", "a surface has no volume");

            // {"sketch": id} only when the profile is the whole sketch.
            SketchBuilder square = new SketchBuilder("t9", "Square", false);
            Loop loop = new Loop(true);
            loop.Curves.Add(square.AddLine(0, 0, 1, 0, false));
            loop.Curves.Add(square.AddLine(1, 0, 1, 1, false));
            loop.Curves.Add(square.AddLine(1, 1, 0, 0, false));
            square.AddLine(0, 0, 5, 5, true);
            Region region = new Region { Point = new[] { 0.6, 0.3 }, SourceRegionCount = 1 };
            region.Loops.Add(loop);
            IList<Region> regions = new List<Region> { region };
            string chosen = "{\"sketch\":\"t9\",\"profiles\":[{\"point\":[6,3]}]}";
            Check(W(LoftSourceValues.Profile(square, regions, false)) == "{\"sketch\":\"t9\"}", "whole sketch, construction ignored");
            Check(W(LoftSourceValues.Profile(square, regions, true)) == chosen, "a sketch with unreadable curves names its region");
            loop.Trimmed = true;
            Check(W(LoftSourceValues.Profile(square, regions, false)) == chosen, "a trimmed curve names its region");
            loop.Trimmed = false;
            Check(W(LoftSourceValues.Path(square, loop.Curves, false)) == "{\"sketch\":\"t9\"}", "whole sketch as a rail");
            square.AddCircle(9, 9, 1, false);
            Check(W(LoftSourceValues.Profile(square, regions, false)) == chosen, "another curve in the sketch names the region");
            Check(W(LoftSourceValues.Path(square, new[] { "l2", "l1" }, false)) == "{\"sketch\":\"t9\",\"profiles\":[{\"curves\":[\"l2\",\"l1\"]}]}",
                "part of a sketch as a rail keeps the curve order");
            Check(Refusal(delegate { LoftSourceValues.Path(square, new string[0], false); }) != null, "empty rail refused");

            // A rail finds a spline that a reversed profile turned, from either end.
            SketchBuilder spline = new SketchBuilder("t8", "Spline", false);
            string first = spline.AddSpline(SketchCurveCompatibility.ReadProfile(new SplineGeometry(), 5256, false));
            Check(spline.AddProfileSpline(SketchCurveCompatibility.ReadProfile(new SplineGeometry(), 5256, false),
                SketchCurveCompatibility.ReadProfile(new SplineGeometry(), 5256, true)) == first && spline.EntityCount == 1,
                "a reversed spline profile turns the spline");
            foreach (bool opposed in new[] { false, true })
                Check(spline.FindSpline(SketchCurveCompatibility.ReadProfile(new SplineGeometry(), 5256, opposed)) == first,
                    "spline found after its reversal");
            Check(spline.FindSpline(SketchCurveCompatibility.ReadProfile(new ClosedSplineGeometry(), 5256, false)) == null, "other spline not found");
        }

        public sealed class TrimmedSplineGeometry
        {
            public void GetBSplineInfo(out int order, out int poles, out int knots,
                out bool rational, out bool periodic, out bool closed)
            { order = 3; poles = 3; knots = 6; rational = false; periodic = false; closed = false; }
            public void GetBSplineData(out double[] poles, out double[] knots, out double[] weights)
            { poles = new[] { 0.0, 0.0, 0.5, 1.0, 1.25, 1.0 }; knots = new[] { 0.0, 0.0, 0.0, 1.0, 1.0, 1.0 }; weights = new double[0]; }
        }

        // Stands in for the add-in's sketch reader: a sketch with a line and a spline, put in the timeline when
        // it is first needed.
        private static SketchBuilder StateSketch(ExportState state, string name)
        {
            SketchBuilder sketch;
            if (state.Context.SketchesByName.TryGetValue(name, out sketch)) return sketch;
            sketch = new SketchBuilder(state.Context.NextId(), name, false);
            sketch.Plane = ModelBuilder.Plane(new double[] { 0, 0, 0 }, new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 });
            sketch.AddLine(3, 0, 0, 0, false);
            sketch.AddSpline(SketchCurveCompatibility.ReadProfile(new SplineGeometry(), 5256, false));
            state.Context.SketchesByName[name] = sketch;
            state.Timeline.Add(sketch.Build());
            return sketch;
        }

        // Stands in for the add-in's profile reader: the spline as "natural", "reversed", or "trimmed", closed by the line.
        private static IList<Region> StateProfile(ExportState state, string shape, out SketchBuilder sketch)
        {
            sketch = StateSketch(state, "Sketch1");
            object geometry = shape == "trimmed" ? (object)new TrimmedSplineGeometry() : new SplineGeometry();
            Loop loop = new Loop(true);
            sketch.AddProfileSpline(loop, SketchCurveCompatibility.ReadProfile(geometry, 5256, false),
                SketchCurveCompatibility.ReadProfile(geometry, 5256, shape == "reversed"));
            loop.Curves.Add("l1");
            Region region = new Region { SourceRegionCount = 1 };
            region.Loops.Add(loop);
            return new List<Region> { region };
        }

        // Stands in for a feature that reads its profile: one curve of Sketch1, closed by the line.
        private static IList<Region> OnceRegions(ExportState state, object geometry, int code, bool opposed, out SketchBuilder sketch)
        {
            if (!state.Context.SketchesByName.TryGetValue("Sketch1", out sketch))
            {
                sketch = new SketchBuilder(state.Context.NextId(), "Sketch1", false);
                sketch.Plane = ModelBuilder.Plane(new double[] { 0, 0, 0 }, new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 });
                sketch.AddLine(3, 0, 0, 0, false);
                sketch.AddSpline(SketchCurveCompatibility.ReadProfile(geometry, code, false));
                state.Context.SketchesByName["Sketch1"] = sketch;
                state.Timeline.Add(sketch.Build());
            }
            Loop loop = new Loop(true);
            sketch.AddProfileSpline(loop, SketchCurveCompatibility.ReadProfile(geometry, code, false),
                SketchCurveCompatibility.ReadProfile(geometry, code, opposed));
            loop.Curves.Add("l1");
            Region region = new Region { SourceRegionCount = 1 };
            region.Loops.Add(loop);
            return new List<Region> { region };
        }

        private static JArr OnceFeature(ExportState state, object geometry, int code, bool opposed)
        {
            SketchBuilder sketch;
            JArr profiles = ModelBuilder.Profiles(OnceRegions(state, geometry, code, opposed, out sketch));
            state.Timeline.Add(new JObj().Add("profiles", profiles));
            return profiles;
        }

        private static JObj OnceRefused(ExportState state, object geometry, int code, bool opposed)
        {
            SourceValues values = new SourceValues();
            values.Read("profiles", delegate {
                return state.SourceProfiles(delegate(out SketchBuilder read) {
                    return OnceRegions(state, geometry, code, opposed, out read);
                });
            });
            return values.Build();
        }

        private static string OnceSplines(ExportState state) { return W(((JObj)state.Timeline[0]).Get("splines")); }

        private const string OnceAlong = "[{\"loops\":[{\"outer\":true,\"curves\":[\"s1\",\"l1\"]}]}]";
        private const string OnceAgainst = "[{\"loops\":[{\"outer\":true,\"curves\":[\"s1\",\"l1\"],\"reversed\":[\"s1\"]}]}]";

        private static void SplineOnceTests()
        {
            const string natural = "[{\"points\":[[0,0],[10,20],[30,0]],\"degree\":2,\"knots\":[0,0,0,1,1,1],\"id\":\"s1\"}]";
            const string turned = "[{\"points\":[[30,0],[10,20],[0,0]],\"degree\":2,\"knots\":[0,0,0,1,1,1],\"id\":\"s1\"}]";

            // Against the sketch, along it, and against it again. The code before this test looked for the curve by the
            // points of its record, which the first feature had turned. It gave:
            //   after 2 features, "splines": s1 [[30,0],[10,20],[0,0]] and a second copy s2 [[0,0],[10,20],[30,0]];
            //   the second profile: "curves":["s2","l1"];
            //   after 3 features: s2 turned to [[30,0],[10,20],[0,0]] too, under the second feature, which ran along
            //   [[0,0],[10,20],[30,0]]; the third profile: "curves":["s2","l1"]. No profile said which way it runs.
            ExportState state = new ExportState();
            object spline = new SplineGeometry();
            JArr first = OnceFeature(state, spline, 5256, true);
            Check(OnceSplines(state) == turned && W(first) == OnceAlong, "one reversed use is written as before: " + W(state.Timeline));
            JArr second = OnceFeature(state, spline, 5256, false);
            Check(OnceSplines(state) == turned, "a second use the other way adds no copy: " + OnceSplines(state));
            Check(W(second) == OnceAgainst, "the second use states its direction: " + W(second));
            JArr third = OnceFeature(state, spline, 5256, true);
            Check(OnceSplines(state) == turned && W(first) == OnceAlong && W(second) == OnceAgainst && W(third) == OnceAlong,
                "a third use turns nothing: " + W(state.Timeline));

            object[] geometries = { new SplineGeometry(), new EllipseGeometry(), new FullEllipseGeometry(), new RationalSplineGeometry() };
            int[] codes = { 5256, 5255, 5254, 5256 };
            for (int i = 0; i < geometries.Length; i++)
            {
                object geometry = geometries[i];
                int code = codes[i];
                foreach (bool one in new[] { false, true }) foreach (bool two in new[] { false, true })
                {
                    string what = geometry.GetType().Name + " read " + (one ? "against" : "along") + " then " + (two ? "against" : "along");
                    // One record, turned as a single reversed use turns it.
                    ExportState alone = new ExportState();
                    OnceFeature(alone, geometry, code, one || two);
                    state = new ExportState();
                    JArr a = OnceFeature(state, geometry, code, one), b = OnceFeature(state, geometry, code, two);
                    Check(W(state.Timeline[0]) == W(alone.Timeline[0]), what + ": one record of the curve");
                    Check(W(a) == (!one && two ? OnceAgainst : OnceAlong), what + ": first profile " + W(a));
                    Check(W(b) == (one && !two ? OnceAgainst : OnceAlong), what + ": second profile " + W(b));

                    // First by a refused feature, whose sketch is in the export already.
                    state = new ExportState();
                    SketchBuilder sketch;
                    OnceRegions(state, geometry, code, false, out sketch);
                    string before = W(state.Timeline);
                    JObj refused = OnceRefused(state, geometry, code, one);
                    Check(W(state.Timeline) == before && state.Context.NextId() == "t2", what + ": the refused feature changes no sketch");
                    Check(one ? !refused.Has("profiles") : W(refused.Get("profiles")) == OnceAlong, what + ": refused values " + W(refused));
                    alone = new ExportState();
                    OnceFeature(alone, geometry, code, two);
                    b = OnceFeature(state, geometry, code, two);
                    Check(W(state.Timeline) == W(alone.Timeline) && W(b) == OnceAlong,
                        what + ": the export is the same without the refused feature");
                    // The refused profile still says which way it runs after the later feature turned the record.
                    if (!one) Check(W(refused.Get("profiles")) == (two ? OnceAgainst : OnceAlong), what + ": refused profile afterward " + W(refused));

                    // Last by a refused feature: it reads what a feature used the same way, and changes nothing.
                    before = W(state.Timeline);
                    refused = OnceRefused(state, geometry, code, two);
                    Check(W(state.Timeline) == before && W(refused.Get("profiles")) == OnceAlong, what + ": refused feature last " + W(refused));
                }
            }
            state = new ExportState();
            OnceFeature(state, spline, 5256, false);
            Check(OnceSplines(state) == natural, "a use along the sketch leaves its curve");

            // A trimmed piece is a curve of its own. The old code added it again on every read after a reversed one.
            state = new ExportState();
            SketchBuilder pieces;
            OnceRegions(state, spline, 5256, false, out pieces);
            foreach (bool opposed in new[] { true, true, false }) OnceFeature(state, new TrimmedSplineGeometry(), 5256, opposed);
            Check(pieces.EntityCount == 3, "a trimmed piece is added once: " + OnceSplines(state));
            Check(W(state.Timeline[3]) == "{\"profiles\":[{\"loops\":[{\"outer\":true,\"curves\":[\"s2\",\"l1\"],\"reversed\":[\"s2\"]}]}]}",
                "a trimmed piece states its direction: " + W(state.Timeline[3]));

            // A circular arc always runs counter-clockwise in its record and is found from either end, so no profile turns it.
            SketchBuilder arc = new SketchBuilder("t1", "Arc", false);
            string id = arc.AddArc(0, 0, 1, 0, -1, 0, 1, Math.PI, false);
            string record = W(arc.Build());
            foreach (bool opposed in new[] { false, true, false })
            {
                Loop loop = new Loop(true);
                loop.Curves.Add(arc.Find(opposed ? SketchBuilder.ArcKey(0, 0, 1, -1, 0, 1, 0) : SketchBuilder.ArcKey(0, 0, 1, 1, 0, -1, 0)));
                Region region = new Region { SourceRegionCount = 1 };
                region.Loops.Add(loop);
                Check(id == "a1" && W(ModelBuilder.Profiles(new[] { region })) == "[{\"loops\":[{\"outer\":true,\"curves\":[\"a1\"]}]}]",
                    "an arc profile names the one arc");
                Check(W(arc.Build()) == record && arc.EntityCount == 1, "an arc is written once");
            }

            // An emboss states it beside the parameters, which go to SolidCraft as they are.
            state = new ExportState();
            SketchBuilder embossed;
            List<Region> embossRegions = new List<Region>(OnceRegions(state, spline, 5256, false, out embossed));
            Region plain = new Region();
            plain.Loops.Add(new Loop(true));
            embossRegions.Add(plain);
            JObj emboss = new JObj().Add("kind", "emboss");
            LoftWallCompatibility.EmbossReversed(emboss, embossRegions);
            Check(!emboss.Has("reversed"), "an emboss along its curves states nothing");
            OnceFeature(state, spline, 5256, true);
            Check(W(emboss) == "{\"kind\":\"emboss\",\"reversed\":[[\"s1\"],[]]}", "an emboss states a turned curve: " + W(emboss));
        }

        private static void CutReadAsideTests()
        {
            // The earlier feature that used the sketch (none, or with the spline one way), the cut's own use of it,
            // and whether the export's sketch can stand for what the cut reads.
            string[][] cases = {
                new[] { "", "natural", "right" }, new[] { "", "reversed", "unread" }, new[] { "", "trimmed", "unread" },
                new[] { "natural", "natural", "right" }, new[] { "reversed", "reversed", "right" },
                new[] { "reversed", "natural", "unread" }, new[] { "natural", "trimmed", "unread" } };
            foreach (string[] test in cases)
            {
                string earlier = test[0], shape = test[1], what = "cut with a " + shape + " spline after '" + earlier + "'";
                ExportState state = new ExportState();
                SketchBuilder sketch;
                if (earlier == "") StateSketch(state, "Sketch1"); // as profile_sketch does
                else StateProfile(state, earlier, out sketch);
                string before = W(state.Timeline);
                SourceValues values = new SourceValues();
                values.Read("profiles", delegate {
                    return state.SourceProfiles(delegate(out SketchBuilder read) { return StateProfile(state, shape, out read); });
                });
                JObj cut = values.Build();
                Check(W(state.Timeline) == before, what + " leaves the exported sketch and its ids alone");
                Check(state.Context.NextId() == "t2", what + " takes no id");
                if (test[2] == "right")
                    Check(W(cut.Get("profiles")) == "[{\"loops\":[{\"outer\":true,\"curves\":[\"s1\",\"l1\"]}]}]"
                        && UnreadOf(cut) == "", what + " names the exported curves: " + W(cut));
                else
                    Check(!cut.Has("profiles") && UnreadOf(cut).StartsWith("profiles: Sketch1 reads differently"),
                        what + " is unread: " + W(cut));
            }

            ExportState empty = new ExportState();
            Check(Refusal(delegate {
                empty.SourceProfiles(delegate(out SketchBuilder read) { return StateProfile(empty, "natural", out read); });
            }).Contains("Sketch1 isn't in the export") && empty.Timeline.Count == 0 && empty.Context.NextId() == "t1",
                "a sketch that isn't exported isn't added");
        }

        public sealed class StatePath : LoftFake
        {
            public string Sketch;
            public bool Unreadable;
        }

        // As the add-in reads a path: the sketch first, then its curve.
        private static SketchBuilder ReadStatePath(ExportState state, object path, IList<string> curves)
        {
            StatePath source = (StatePath)path;
            SketchBuilder sketch = StateSketch(state, source.Sketch);
            if (source.Unreadable)
            {
                state.PartialSketches.Add(sketch.Name);
                throw new InvalidOperationException(source.Sketch + " has a curve that can't be read");
            }
            curves.Add("l1");
            return sketch;
        }

        private static JObj RefusedStateLoft(ExportState state, LoftFakeFeature feature, out string exported)
        {
            SketchBuilder sketch;
            LoftSourceValues.ExportSketches(feature,
                delegate(object section) { StateProfile(state, "natural", out sketch); },
                delegate(object rail) { ReadStatePath(state, rail, new List<string>()); });
            exported = W(state.Timeline);
            LoftSourceHost host = LoftHost();
            host.Profile = delegate(object section) {
                return state.SourceSection(delegate(out SketchBuilder read) { return StateProfile(state, "natural", out read); });
            };
            host.Path = delegate(object path) {
                return state.SourcePath(delegate(IList<string> curves) { return ReadStatePath(state, path, curves); });
            };
            return LoftSourceValues.Read(feature, host);
        }

        private static void LoftReadAsideTests()
        {
            LoftFake.Fail = null;
            // A center line: earlier versions never read it, so its sketch isn't added.
            LoftFakeDefinition definition = new LoftFakeDefinition { Kind = "kLoftWithCenterline",
                SectionList = new LoftFakeList(LoftProfile(), LoftProfile()),
                CenterPath = new StatePath { Type = "kPathObject", Sketch = "Center" } };
            LoftFakeFeature feature = new LoftFakeFeature { Loft = definition };
            ExportState state = new ExportState();
            string exported;
            JObj values = RefusedStateLoft(state, feature, out exported);
            Check(W(state.Timeline) == exported && state.Timeline.Count == 1 && state.Context.NextId() == "t2",
                "a refused loft's center line adds no sketch and takes no id");
            Check(!values.Has("centerline") && LoftUnread(values).Contains("centerline: Center isn't in the export"),
                "the center line is unread: " + LoftUnread(values));
            Check(W(values.Get("sections")) == "[{\"sketch\":\"t1\"},{\"sketch\":\"t1\"}]", "sections refer to the exported sketch: " + W(values));

            // An earlier feature exported the center line's sketch, so the value can refer to it.
            state = new ExportState();
            StateSketch(state, "Center");
            values = RefusedStateLoft(state, feature, out exported);
            Check(W(state.Timeline) == exported && LoftUnread(values) == ""
                && W(values.Get("centerline")) == "{\"sketch\":\"t1\",\"profiles\":[{\"curves\":[\"l1\"]}]}",
                "an exported center line sketch is referred to: " + W(values));

            // A rail with a curve that can't be read, beside a readable one.
            definition = new LoftFakeDefinition { Kind = "kLoftWithRails",
                SectionList = new LoftFakeList(LoftProfile(), LoftProfile()),
                RailList = new LoftFakeList(new LoftFakeRail { Curve = new StatePath { Type = "kPathObject", Sketch = "Rail" } },
                    new LoftFakeRail { Curve = new StatePath { Type = "kPathObject", Sketch = "Bad", Unreadable = true } }) };
            feature = new LoftFakeFeature { Loft = definition };
            state = new ExportState();
            // The add-in's reader leaves a sketch like this out of the timeline, unless it is read for part of it.
            LoftSourceValues.ExportSketches(feature, delegate(object section) { }, delegate(object rail) {
                if (!((StatePath)rail).Unreadable) ReadStatePath(state, rail, new List<string>());
            });
            exported = W(state.Timeline);
            LoftSourceHost host = LoftHost();
            host.Profile = delegate(object section) { return new JObj(); };
            host.Path = delegate(object path) {
                return state.SourcePath(delegate(IList<string> curves) { return ReadStatePath(state, path, curves); });
            };
            values = LoftSourceValues.Read(feature, host);
            Check(W(state.Timeline) == exported && state.Timeline.Count == 1 && state.PartialSketches.Count == 0
                && state.Context.NextId() == "t2", "an unreadable rail adds neither a whole nor a partial sketch");
            Check(W(values.Get("rails")) == "[{\"sketch\":\"t1\",\"profiles\":[{\"curves\":[\"l1\"]}]},{}]"
                && LoftUnread(values) == "rails[1]: Bad has a curve that can't be read", "the unreadable rail is named: " + W(values));

            // A map point's curve in a sketch that isn't exported.
            Check(Refusal(delegate {
                state.SourceCurve(delegate { return StateSketch(state, "Map"); }, delegate(SketchBuilder sketch) { return "l1"; });
            }).Contains("Map isn't in the export") && state.Timeline.Count == 1, "a map curve adds no sketch");

            // An exported loft whose profile turned the spline: the same read aside refers to it.
            state = new ExportState();
            SketchBuilder turned;
            StateProfile(state, "reversed", out turned);
            exported = W(state.Timeline);
            JObj section2 = state.SourceSection(delegate(out SketchBuilder read) { return StateProfile(state, "reversed", out read); });
            Check((string)section2.Get("sketch") == "t1" && W(state.Timeline) == exported, "a turned spline stays as exported");

            // One list that fails doesn't keep the other's sketches from the export.
            int sections = 0, rails = 0;
            LoftFake.Fail = "Sections";
            LoftSourceValues.ExportSketches(feature, delegate(object o) { sections++; }, delegate(object o) { rails++; });
            LoftFake.Fail = null;
            Check(sections == 0 && rails == 2, "the rails are read without the sections");
            LoftSourceValues.ExportSketches(feature, delegate(object o) { sections++; throw new InvalidOperationException("no"); },
                delegate(object o) { rails++; });
            Check(sections == 2 && rails == 4, "a failing entry doesn't stop the others");
        }

        private static void SharedKindTests()
        {
            foreach (string kind in new[] { "ThreadFeature", "FaceDraftFeature", "RibFeature", "EmbossFeature", "MoveFaceFeature", "DeleteFaceFeature", "ReplaceFaceFeature" })
            {
                int reads = 0;
                string reason = ModelBuilder.FeatureReadRefusal(kind, delegate(string path) {
                    reads++; throw new InvalidOperationException("unavailable"); });
                Check(reads >= 5 && reason.Contains(kind) && reason.Contains("unavailable"), kind + " independently audits missing inputs");
            }
            foreach (string kind in new[] { "MoveFaceFeature", "DeleteFaceFeature", "ReplaceFaceFeature", "FaceDraftFeature" })
            {
                var fields = new List<string>();
                string reason = ModelBuilder.FeatureReadRefusal(kind, delegate(string path) {
                    fields.Add(path);
                    return null;
                });
                Check(reason.Contains(kind) && reason.Contains("=null"), kind + " null properties refuse explicitly");
                Check(fields.Contains("Faces") || fields.Contains("Definition.Faces"), kind + " audits input face selection");
                string readable = ModelBuilder.FeatureReadRefusal(kind, delegate(string path) { return new object(); });
                Check(readable.Contains("no verified exact mapping") && readable.Contains("=read"),
                    kind + " readable properties alone cannot authorize approximate geometry");
            }
            string combined = W(SolidFeatureCompatibility.Combine("c", "Combine", false,
                "base", new[] { "tool" }, "cut", true));
            Check(combined.Contains("\"kind\":\"combine\"") && combined.Contains("\"keep_tools\":true"), "shared combine serialization");
            foreach (string op in new[] { "join", "cut", "intersect" })
                Check(W(SolidFeatureCompatibility.Combine("c", "C", true, "a", new[] { "b" }, op, false)).Contains(op), "combine " + op);
            try { SolidFeatureCompatibility.Combine("c", "C", false, "a", new[] { "a" }, "join", false); Check(false, "self combine refused"); }
            catch (InvalidOperationException) { Check(true, "self combine refused"); }
            try { SolidFeatureCompatibility.RequiredInput(new object(), "Modeled"); Check(false, "missing modeled flag refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Modeled"), "missing flag named"); }
        }

        public sealed class CoilDefinitionInputs
        {
            public double Pitch { get { return 0.5; } }
            public double Revolutions { get { return 4; } }
        }
        public sealed class Coil2016
        {
            public int ExtentType { get { return 20744; } }
            public bool FlatStartType { get { return false; } }
        }
        public sealed class CoilAlternate { public bool FlatStart { get { return true; } } }
        public sealed class CoilTaper { public double Taper { get { return 0.125; } } }
        public sealed class CoilOldTaper { public double TaperAngle { get { return 0; } } }
        public sealed class CompatibilityDefinition
        {
            public object Definition { get; set; }
        }
        public sealed class SplitAlternate
        {
            public object SplitToolEntity { get { return "plane"; } }
            public object InputBody { get { return "solid"; } }
            public bool IsSplitBody { get { return false; } }
        }
        public sealed class SplitMode { public object SplitType { get; set; } }
        private static void SplitNameTests()
        {
            object feature = new CompatibilityDefinition { Definition = new SplitAlternate() };
            Check((string)SplitCompatibility.Tool(feature) == "plane", "split definition tool alias");
            Check((string)SplitCompatibility.Body(feature) == "solid", "split definition input alias");
            Check(!SplitCompatibility.IsBodySplit(feature), "split false is preserved");
            Check(SplitCompatibility.IsBodySplit(new SplitMode { SplitType = "kSplitBodyType" }), "split symbolic mode");
            foreach (object mode in new object[] { 1, "kTrimSolidType" })
            {
                try { SplitCompatibility.IsBodySplit(new SplitMode { SplitType = mode }); Check(false, "unknown/trim split refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("no verified exact mapping"), "split mode refusal named"); }
            }
            try { SplitCompatibility.Tool(new object()); Check(false, "split missing tool refused"); }
            catch (InvalidOperationException ex)
            {
                foreach (string path in new[] { "SplitTool", "Definition.SplitTool", "SplitToolEntity",
                    "Definition.SplitToolEntity", "SplittingTool", "Definition.SplittingTool" })
                    Check(ex.Message.Contains(path), "split attempted name " + path);
            }
        }
        private static void CoilNativeTests()
        {
            var definition = new CompatibilityDefinition { Definition = new CoilDefinitionInputs() };
            Near((double)CoilCompatibility.Dimension(definition, "Pitch"), 0.5, "definition coil pitch");
            Near((double)CoilCompatibility.Dimension(definition, "Revolutions"), 4, "definition coil turns");
            Check(Refusal(delegate { CoilCompatibility.CheckOptions(0, true, false); }).Contains("FlatStartType"), "start transition named");
            Check(Refusal(delegate { CoilCompatibility.CheckOptions(0, false, true); }).Contains("FlatEndType"), "end transition named");
            CoilCompatibility.CheckOptions(0, false, false);
            Check((double)CoilCompatibility.Taper(new CoilTaper()) == 0.125, "coil Taper parameter spelling");
            Check((double)CoilCompatibility.Taper(new CompatibilityDefinition { Definition = new CoilOldTaper() }) == 0,
                "coil definition TaperAngle fallback");
            try { CoilCompatibility.Taper(new object()); Check(false, "coil missing taper refused"); }
            catch (InvalidOperationException ex)
            {
                foreach (string path in new[] { "Taper", "Definition.Taper", "TaperAngle", "Definition.TaperAngle",
                    "Extent.Taper", "Definition.Extent.Taper", "Extent.TaperAngle", "Definition.Extent.TaperAngle" })
                    Check(ex.Message.Contains(path), "coil taper attempted name " + path);
            }
            Check((int)CoilCompatibility.Read(new Coil2016(), "ExtentType") == 20744, "coil feature-level 2016 input");
            Check((bool)CoilCompatibility.Read(new CoilAlternate(), "FlatStartType", "FlatStart"), "coil end fallback");
            try { CoilCompatibility.Read(new object(), "FlatStartType", "FlatStart"); Check(false, "coil missing end refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Definition.FlatStartType") && ex.Message.Contains("Definition.FlatStart"), "coil all attempted names retained"); }
            foreach (int mode in new[] { 20744, 20745, 20746 })
            {
                double[] d = CoilCompatibility.Dimensions(mode, delegate(string key) {
                    if (key == "Pitch") return 0.7;
                    if (key == "Height") return 2.45;
                    return 3.5;
                });
                Near(d[0], 0.7, "coil derived pitch " + mode);
                Near(d[1], 3.5, "coil derived turns " + mode);
            }
            foreach (int mode in new[] { 20747, -1 })
            {
                try { CoilCompatibility.Dimensions(mode, delegate(string key) { return 1; }); Check(false, "spiral refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("ExtentType"), "unknown coil mode named"); }
            }
            string model = W(CoilCompatibility.Native("c", "Coil", false, 1.5, 0.2,
                new[] { 1.0, 2.0, 3.0 }, 0.7, 3.5, true, true, 0, false, false, "new"));
            Check(model.Contains("\"kind\":\"coil_native\"") && model.Contains("\"diameter\":30") &&
                model.Contains("\"section_size\":4") && model.Contains("\"pitch\":7"), "coil native dimensions convert to mm");
            Check(model.Contains("\"base\":[10,20,30]") && model.Contains("\"clockwise\":true") && model.Contains("\"reversed\":true"), "coil native frame and flags");
            // Axis roots may slide along the line; phase lives in the profile,
            // including negative radial offsets and tilted section planes.
            double[] tilted = CoilCompatibility.Frame(new[] { 1.0, 2.0, 3.0 },
                new[] { 0.0, 3.0, 4.0 }, new[] { -1.0, 5.0, 7.0 });
            Near(tilted[0], 1, "coil tilted base x");
            Near(tilted[1], 5, "coil tilted base y");
            Near(tilted[2], 7, "coil tilted base z");
            Near(tilted[4], 0.6, "coil normalized y");
            Near(tilted[5], 0.8, "coil normalized z");
            Near(tilted[6], 2, "coil negative radial radius");
            double[] shifted = CoilCompatibility.Frame(new[] { 1.0, 8.0, 11.0 },
                new[] { 0.0, 6.0, 8.0 }, new[] { -1.0, 5.0, 7.0 });
            for (int i = 0; i < 7; i++) Near(shifted[i], tilted[i], "coil axis root invariance");
            double[] negative = CoilCompatibility.Frame(new double[3], new[] { 0.0, 0.0, -1.0 },
                new[] { 0.0, -2.0, 3.0 });
            Near(negative[2], 3, "coil negative axis base");
            Near(negative[5], -1, "coil negative axis direction");
            Near(negative[6], 2, "coil arbitrary phase radius");
            // P23a/X10a: R=10 mm, pitch 5 mm, 4 turns, section radius 1 mm.
            Near(Math.PI * 1 * 2 * Math.PI * 10 * 4, 789.5683520871486, "coil axial-section volume is the source 789.57");
            Check(CoilCompatibility.SectionVolumeRatio(1.0, 0.5) > 1.003, "coil normal-section volume is longer by 0.32 percent");
            string volumeRefusal = Refusal(delegate { CoilCompatibility.CheckSectionVolume(1.0, 0.5); });
            Check(volumeRefusal != null && volumeRefusal.Contains("CoilSectionVolume") && volumeRefusal.Contains("0.3"),
                "P23a coil refused by name with the volume gap");
            Check(Refusal(delegate { CoilCompatibility.CheckSectionVolume(1.0, 0.0); }) == null, "zero pitch has no gap");
            Check(Refusal(delegate { CoilCompatibility.CheckSectionVolume(1.0, Double.NaN); }) != null, "non-finite pitch refused");
            string placed = W(CoilCompatibility.Placed(CoilCompatibility.Native("c", "Coil", false,
                tilted[6], 0.2, new[] { tilted[0], tilted[1], tilted[2] },
                0.7, 3.5, true, true, 0, false, false, "cut"), tilted, "Section"));
            Check(placed.Contains("\"origin\":[10,50,70]") && placed.Contains("\"dir\":[0,0.6,0.8]") &&
                placed.Contains("\"sketch\":\"Section\"") && placed.Contains("\"operation\":\"cut\""), "coil placed profile and operation");
            foreach (double[] invalidAxis in new[] { new double[3], new[] { double.NaN, 0.0, 1.0 }, new[] { 0.0, double.PositiveInfinity, 1.0 } })
            {
                try { CoilCompatibility.Frame(new double[3], invalidAxis, new[] { 2.0, 0.0, 0.0 }); Check(false, "unreadable coil axis refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("AxisEntity"), "coil axis refusal named"); }
            }
            foreach (double taper in new[] { 0.1, double.NaN, double.PositiveInfinity })
            {
                try { CoilCompatibility.Native("c", "Coil", false, 1.5, 0.2, new double[3], 1, 2, false, false, taper, false, false, "new"); Check(false, "taper refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("TaperAngle"), "taper named"); }
            }
            for (int end = 0; end < 2; end++)
            {
                try { CoilCompatibility.Native("c", "Coil", false, 1.5, 0.2, new double[3], 1, 2, false, false, 0, end == 0, end == 1, "new"); Check(false, "flat end refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("FlatStartType/FlatEndType"), "flat end named"); }
            }
            foreach (double invalid in new[] { 0.0, -1.0, double.NaN, double.PositiveInfinity })
            {
                try { CoilCompatibility.Dimensions(20744, delegate(string key) { return invalid; }); Check(false, "invalid coil dimensions refused"); }
                catch (InvalidOperationException) { Check(true, "invalid coil dimensions refused"); }
            }
        }

        public sealed class FilletList
        {
            private readonly object[] values;
            public FilletList(params object[] items) { values = items; }
            public int Count { get { return values.Length; } }
            public object this[int i] { get { return values[i - 1]; } }
        }
        public sealed class VariableInput
        {
            public FilletList IntermediatePoints { get; set; }
            public string RadiusLaw { get; set; }
            public double StartRadius { get; set; }
            public double EndRadius { get; set; }
            public double[] StartPoint { get; set; }
        }
        public sealed class SetbackInput
        {
            public FilletList Distances { get; set; }
            public double[] Point { get; set; }
        }
        private static void FilletVariantTests()
        {
            var edges = new List<double[]> { new[] { 2.0, 0, 1 } };
            var v = new VariableInput { IntermediatePoints = new FilletList(), RadiusLaw = "Linear",
                StartRadius = 0.1, EndRadius = 0.2, StartPoint = new[] { 0.0, 0, 1 } };
            Func<object, double[]> point = delegate(object x) { return (double[])x; };
            string json = W(FilletCompatibility.Variable("v", "Variable", false, v, edges, point));
            Check(json.Contains("\"radius2_mm\":2") && json.Contains("\"start\":[0,0,10]") &&
                json.Contains("\"fillet_type\":\"variable\""), "variable endpoints and orientation convert cm to mm");
            v.RadiusLaw = "Spline";
            try { FilletCompatibility.Variable("v", "V", false, v, edges, point); Check(false, "spline refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Spline"), "law refusal named"); }
            v.RadiusLaw = "Linear"; v.IntermediatePoints = new FilletList(0.5);
            try { FilletCompatibility.Variable("v", "V", false, v, edges, point); Check(false, "stations refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("stations"), "stations refusal named"); }
            v.IntermediatePoints = new FilletList(); v.EndRadius = Double.NaN;
            try { FilletCompatibility.Variable("v", "V", false, v, edges, point); Check(false, "invalid endpoint refused"); }
            catch (InvalidOperationException) { Check(true, "invalid endpoint refused"); }
            string typed = W(FilletCompatibility.VariableEnds("v", "Typed", false, 0, 0.1, 0.2, new[] { 0.0, 0, 1 }, edges));
            Check(typed.Contains("\"radius2_mm\":2") && typed.Contains("\"fillet_type\":\"variable\""), "typed variable fillet reads end radii");
            try { FilletCompatibility.VariableEnds("v", "T", false, 2, 0.1, 0.2, new[] { 0.0, 0, 1 }, edges); Check(false, "typed stations refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("2 intermediate"), "typed station count named"); }
            try { FilletCompatibility.Read(new object(), "First", "Second", "Third"); Check(false, "missing properties refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("First") && ex.Message.Contains("Second") && ex.Message.Contains("Third"), "all attempted names reported"); }
            var empty = new FilletList();
            Check(FilletCompatibility.Count(empty) == 0, "empty edge metadata collection reads exactly");
            var indexed = new FilletCompatibility.IndexedInputs(new FilletList(0.1, 0.2), 2, "MissingItem", "Item");
            Near(FilletCompatibility.Length(FilletCompatibility.Item(indexed, 2)), 0.2, "indexed fallback preserves one-based ordering");
            var entry = new SetbackInput { Point = new[] { 0.0, 0, 1 }, Distances = new FilletList(0.2, 0.2, 0.2) };
            var sets = new[] { new KeyValuePair<double, List<double[]>>(0.1, edges) };
            json = W(FilletCompatibility.Setbacks(ModelBuilder.Fillet("s", "S", false, sets), new FilletList(entry), point));
            Check(json.Contains("\"vertex\":[0,0,10]") && json.Contains("\"distance\":2"), "uniform setback converts cm to mm");
            entry.Distances = new FilletList(0.2, 0.3);
            try { FilletCompatibility.Setbacks(ModelBuilder.Fillet("s", "S", false, sets), new FilletList(entry), point); Check(false, "unequal setbacks refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("unequal"), "unequal setback refusal named"); }
        }

        private static void WorkGeometryTests()
        {
            foreach (string construction in new[] { "offset", "angle", "three points", "tangent", "midplane" })
            {
                double a = Math.PI / 3;
                double[] o = { 2, -3, 4 }, x = { 1, 0, 0 }, y = { 0, Math.Cos(a), Math.Sin(a) };
                WorkGeometryCompatibility.Frame(o, x, y);
                string plane = W(ModelBuilder.Plane(o, x, y));
                Check(plane.Contains("20") && plane.Contains("-30") && !plane.Contains("standard"), construction + " absolute rotated frame");
            }
            int attempts = 0;
            string value = WorkGeometryCompatibility.Resolve<string>("Axis A", alias => {
                attempts++; return alias == "Line" ? null : "resolved";
            }, v => { }, "Line", "Geometry");
            Check(value == "resolved" && attempts == 2, "null evaluated geometry tries fallback");
            try
            {
                WorkGeometryCompatibility.Resolve<string>("Plane Tilt", alias => { throw new Exception("unavailable"); },
                    v => { }, "Plane", "Geometry");
                Check(false, "unresolved plane must refuse");
            }
            catch (InvalidOperationException ex)
            {
                Check(ex.Message.Contains("Plane Tilt") && ex.Message.Contains("Plane:") && ex.Message.Contains("Geometry:"), "named exhaustive refusal");
            }
            foreach (double[] bad in new[] { new[] { 0.0, 0, 0 }, new[] { Double.NaN, 0, 1 }, new[] { 0.0, Double.PositiveInfinity, 1 } })
            {
                try { WorkGeometryCompatibility.Vector(bad, true); Check(false, "invalid direction refused"); }
                catch (InvalidOperationException) { Check(true, "invalid direction refused"); }
            }
            try { WorkGeometryCompatibility.Frame(new double[3], new[] { 1.0, 0, 0 }, new[] { 1.0, 0, 0 }); Check(false, "degenerate frame"); }
            catch (InvalidOperationException) { Check(true, "degenerate frame refused"); }
        }

        private static ConstraintEntity CE(string kind, string occ, double[] p, double[] d)
        {
            return new ConstraintEntity { Kind = kind, Occurrence = occ, Point = p, Dir = d, Description = kind };
        }

        private static ConstraintRecord CR(string name, string type, ConstraintEntity a, ConstraintEntity b)
        {
            return new ConstraintRecord { Name = name, Type = type, A = a, B = b };
        }

        private static void ConstraintMapperTests()
        {
            double[] o = { 0, 0, 0 }, z = { 0, 0, 1 }, x = { 1, 0, 0 };
            // Mate plane/plane -> planar, as-built.
            var joints = new JArr(); var refusals = new List<string>();
            ConstraintMapper.Map(new[] { CR("M1", "Mate", CE("plane", "A:1", o, z), CE("plane", "B:1", new double[] { 0, 0, 5 }, z)) }, joints, refusals);
            string j = W(joints);
            Check(refusals.Count == 0 && j.Contains("\"type\":\"planar\"") && j.Contains("\"as_built\":true") && j.Contains("\"occurrence\":\"B:1\""), "mate planes: " + j + string.Join(";", refusals.ToArray()));
            // Flush with tilted plane refused by name.
            joints = new JArr(); refusals = new List<string>();
            ConstraintMapper.Map(new[] { CR("F1", "Flush", CE("plane", "A:1", o, z), CE("plane", "B:1", o, x)) }, joints, refusals);
            Check(joints.Count == 0 && refusals.Count == 1 && refusals[0].StartsWith("F1:"), "non-parallel flush refused by name");
            // Insert coaxial -> revolute; offset axes refused.
            joints = new JArr(); refusals = new List<string>();
            ConstraintMapper.Map(new[] { CR("I1", "Insert", CE("axis", "A:1", o, z), CE("axis", "B:1", new double[] { 0, 0, 9 }, z)) }, joints, refusals);
            Check(W(joints).Contains("\"type\":\"revolute\""), "insert -> revolute: " + W(joints));
            joints = new JArr(); refusals = new List<string>();
            ConstraintMapper.Map(new[] { CR("I2", "Insert", CE("axis", "A:1", o, z), CE("axis", "B:1", new double[] { 1, 0, 0 }, z)) }, joints, refusals);
            Check(joints.Count == 0 && refusals[0].StartsWith("I2:"), "non-coaxial insert refused");
            // Mate axes -> cylindrical; mate points -> ball.
            joints = new JArr(); refusals = new List<string>();
            ConstraintMapper.Map(new[] { CR("C1", "Mate", CE("axis", "A:1", o, z), CE("axis", "B:1", o, new double[] { 0, 0, -1 })),
                                         CR("P1", "Mate", CE("point", "A:1", o, null), CE("point", "C:1", o, null)) }, joints, refusals);
            j = W(joints);
            Check(j.Contains("\"type\":\"cylindrical\"") && j.Contains("\"type\":\"ball\""), "axes and points: " + j);
            // Cylinder + perpendicular plane mate on the same pair -> revolute.
            joints = new JArr(); refusals = new List<string>();
            ConstraintMapper.Map(new[] { CR("C2", "Mate", CE("axis", "A:1", o, z), CE("axis", "B:1", o, z)),
                                         CR("M2", "Mate", CE("plane", "A:1", o, z), CE("plane", "B:1", o, z)) }, joints, refusals);
            Check(joints.Count == 1 && W(joints).Contains("\"type\":\"revolute\""), "cylinder + plane -> revolute: " + W(joints));
            // Two plane mates on one pair do not combine: refused naming both.
            joints = new JArr(); refusals = new List<string>();
            ConstraintMapper.Map(new[] { CR("M3", "Mate", CE("plane", "A:1", o, z), CE("plane", "B:1", o, z)),
                                         CR("M4", "Mate", CE("plane", "A:1", o, x), CE("plane", "B:1", o, x)) }, joints, refusals);
            Check(joints.Count == 0 && refusals.Count == 1 && refusals[0].Contains("M3") && refusals[0].Contains("M4"), "uncombinable pair refused naming both");
            // Angle, Tangent, others refused by name even with unread operands.
            joints = new JArr(); refusals = new List<string>();
            ConstraintMapper.Map(new[] { CR("An", "Angle", null, null), CR("Tg", "Tangent", null, null), CR("Tr", "Transitional", null, null),
                                         CR("Ng", "Mate", CE("plane", null, o, z), CE("plane", "B:1", o, z)) }, joints, refusals);
            Check(joints.Count == 0 && refusals.Count == 4 && refusals[0].StartsWith("An:") && refusals[1].StartsWith("Tg:") && refusals[0].Contains("suppress") && refusals[1].Contains("suppress")
                && refusals[2].Contains("Transitional") && refusals[3].Contains("top-level"), "unsupported refused by name: " + string.Join("|", refusals.ToArray()));
            // Readable operands must not turn unsupported relations into rigid joints.
            foreach (string relation in new[] { "Angle", "Tangent" })
            {
                joints = new JArr(); refusals = new List<string>();
                ConstraintMapper.Map(new[] { CR("Relation", relation,
                    CE("plane", "A:1", o, z), CE("plane", "B:1", o, x)) }, joints, refusals);
                Check(joints.Count == 0 && refusals.Count == 1 && refusals[0].StartsWith("Relation:"),
                    relation + " with readable operands stays a named refusal");
                if (relation == "Tangent")
                    Check(refusals[0].Contains("surface contact") && refusals[0].Contains("inside/outside")
                        && refusals[0].Contains("no tangent joint relation"), "tangent refusal identifies missing contact semantics");
                if (relation == "Angle")
                    Check(refusals[0].Contains("reference vector") && refusals[0].Contains("directed/undirected"),
                        "angle refusal identifies missing orientation semantics");
            }
            // Two rigid levels: rotate about Z, then about Y, with translations in mm.
            double[] outer = { 0,-1,0,100, 1,0,0,20, 0,0,1,30 };
            double[] inner = { 0,0,1,10, 0,1,0,5, -1,0,0,2 };
            double[] world = AssemblyPlacement.Compose(outer, inner);
            var a = CE("plane", "block", new double[] { 1,2,3 }, z);
            var b = CE("plane", "block2", new double[] { 1,2,3 }, z);
            AssemblyPlacement.ConstraintWorld(a, world, "outer/inner");
            AssemblyPlacement.ConstraintWorld(b, world, "outer/inner");
            Near(a.Point[0], 93, "nested mate world X");
            Near(a.Point[1], 33, "nested mate world Y");
            Near(a.Point[2], 31, "nested mate world Z");
            Near(a.Dir[0], 0, "nested normal X");
            Near(a.Dir[1], 1, "nested normal Y without translation");
            Near(a.Dir[2], 0, "nested normal Z");
            joints = new JArr(); refusals.Clear();
            ConstraintMapper.Map(new[] { CR("outer/inner/Mate:1", "Mate", a, b) }, joints, refusals);
            Check(joints.Count == 1 && refusals.Count == 0, "nested rigid mate maps");
            Check(a.Occurrence == "outer/inner/block", "nested mate occurrence path");

            foreach (string solution in new[] { "kDirectedSolution", "kUndirectedSolution", "kReferenceVectorSolution", "future-solution", null, "" })
            {
                foreach (bool readable in new[] { false, true })
                {
                    var angle = CR("SyntheticAngle", "Angle", readable ? CE("plane", "A:1", o, z) : null,
                        readable ? CE("plane", "B:1", o, x) : null);
                    angle.AngleSolutionType = solution;
                    joints = new JArr(); refusals = new List<string>();
                    ConstraintMapper.Map(new[] { angle }, joints, refusals);
                    Check(joints.Count == 0 && refusals.Count == 1 && refusals[0].StartsWith("SyntheticAngle:")
                        && refusals[0].Contains(String.IsNullOrEmpty(solution) ? "unreadable SolutionType" : solution),
                        "angle refusal retains solution type without requiring operands");
                }
            }
            // The frame is orthonormal.
            double[] px = ConstraintMapper.Perpendicular(ConstraintMapper.Unit(new double[] { 1, 2, 3 }));
            Near(px[0] * 1 + px[1] * 2 + px[2] * 3, 0, "perpendicular frame x");
        }

        private static void SurfaceThickenTests()
        {
            JArr sources = new JArr(new JObj().Add("body", "Body1").Add("point", new JArr(20.0, 15.0, 10.0)));
            foreach (int direction in new[] { 20993, 20994, 20995 })
            {
                JObj result = SurfaceCompatibility.Thicken("t3", "Thicken1", false, 2, direction, 20485, false, false, sources);
                Check(Object.Equals(result.Get("kind"), "thicken"), "surface thicken shared kind");
                Check(Object.Equals(result.Get("symmetric"), direction == 20995), "surface symmetric flag");
                Check(Object.Equals(result.Get("thickness_mm"), direction == 20994 ? -2.0 : 2.0), "surface signed thickness");
                Check(W(result).Contains("t3_thicken_surface"), "surface copy identity");
            }
            foreach (double distance in new[] { 0.0, -1.0, Double.NaN, Double.PositiveInfinity })
                Check(Refusal(delegate { SurfaceCompatibility.Thicken("t", "T", false, distance, 20993, 20485, false, false, sources); }) != null, "invalid surface distance refused");
            Check(Refusal(delegate { SurfaceCompatibility.Thicken("t", "T", false, 2, 20993, 20485, true, false, sources); }) != null, "surface chain refused");
            Check(Refusal(delegate { SurfaceCompatibility.Thicken("t", "T", false, 2, 20993, 20485, false, true, sources); }) != null, "surface blending refused");
            Check(Refusal(delegate { SurfaceCompatibility.Thicken("t", "T", false, 2, 20993, 20485, false, false, new JArr(sources[0], sources[0])); }) != null, "multiple surface faces refused");
            Check(Refusal(delegate { SurfaceCompatibility.Thicken("t", "T", false, 2, 0, 20485, false, false, sources); }) != null, "unknown surface direction refused");
            Check(Refusal(delegate { SurfaceCompatibility.Thicken("t", "T", false, 2, 20993, 20484, false, false, sources); }) != null, "offset surface output refused");
            foreach (string type in new[] { "BoundaryPatchFeature", "StitchFeature", "SculptFeature", "TrimSurfaceFeature", "ExtendSurfaceFeature" })
                Check(SurfaceCompatibility.Refusal(type).Contains(type), "surface refusal names feature");
        }

        private static void SurfaceOffsetTests()
        {
            FaceRecord top = Flat(new[] { 2.0, 1.5, 1 }, new[] { 0.0, 0, 1 }), up = Flat(new[] { 2.0, 1.5, 1.5 }, new[] { 0.0, 0, -1 });
            JObj offset = SurfaceCompatibility.Offset("t3", "Offset1", false, 0.5, 20993, false, false, top, up);
            Check(W(offset) == "{\"id\":\"t3\",\"name\":\"Offset1\",\"kind\":\"surface_offset\",\"suppressed\":false,\"body\":\"Solid1\",\"faces\":[[20,15,10]],\"distance_mm\":5}", "offset surface: " + W(offset));
            FaceRecord down = Flat(new[] { 2.0, 1.5, 0.5 }, new[] { 0.0, 0, 1 });
            Near((double)SurfaceCompatibility.Offset("t3", "O", false, 0.5, 20993, false, false, top, down).Get("distance_mm"), -5, "the finished surface decides the side");
            Near((double)SurfaceCompatibility.Offset("t3", "O", false, 0.5, 20994, false, false, Round(new[] { 0.0, 0, 0 }, new[] { 0.0, 0, 1 }, 1), null).Get("distance_mm"), -5, "a round face goes by Direction");
            Check(Refusal(delegate { SurfaceCompatibility.Offset("t", "O", false, 0.4, 20993, false, false, top, up); }).Contains("moved by Distance"), "offset that doesn't show refused");
            Check(Refusal(delegate { SurfaceCompatibility.Offset("t", "O", false, 0.5, 20993, false, false, top, null); }).Contains("moved by Distance"), "unread finished surface refused");
            Check(Refusal(delegate { SurfaceCompatibility.Offset("t", "O", false, 0.5, 20995, false, false, top, up); }).Contains("both sides"), "offset to both sides refused");
            Check(Refusal(delegate { SurfaceCompatibility.Offset("t", "O", false, 0.5, 20993, true, false, top, up); }).Contains("AutomaticFaceChain"), "offset of a chain refused");
            JObj thick = SurfaceCompatibility.ThickenBody("t4", "Thicken1", false, "Srf1", 2, 2, 3, 20995, "new", true, false);
            Check(W(thick) == "{\"id\":\"t4\",\"name\":\"Thicken1\",\"kind\":\"thicken\",\"suppressed\":false,\"surface_bodies\":[\"Srf1\"],\"thickness_mm\":3,\"symmetric\":true,\"operation\":\"new\"}", "surface body thickened: " + W(thick));
            Check(Refusal(delegate { SurfaceCompatibility.ThickenBody("t", "T", false, "Srf1", 1, 2, 3, 20995, "new", false, false); }).Contains("1 of the 2 faces"), "part of a surface refused");
            Check(Refusal(delegate { SurfaceCompatibility.ThickenBody("t", "T", false, "Srf1", 2, 2, 3, 20993, "new", false, false); }).Contains("one side"), "one-sided surface thicken refused");
        }

        // Models a 2016 collection with a broken/empty enumerator but valid Item.
        private sealed class FoldBends : System.Collections.IEnumerable
        {
            public bool RolledBack;
            public bool ThrowItem;
            public object[] Values = new object[] { new object(), new object() };
            public int Count { get { return RolledBack ? 0 : Values.Length; } }
            public object Item(int index)
            {
                if (ThrowItem) throw new InvalidOperationException("COM Item failed");
                return Values[index - 1];
            }
            public System.Collections.IEnumerator GetEnumerator()
            { return new object[0].GetEnumerator(); }
        }

        // A bend about the X axis through (0, 1, 2) cm: inner radius 0.1, outer 0.3, 4 cm long.
        // Flat, it lies in the plane z = 2 with its bend lines at y = 1 and y = 1.5.
        private sealed class FakeBend
        {
            public string Name;
            public double Degrees = 90, Shift;
            public bool Flat, Dead, NoBack, NoFrontEdges, CutSlot, Kinked;

            private static double[] On(double x, double radius, double angle)
            { return new[] { x, 1 + radius * Math.Cos(angle), 2 + radius * Math.Sin(angle) }; }

            private static FoldBendEdge Line(double[] a, double[] b, double[] normal)
            { return new FoldBendEdge { Start = a, End = b, NeighborNormal = normal }; }

            private FoldBendFace Face(double radius, bool noEdges)
            {
                double end = Degrees * Math.PI / 180;
                return new FoldBendFace
                {
                    Surface = delegate {
                        if (Flat) return new FoldBendSurface { Flat = true, Direction = new[] { 0.0, 0.0, 1.0 } };
                        return new FoldBendSurface { Point = new[] { 7.0, 1.0, 2.0 }, Direction = new[] { 1.0, 0.0, 0.0 }, Radius = radius };
                    },
                    PointOnFace = delegate { return On(Shift + 1, radius, end * 0.4); },
                    StraightEdges = delegate {
                        if (noEdges) throw new InvalidOperationException("Edges failed");
                        List<FoldBendEdge> edges = new List<FoldBendEdge>();
                        double[] up = new[] { 0.0, 0.0, 1.0 };
                        if (Flat)
                        {
                            edges.Add(Line(new[] { Shift, 1.0, 2.0 }, new[] { Shift + 4, 1.0, 2.0 }, up));
                            edges.Add(Line(new[] { Shift, 1.5, 2.0 }, new[] { Shift + 4, 1.5, 2.0 }, up));
                            edges.Add(Line(new[] { Shift, 1.0, 2.0 }, new[] { Shift, 1.5, 2.0 }, new[] { 1.0, 0.0, 0.0 }));
                            return edges;
                        }
                        edges.Add(Line(On(Shift, radius, 0), On(Shift + 4, radius, 0), new[] { 0.0, 1.0, 0.0 }));
                        double[] far = new[] { 0.0, Math.Cos(end), Math.Sin(end) };
                        edges.Add(Line(On(Shift, radius, end), On(Shift + 4, radius, end), Kinked ? new[] { 1.0, 0.0, 0.0 } : far));
                        edges.Add(Line(On(Shift, radius, end), On(Shift + 4, radius, end), null)); // goes on curved
                        // The wall of a slot cut in the bend runs along the axis too, but square to the sheet.
                        double half = end / 2;
                        if (CutSlot) edges.Add(Line(On(Shift + 1, radius, half), On(Shift + 2, radius, half),
                            new[] { 0.0, -Math.Sin(half), Math.Cos(half) }));
                        return edges;
                    }
                };
            }

            public FoldBendSource Source()
            {
                if (Dead) throw new InvalidOperationException("the bend is gone");
                return new FoldBendSource
                {
                    Flat = delegate { return Flat; },
                    Front = delegate { return new[] { Face(0.3, NoFrontEdges) }; },
                    Back = delegate {
                        if (NoBack) throw new InvalidOperationException("BackFaces failed");
                        return new[] { Face(0.1, false) };
                    }
                };
            }
        }

        private static object FakeName(FakeBend bend)
        {
            if (bend.Dead) throw new InvalidOperationException("the bend is gone");
            return bend.Name;
        }

        private static List<FoldBendReading> SeeFakes(string state, params FakeBend[] bends)
        {
            return FoldBendValues.See<FakeBend>(state, delegate { return bends.Length; }, delegate(int i) { return bends[i - 1]; },
                FakeName, delegate(FakeBend b) { return b.Source(); }, null);
        }

        // What the add-in builds for a refused unfold or refold, with stand-ins for Inventor's bends.
        private static JObj FoldSource(FakeBend[] finished, IList<FoldBendReading> seen, Func<object> stationary)
        {
            return ModelBuilder.SheetSourceValues(true, delegate(string field) {
                if (field == "stationary_face") return stationary();
                return FoldBendValues.Values(delegate { return finished.Length; }, delegate(int i) { return FakeName(finished[i - 1]); },
                    delegate(int i) { return finished[i - 1].Source(); }, seen);
            });
        }

        private static JObj BendOf(JObj source, int index) { return (JObj)((JArr)source.Get("bends"))[index]; }
        private static string Unread(JObj values) { return W(values.Get("unread")); }

        private static void FoldBendTests()
        {
            Func<object> face = delegate { return Units.Point3Mm(1, 2, 3); };

            // All bends: a later refusal still lists each one, in Inventor's order.
            FakeBend first = new FakeBend { Name = "B1" }, second = new FakeBend { Name = "B2", Degrees = 60, Shift = 10 };
            JObj all = FoldSource(new[] { second, first }, SeeFakes(FoldBendReading.BeforeFeature, second, first), face);
            Check(((JArr)all.Get("bends")).Count == 2 && Unread(all) == "[]", "all bends are listed");
            Check((string)BendOf(all, 0).Get("name") == "B2" && (string)BendOf(all, 1).Get("name") == "B1", "Inventor's bend order stays");
            Check(W(all.Get("stationary_face")) == "[10,20,30]", "stationary face in millimeters");
            JObj bend = BendOf(all, 1);
            Check(W(bend) == "{\"replayable\":false,\"name\":\"B1\",\"positions_from\":\"before_feature\",\"flat\":false,"
                + "\"axis\":{\"point\":[70,10,20],\"direction\":[1,0,0]},"
                + "\"front_edges\":[{\"start\":[0,13,20],\"end\":[40,13,20]},{\"start\":[0,10,23],\"end\":[40,10,23]}],"
                + "\"back_edges\":[{\"start\":[0,11,20],\"end\":[40,11,20]},{\"start\":[0,10,21],\"end\":[40,10,21]}],"
                + "\"angle_deg\":90,\"inner_radius_mm\":1,\"unread\":[]}", "a folded bend keeps its geometry: " + W(bend));
            Near((double)BendOf(all, 0).Get("angle_deg"), 60, "second bend angle");
            foreach (double degrees in new[] { 5.0, 135.0, 180.0, 270.0 })
                Near((double)BendOf(FoldSource(new[] { new FakeBend { Name = "B", Degrees = degrees } }, null, face), 0).Get("angle_deg"),
                    degrees, "bend angle " + degrees);

            // Selected bends: only those, and an unfold whose list a later refold emptied.
            JObj picked = FoldSource(new FakeBend[0], SeeFakes(FoldBendReading.BeforeFeature, second), face);
            Check(((JArr)picked.Get("bends")).Count == 1 && (string)BendOf(picked, 0).Get("name") == "B2"
                && Unread(BendOf(picked, 0)) == "[]", "a consumed selection is kept from before the feature");
            Check(W(FoldSource(new FakeBend[0], null, face).Get("bends")) == "[]", "an empty list isn't filled with every bend");

            // The selection itself couldn't be read: the readable bends still come from the finished part.
            FakeBend dead = new FakeBend { Name = "B3", Dead = true };
            JObj broken = FoldSource(new[] { first, dead, second }, null, face);
            Check(((JArr)broken.Get("bends")).Count == 3 && Unread(broken) == "[]", "an unreadable bend keeps its place");
            JObj lost = BendOf(broken, 1);
            foreach (string key in new[] { "name", "flat", "axis", "front_edges", "back_edges", "angle_deg", "inner_radius_mm" })
                Check(!lost.Has(key) && Unread(lost).Contains("\"" + key + ": the bend is gone\""), "unread bend names " + key);
            foreach (int i in new[] { 0, 2 })
                Check(Unread(BendOf(broken, i)) == "[]" && (string)BendOf(broken, i).Get("positions_from") == "finished_part", "other bends survive");

            // No stationary face.
            JObj faceless = FoldSource(new[] { first }, null, delegate { return EdgeCompatibility.Property(null, "PointOnFace"); });
            Check(!faceless.Has("stationary_face") && Unread(faceless).Contains("stationary_face: cannot read PointOnFace from a null object")
                && Unread(BendOf(faceless, 0)) == "[]", "no stationary face keeps the bends");

            // A refold keeps its names and face. Its bends are flat before it, and fold in the finished part.
            JObj refold = FoldSource(new[] { first }, SeeFakes(FoldBendReading.BeforeFeature, new FakeBend { Name = "other", Flat = true }), face);
            JObj flat = BendOf(refold, 0);
            Check((string)flat.Get("name") == "B1" && W(refold.Get("stationary_face")) == "[10,20,30]", "refold name and face stay");
            Check((bool)flat.Get("flat") && !flat.Has("axis") && Unread(flat) == "[\"axis: the bend is flat here\"]", "a flat bend has no axis");
            Check(W(flat.Get("front_edges")) == "[{\"start\":[0,10,20],\"end\":[40,10,20]},{\"start\":[0,15,20],\"end\":[40,15,20]}]",
                "flat bend lines without the bend's ends: " + W(flat.Get("front_edges")));
            Near((double)flat.Get("angle_deg"), 90, "a flat bend's angle comes from the finished part");
            Near((double)flat.Get("inner_radius_mm"), 1, "a flat bend's radius comes from the finished part");
            JObj stillFlat = BendOf(FoldSource(new[] { new FakeBend { Name = "B1", Flat = true } }, null, face), 0);
            Check(!stillFlat.Has("angle_deg") && !stillFlat.Has("inner_radius_mm"), "flat everywhere: no angle or radius is made up");

            // Each value on its own.
            JObj oneSide = BendOf(FoldSource(new[] { new FakeBend { Name = "B", NoBack = true } }, null, face), 0);
            Check(oneSide.Has("axis") && oneSide.Has("angle_deg") && oneSide.Has("front_edges")
                && Unread(oneSide) == "[\"back_edges: BackFaces failed\",\"inner_radius_mm: BackFaces failed\"]",
                "one readable side gives no inner radius: " + Unread(oneSide));
            JObj noEdges = BendOf(FoldSource(new[] { new FakeBend { Name = "B", NoFrontEdges = true } }, null, face), 0);
            Check(Unread(noEdges) == "[\"front_edges: Edges failed\"]" && noEdges.Has("angle_deg"), "the back side gives the angle");
            JObj slot = BendOf(FoldSource(new[] { new FakeBend { Name = "B", CutSlot = true } }, null, face), 0);
            Near((double)slot.Get("angle_deg"), 90, "a slot's wall is no bend line");
            Check(((JArr)slot.Get("front_edges")).Count == 2, "a slot's wall isn't listed");
            JObj kinked = BendOf(FoldSource(new[] { new FakeBend { Name = "B", Kinked = true } }, null, face), 0);
            Check(!kinked.Has("angle_deg") && Unread(kinked).Contains("angle_deg: front faces: a bend face has 1 bend lines, not two")
                || Unread(kinked).Contains("angle_deg: a bend face has 1 bend lines, not two"), "one bend line gives no angle: " + Unread(kinked));

            // Which bend is read before an unfold.
            bool byPosition;
            Check(FoldBendValues.BendBefore<FakeBend>(second, 1, new[] { first, second }, out byPosition) == second && !byPosition, "the selected bend itself");
            Check(FoldBendValues.BendBefore<FakeBend>(dead, 2, new[] { first, second }, out byPosition) == second && byPosition, "the bend at its place");
            Check(FoldBendValues.BendBefore<FakeBend>(dead, 3, new[] { first, second }, out byPosition) == dead && !byPosition, "no such place");
            List<FoldBendReading> placed = FoldBendValues.See<FakeBend>(FoldBendReading.BeforeFeature, delegate { return 1; },
                delegate(int i) { return first; }, FakeName, delegate(FakeBend b) { return b.Source(); }, delegate(int i) { return true; });
            Check((bool)BendOf(FoldSource(new[] { first }, placed, face), 0).Get("matched_by_position"), "a match by position is stated");
            Check(FoldBendValues.See<FakeBend>("x", delegate { throw new InvalidOperationException("no count"); }, null, null, null, null) == null,
                "uncountable bends are not seen");

            // The refusal is recorded before history is restored, and only when history had moved.
            foreach (bool consumed in new[] { true, false })
            {
                bool rolled = false; string seenWhile = "";
                string why = Refusal(delegate {
                    SheetFoldCompatibility.ReadUnfold<object>(delegate { return consumed && !rolled ? 0 : 1; },
                        delegate(int i) { throw new InvalidOperationException("COM Item failed"); },
                        delegate { return new object[0]; }, true, delegate { rolled = true; }, delegate { rolled = false; },
                        delegate { seenWhile += rolled ? "rolled" : "restored"; });
                });
                Check(why == "UnfoldFeature Bends selection not supported yet: COM Item failed", "selection refusal text stays: " + why);
                Check(seenWhile == (consumed ? "rolled" : "") && !rolled, "refused bends are seen while history is moved: " + seenWhile);
            }
        }

        // What the add-in builds for a refused sheet-metal cut, with stand-ins for Inventor's sketch and profile.
        private static JObj CutSource(Func<IList<Region>> profile, Func<double[]> planeNormal)
        {
            return ModelBuilder.SheetSourceValues(false, delegate(string field) {
                if (field == "profiles") return ModelBuilder.Profiles(profile());
                if (field == "normal_flipped") return Geo.NormalFlipped(planeNormal(), Geo.Cross(new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 }));
                if (field == "distance_mm") return 12.0;
                if (field == "across_bends") return true;
                if (field == "direction") return "kNegativeExtentDirection";
                return field == "profile_sketch" ? "t1" : "synthetic";
            });
        }

        // A sketch rectangle in centimeters: its region, with the ids of the lines around it.
        private static Region SketchRectangle(SketchBuilder sketch, IDictionary<string, double[]> lines, double x1, double y1, double x2, double y2)
        {
            Loop loop = new Loop(true);
            foreach (double[] e in new[] { new[] { x1, y1, x2, y1 }, new[] { x2, y1, x2, y2 }, new[] { x2, y2, x1, y2 }, new[] { x1, y2, x1, y1 } })
            {
                string id = sketch.AddLine(e[0], e[1], e[2], e[3], false);
                lines.Add(id, e);
                loop.Curves.Add(id);
            }
            Region region = new Region();
            region.Loops.Add(loop);
            return region;
        }

        private static IDictionary<string, double[]> LinesOf(Region region, IDictionary<string, double[]> lines)
        {
            Dictionary<string, double[]> boundary = new Dictionary<string, double[]>();
            foreach (string id in region.Loops[0].Curves) boundary.Add(id, lines[id]);
            return boundary;
        }

        private static void CutSourceTests()
        {
            Func<double[]> up = delegate { return new double[] { 0, 0, 1 }; }, down = delegate { return new double[] { 0, 0, -1 }; };

            // Two separate regions in one sketch; the cut uses the second.
            SketchBuilder sketch = new SketchBuilder("t1", "Sketch1", false);
            Dictionary<string, double[]> lines = new Dictionary<string, double[]>();
            SketchRectangle(sketch, lines, 0, 0, 2, 1);
            Region second = SketchRectangle(sketch, lines, 5, 0, 7, 1);
            IList<Region> chosen = ModelBuilder.SelectLineRegions(new[] { second }, new List<double[]>(lines.Values), LinesOf(second, lines), false);
            JObj cut = CutSource(delegate { return chosen; }, up);
            Check(W(cut.Get("profiles")) == "[{\"loops\":[{\"outer\":true,\"curves\":[\"l5\",\"l6\",\"l7\",\"l8\"]}]}]",
                "only the cut region is named: " + W(cut.Get("profiles")));
            Check(Unread(cut) == "[]" && !(bool)cut.Get("replayable"), "a complete cut still can't replay");

            // One rectangle split by a line; the cut uses its upper half, so the region is given by a point inside it.
            sketch = new SketchBuilder("t1", "Sketch1", false);
            lines = new Dictionary<string, double[]>();
            SketchRectangle(sketch, lines, 0, 0, 4, 2);
            Region upper = SketchRectangle(sketch, lines, 0, 2, 4, 4);
            IList<Region> half = ModelBuilder.SelectLineRegions(new[] { upper }, new List<double[]>(lines.Values), LinesOf(upper, lines), true);
            JObj split = CutSource(delegate { return half; }, up);
            Check(W(split.Get("profiles")) == "[{\"point\":[20,30]}]", "a point in the upper half only: " + W(split.Get("profiles")));

            // The same form as an extrusion of the same regions.
            foreach (IList<Region> regions in new[] { chosen, half })
            {
                IList<Region> same = regions;
                JObj extrude = ModelBuilder.Extrude("t2", "Extrusion1", false, "t1", same, "cut", ModelBuilder.DistanceExtent(1, "positive"), 0);
                Check(W(CutSource(delegate { return same; }, up).Get("profiles")) == W(extrude.Get("profiles")), "a cut's regions read like an extrusion's");
            }

            // The raw direction stays beside the sign of the sketch.
            JObj flipped = CutSource(delegate { return chosen; }, down);
            Check(!(bool)cut.Get("normal_flipped") && (bool)flipped.Get("normal_flipped"), "flipped and unflipped sketches");
            Check((string)cut.Get("direction") == "kNegativeExtentDirection" && (string)flipped.Get("direction") == "kNegativeExtentDirection",
                "the raw direction name isn't corrected");

            // Each on its own.
            JObj noProfile = CutSource(delegate { throw new InvalidOperationException("open profile path"); }, down);
            Check(!noProfile.Has("profiles") && Unread(noProfile) == "[\"profiles: open profile path\"]", "an unreadable profile says why");
            foreach (string key in new[] { "profile_sketch_name", "profile_sketch", "extent_kind", "distance_mm", "direction", "normal_flipped", "across_bends" })
                Check(W(noProfile.Get(key)) == W(flipped.Get(key)), "an unreadable profile keeps " + key);
            JObj noNormal = CutSource(delegate { return chosen; }, delegate { throw new InvalidOperationException("no plane"); });
            Check(!noNormal.Has("normal_flipped") && Unread(noNormal) == "[\"normal_flipped: no plane\"]"
                && W(noNormal.Get("profiles")) == W(cut.Get("profiles")), "an unreadable normal isn't false, and keeps the regions");
        }

        // Stands in for a face on an existing sheet: a missing key throws, as an unreadable member does.
        private static JObj JoinedFace(IDictionary<string, object> inventor)
        {
            return ModelBuilder.JoinedFaceSourceValues(delegate(string field) {
                object value;
                if (!inventor.TryGetValue(field, out value)) throw new InvalidOperationException("cannot read " + field);
                Func<object> member = value as Func<object>;
                return member == null ? value : member();
            });
        }

        private static Dictionary<string, object> FlatTab()
        {
            return new Dictionary<string, object> {
                { "operation", "kJoinOperation" },
                { "profiles", new JArr(new JObj().Add("loops", new JArr())) }, { "sketch", "t5_sketch1" },
                { "sketch_record", new JObj().Add("id", "t5_sketch1") },
                { "thickness_mm", 2.0 }, { "flip", false }, { "bend", null } };
        }

        private static Dictionary<string, object> BentFace()
        {
            Dictionary<string, object> face = FlatTab();
            face["bend"] = new object();
            face["bend.feature"] = "Bend1";
            face["bend.radius_mm"] = 3.0;
            face["bend.k_factor"] = ModelBuilder.LinearKFactor("kLinearUnfoldMethod", delegate { return "0.44"; });
            face["bend.relief_shape"] = "kRoundBendReliefShape";
            face["bend.relief_width_mm"] = 1.5;
            face["bend.relief_depth_mm"] = 2.5;
            return face;
        }

        private static string UnreadOf(JObj values)
        {
            return String.Join("|", ((JArr)values.Get("unread")).ConvertAll(delegate(object line) { return (string)line; }).ToArray());
        }

        private static void JoinedFaceTests()
        {
            // An unchanged first face: it keeps no source values, whether it replays or is refused.
            Check(ModelBuilder.KeepsJoinedFaceValues("FaceFeature", true), "a face on an existing sheet keeps source values");
            Check(!ModelBuilder.KeepsJoinedFaceValues("FaceFeature", false), "a first face keeps none");
            Check(!ModelBuilder.KeepsJoinedFaceValues("CutFeature", true), "other features aren't joined faces");
            Check(new ExportContext().NextId() == "t1", "timeline ids are unchanged");
            Check(new ExportContext("t5_sketch").NextId() == "t5_sketch1", "a sketch read aside has an id of its own");

            // A flat tab.
            JObj flat = JoinedFace(FlatTab());
            Check(!(bool)flat.Get("replayable"), "a joined face stays refused");
            Check((string)flat.Get("sketch") == "t5_sketch1" && (double)flat.Get("thickness_mm") == 2
                && !(bool)flat.Get("flip") && ((JArr)flat.Get("profiles")).Count == 1, "flat tab values");
            Check(((JObj)flat.Get("sketch_record")).Get("id").Equals(flat.Get("sketch")), "the sketch id names the record beside it");
            Check(!flat.Has("bend") && UnreadOf(flat) == "", "a flat tab has no bend, and nothing is unread");
            Dictionary<string, object> shared = FlatTab();
            shared["sketch"] = "t1"; shared["sketch_record"] = null;
            JObj reused = JoinedFace(shared);
            Check((string)reused.Get("sketch") == "t1" && !reused.Has("sketch_record") && UnreadOf(reused) == "",
                "a sketch already in the timeline is not written twice");
            Dictionary<string, object> unknownBend = FlatTab();
            unknownBend.Remove("bend");
            Check(UnreadOf(JoinedFace(unknownBend)) == "bend: cannot read bend", "an unreadable bend is not a flat tab");

            // A bent face.
            JObj complete = JoinedFace(BentFace());
            JObj bend = (JObj)complete.Get("bend");
            const string edge = "edge: Inventor gives BendDefinition.Edges here only after this face;"
                + " the end of part isn't moved to look at the sheet before it";
            Check(UnreadOf(complete) == "" && UnreadOf(bend) == edge && !bend.Has("edge"),
                "a bent face is complete but for the edge, which is never read");
            Check((string)bend.Get("feature") == "Bend1" && (double)bend.Get("radius_mm") == 3
                && (double)bend.Get("k_factor") == 0.44, "bend name, radius, and K-factor");
            Check((string)bend.Get("relief_shape") == "kRoundBendReliefShape" && (double)bend.Get("relief_width_mm") == 1.5
                && (double)bend.Get("relief_depth_mm") == 2.5 && !bend.Has("from_active_style"), "the bend's own relief");

            // Every value fails on its own.
            foreach (string failed in new[] { "operation", "profiles", "sketch", "sketch_record", "thickness_mm", "flip" })
            {
                Dictionary<string, object> face = BentFace();
                face.Remove(failed);
                JObj partial = JoinedFace(face);
                Check(!partial.Has(failed) && UnreadOf(partial) == failed + ": cannot read " + failed, "only " + failed + " is lost");
                Check(partial.Items.Count == complete.Items.Count - 1, "the other face values survive " + failed);
            }
            foreach (string failed in new[] { "feature", "radius_mm", "k_factor", "relief_shape", "relief_width_mm", "relief_depth_mm" })
            {
                Dictionary<string, object> face = BentFace();
                face.Remove("bend." + failed);
                JObj partial = JoinedFace(face), partialBend = (JObj)partial.Get("bend");
                string lost = failed + ": cannot read bend." + failed;
                Check(!partialBend.Has(failed) && UnreadOf(partialBend)
                    == (failed.StartsWith("relief") ? edge + "|" + lost : lost + "|" + edge),
                    "only the bend's " + failed + " is lost");
                Check(partialBend.Items.Count == bend.Items.Count - 1 && partial.Items.Count == complete.Items.Count,
                    "the other values survive the bend's " + failed);
            }

            // An unfold rule that isn't linear.
            bool readK = false;
            Check(Refusal(delegate { ModelBuilder.LinearKFactor("kBendTableUnfoldMethod", delegate { readK = true; return 0.44; }); })
                .Contains("not linear: kBendTableUnfoldMethod") && !readK, "a bend table has no K-factor");
            Check(Refusal(delegate { ModelBuilder.LinearKFactor("kLinearUnfoldMethod", delegate { return 44; }); })
                .Contains("not between 0 and 1"), "an impossible K-factor is not recorded");

            Dictionary<string, object> table = BentFace();
            table["bend.k_factor"] = new Func<object>(delegate {
                return ModelBuilder.LinearKFactor("kBendTableUnfoldMethod", delegate { return 0.44; }); });
            JObj tableBend = (JObj)JoinedFace(table).Get("bend");
            Check(!tableBend.Has("k_factor") && (double)tableBend.Get("radius_mm") == 3
                && UnreadOf(tableBend) == "k_factor: the unfold rule is not linear: kBendTableUnfoldMethod|" + edge,
                "a bend table leaves only the K-factor unread");

            // Relief settings left to the style are named as such.
            Dictionary<string, object> styled = BentFace();
            styled["bend.relief_shape"] = "kDefaultBendReliefShape";
            styled["bend.relief_width_mm"] = "Default";
            styled["style.relief_shape"] = "kStraightBendReliefShape";
            styled["style.relief_width_mm"] = 4.0;
            JObj relief = (JObj)JoinedFace(styled).Get("bend");
            Check((string)relief.Get("relief_shape") == "kStraightBendReliefShape" && (double)relief.Get("relief_width_mm") == 4
                && (double)relief.Get("relief_depth_mm") == 2.5, "style relief fills only the defaults");
            Check(Json.Write(relief.Get("from_active_style"), false) == "[\"relief_shape\",\"relief_width_mm\"]", "values from the style are named");
            styled["style.relief_shape"] = "kDefaultBendReliefShape";
            styled.Remove("style.relief_width_mm");
            relief = (JObj)JoinedFace(styled).Get("bend");
            Check(!relief.Has("relief_shape") && !relief.Has("relief_width_mm") && !relief.Has("from_active_style")
                && ((JArr)relief.Get("unread")).Count == 3, "an unresolved default is unread beside the edge");

            SourceValues odd = new SourceValues();
            odd.Read("radius_mm", delegate { return Double.NaN; });
            Check(UnreadOf(odd.Build()).Contains("not a finite number"), "a number that can't be written is unread");

            // A sketch read again stands for the exported one only when both records are the same.
            SketchBuilder first = new SketchBuilder("t1", "Sketch1", false), again = new SketchBuilder("t5_sketch1", "Sketch1", false);
            first.AddLine(0, 0, 1, 0, false);
            again.AddLine(0, 0, 1, 0, false);
            Check(again.SameRecord(first) && first.Id == "t1" && (string)first.Build().Get("id") == "t1", "the same sketch under another id");
            again.AddLine(1, 0, 1, 1, false);
            Check(!again.SameRecord(first), "a different sketch record");
        }

        public static int Main()
        {
            FoldBendTests();
            CutSourceTests();
            JoinedFaceTests();
            object firstBend = new object(), secondBend = new object();
            bool unfolded = false, restored = false, failRead = false, refuseRoll = false;
            Func<List<int>> readUnfold = delegate {
                return SheetFoldCompatibility.ReadUnfold<object>(
                    delegate { return unfolded ? 1 : 0; },
                    delegate(int i) {
                        if (failRead) throw new InvalidOperationException("COM Item failed");
                        return secondBend;
                    }, delegate { return new[] { firstBend, secondBend }; }, true,
                    delegate {
                        unfolded = true;
                        if (refuseRoll) throw new InvalidOperationException("roll refused");
                    }, delegate { unfolded = false; restored = true; });
            };
            List<int> unfoldedIds = readUnfold();
            Check(unfoldedIds.Count == 1 && unfoldedIds[0] == 2,
                "unfold maps indexed selection to existing part bend ids");
            Check(restored && !unfolded, "unfold restores after reading consumed bends");
            restored = false; failRead = true;
            Check(Refusal(delegate { readUnfold(); }).Contains("COM Item failed"),
                "unfold reports indexed read failure");
            Check(restored && !unfolded, "unfold restores when Item throws");
            restored = false; failRead = false; refuseRoll = true;
            Check(Refusal(delegate { readUnfold(); }).Contains("the bend list is empty"),
                "refused unfold roll keeps empty bend diagnostic");
            Check(restored && !unfolded, "unfold restores even after partially refused roll");
            restored = false;
            Check(Refusal(delegate {
                SheetFoldCompatibility.ReadUnfold<object>(delegate { return 0; },
                    delegate(int i) { throw new Exception("must not read Item"); },
                    delegate { return new[] { firstBend }; }, false,
                    delegate { throw new Exception("must not roll"); }, delegate { restored = true; });
            }).Contains("the bend list is empty"), "empty unfold without later refold stays refused");
            Check(!restored, "no history move without a later refold");
            foreach (bool refoldSource in new[] { false, true })
            {
                string[] keys = refoldSource ? new[] { "bends", "stationary_face" }
                    : new[] { "profile_sketch_name", "profile_sketch", "profiles", "extent_kind", "distance_mm", "direction",
                        "normal_flipped", "across_bends" };
                Func<string, object> fake = delegate(string key) {
                    if (key == "bends") { JArr bends = new JArr(); bends.Add(new JObj().Add("name", "bend1")); return bends; }
                    if (key == "stationary_face") return Units.Point3Mm(1, 2, 3);
                    if (key == "distance_mm") return 12.0;
                    if (key == "across_bends" || key == "normal_flipped") return false;
                    if (key == "profiles") return new JArr();
                    return key == "profile_sketch" ? "s1" : "synthetic";
                };
                JObj complete = ModelBuilder.SheetSourceValues(refoldSource, fake);
                foreach (string key in keys) Check(complete.Has(key), "sheet source retains " + key);
                Check(((JArr)complete.Get("unread")).Count == 0, "sheet source complete");
                if (!refoldSource) Check((bool)complete.Get("across_bends") == false, "false is known, not unknown");
                foreach (string failed in keys)
                {
                    JObj partial = ModelBuilder.SheetSourceValues(refoldSource, delegate(string key) {
                        if (key == failed) throw new InvalidOperationException("fake API failure");
                        return fake(key);
                    });
                    Check(!partial.Has(failed), "throwing sheet property absent: " + failed);
                    Check(((JArr)partial.Get("unread")).Count == 1, "one independent sheet failure");
                    foreach (string key in keys)
                        if (key != failed) Check(partial.Has(key), "other sheet reads survive " + failed);
                }
                JObj unavailable = ModelBuilder.SheetSourceValues(refoldSource, delegate(string key) { throw new InvalidOperationException("unavailable"); });
                Check(((JArr)unavailable.Get("unread")).Count == keys.Length, "all throwing sheet reads survive");
                Check(!(bool)unavailable.Get("replayable"), "sheet observations never authorize replay");
            }
            SourceValues observed = new SourceValues();
            observed.Read("height_mm", delegate { return 12.0; });
            observed.Read("angle_deg", delegate { throw new InvalidOperationException("unavailable"); });
            observed.Read("flip", delegate { return false; });
            observed.Read("radius", delegate { return null; });
            JObj observations = observed.Build();
            Check((double)observations.Get("height_mm") == 12.0, "source values keep lengths");
            Check((bool)observations.Get("flip") == false, "source values keep false");
            Check(!observations.Has("angle_deg") && !observations.Has("radius"), "unread values get no defaults");
            Check(((JArr)observations.Get("unread")).Count == 2, "source values name independent failures");
            Check((bool)observations.Get("replayable") == false, "source values cannot replay");
            foreach (bool foldBack in new[] { false, true })
            {
                string operation = foldBack ? "refold" : "unfold";
                FoldBends fake = new FoldBends();
                List<object> snapshot = SheetFoldCompatibility.ReadSelection<object>(
                    delegate { return fake.Count; }, fake.Item, foldBack);
                fake.RolledBack = true;
                Check(snapshot.Count == 2 && Object.ReferenceEquals(snapshot[0], fake.Values[0]),
                    operation + " indexed selection survives rollback and empty enumerator");
                Check(Refusal(delegate { SheetFoldCompatibility.ReadSelection<object>(
                    delegate { return fake.Count; }, fake.Item, foldBack); }).Contains("the bend list is empty"),
                    operation + " empty selection is not assumed to mean all bends");
                fake.RolledBack = false;
                fake.ThrowItem = true;
                Check(Refusal(delegate { SheetFoldCompatibility.ReadSelection<object>(
                    delegate { return fake.Count; }, fake.Item, foldBack); }).Contains("Bends selection"),
                    operation + " unreadable indexed item refused");
                fake.ThrowItem = false;
                fake.Values[1] = fake.Values[0];
                Check(Refusal(delegate { SheetFoldCompatibility.ReadSelection<object>(
                    delegate { return fake.Count; }, fake.Item, foldBack); }).Contains("duplicate"),
                    operation + " duplicate selection refused");
                fake.Values[1] = null;
                Check(Refusal(delegate { SheetFoldCompatibility.ReadSelection<object>(
                    delegate { return fake.Count; }, fake.Item, foldBack); }).Contains("null"),
                    operation + " null selection refused");
                int reads = 0;
                Check(Refusal(delegate { SheetFoldCompatibility.ReadSelection<object>(
                    delegate { return ++reads == 1 ? 1 : 2; },
                    delegate(int i) { return new object(); }, foldBack); }).Contains("changed"),
                    operation + " unstable selection refused");
                SheetFoldCompatibility.RequireAllBends(3, 3, true, foldBack);
                Check(Refusal(delegate { SheetFoldCompatibility.RequireAllBends(3, 2, false, foldBack); }).Contains("sheet." + operation),
                    operation + " partial selection names unavailable command capability");
                Check(Refusal(delegate { SheetFoldCompatibility.RequireAllBends(3, 3, false, foldBack); }).Contains("selected bends"),
                    operation + " equal counts do not prove identical selections");
                Check(Refusal(delegate { SheetFoldCompatibility.RequireAllBends(3, 4, true, foldBack); }).Contains("selected bends"),
                    operation + " extra selected bend refused");
                Check(Refusal(delegate { SheetFoldCompatibility.RequireAllBends(0, 0, true, foldBack); }).Contains("no identifiable bends"),
                    operation + " empty selection refused");
            }
            StyleDefaultTests();
            ExtrudeTaperTests();
            BooleanBodyScopeTests();
            ThreadChamferTests();
            WorkGeometryTests();
            CoilNativeTests();
            SplitNameTests();
            FilletVariantTests();
            SharedKindTests();
            OccurrencePatternTests();
            AssemblyPlacementTests();
            FlexiblePlacementTests();
            ConstraintMapperTests();
            AssemblyJointTests();
            StoredBodyTransferTests();
            StoredShapeTests();
            StoredFallbackTests();
            LumpTests();
            var one = new List<Region> { new Region() };
            var two = new List<Region> { new Region(), new Region() };
            Check(ModelBuilder.CheckedExtrudeOperation("new", one) == "new", "one-region new body");
            Check(ModelBuilder.CheckedExtrudeOperation("join", two) == "join", "multi-region join");
            SolidFeatureTests();
            ShellThickenSplitTests();
            SurfaceThickenTests();
            SurfaceOffsetTests();
            CurvedRegionTests();
            NurbsInteriorTests();
            ConnectivityTests();
            Check(!W(ModelBuilder.Body("Body", 1, 2, null)).Contains("center_of_mass"), "unavailable per-body center omitted");
            EdgeReaderTests();
            CompatibilityTests();
            HoleTests();
            FeatureInputTests();
            ContourFlangeTests();
            MirrorSourceValueTests();
            PatternTests();
            UnitTests();
            JsonTests();
            GeometryTests();
            ExactSketchCurveTests();
            SketchTests();
            FeatureTests();
            PathFeatureTests();
            SweepOptionTests();
            CoilOptionTests();
            RibTests();
            ShellWallTests();
            FaceDraftTests();
            BodyChangeTests();
            FaceEditTests();
            SheetChangeTests();
            ParameterTests();
            DesignFileTests();
            FlangeRefusalTests();
            HemTests();
            HemRefusalTests();
            LoftWallTests();
            LoftSourceTests();
            SplineOnceTests();
            CutReadAsideTests();
            LoftReadAsideTests();
            foreach (string feature in new[] { "MirrorFeature", "LoftFeature", "FromToExtent" })
            {
                int attempts = 0;
                string reason = ModelBuilder.FeatureReadRefusal(feature, delegate(string path) {
                    attempts++;
                    if (attempts == 1) throw new InvalidOperationException("private source");
                    return attempts == 2 ? null : new object();
                });
                Check(attempts == 4, feature + " attempts every source field");
                Check(reason.Contains(feature) && reason.Contains("=unavailable") && reason.Contains("=null")
                    && reason.Contains("=read") && !reason.Contains("private source"), feature + " safe named refusal");
            }
            Check(ModelBuilder.TaperRefusal(-3, "first side").Contains("-3 degrees"), "signed taper retained");
            Check(ModelBuilder.TaperRefusal(double.NaN, "second side").Contains("not finite"), "invalid taper refused");

            foreach (double degrees in new[] { 60.0, 90.0 })
                Check(ModelBuilder.FlangePosition("kBendPositionOutsideBaseFace", degrees * Math.PI / 180) == "inside",
                    "outside base face is SolidCraft inside at " + degrees);
            foreach (string other in new[] { "kBendPositionAdjacentFace", "kBendPositionInsideBendFace", "kBendPositionTangentToSideFace",
                "kBendPositionInnerEdgeOffset", "kBendPositionOuterEdgeOffset", "kBendPositionInsideBaseFace", "unknown" })
            {
                try { ModelBuilder.FlangePosition(other, Math.PI / 2); Check(false, other + " refused"); }
                catch (InvalidOperationException ex)
                {
                    Check(ex.Message.Contains("flange bend position " + other) && ex.Message.Contains("not verified yet")
                        && ex.Message.Contains("not supported yet"), other + " refusal names feature and option");
                }
            }
            try { ModelBuilder.FlangePosition("kBendPositionOutsideBaseFace", 2.0 * Math.PI / 3); Check(false, "120 degree bend position refused"); }
            catch (InvalidOperationException ex)
            {
                Check(ex.Message.Contains("kBendPositionOutsideBaseFace past 90 degrees") && ex.Message.Contains("not verified yet"),
                    "120 degree refusal names position and angle");
            }
            Check(ModelBuilder.FlangeOption("height datum", "kOuterVirtualSharp") == "outer", "outer height datum");
            Check(ModelBuilder.FlangeOption("height datum", "kHeightDatumOuter") == "outer", "2016 outer datum is SolidCraft outer");
            Check(ModelBuilder.FlangeOption("height datum", "kHeightDatumInner") == "inner", "2016 inner datum is SolidCraft inner");
            foreach (string datum in new[] { "kHeightDatumTangent", "kTangent" })
            {
                try { ModelBuilder.FlangeOption("height datum", datum); Check(false, datum + " refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains(datum), datum + " refusal names the value"); }
            }
            ModelBuilder.FlangeRequireDistanceExtent("kFlangeDistanceExtent");
            foreach (string ext in new[] { "kDistanceExtent", "kFlangeLegacyDistanceExtent", "kFlangeToExtent", "kToExtent", "kToNextExtent", "kFromToExtent", "kThroughAllExtent", "kToSurfaceExtent", "kOther" })
            {
                try { ModelBuilder.FlangeRequireDistanceExtent(ext); Check(false, ext + " flange extent refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains(ext), ext + " flange extent refused by name"); }
            }
            Near((double)ModelBuilder.FlangeDimensions(2, Math.PI / 2, 0.1).Get("height"), 20, "flange height mm");
            Near((double)ModelBuilder.FlangeDimensions(2, Math.PI / 2, 0.1).Get("angle"), 90, "flange angle degrees");
            try { ModelBuilder.FlangeOption("bend position", "unknown"); Check(false, "unknown bend position refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("unknown"), "unknown option named"); }
            try { ModelBuilder.FlangeDimensions(double.NaN, 0, -1); Check(false, "invalid flange refused"); }
            catch (InvalidOperationException) { Check(true, "invalid flange refused"); }
            Console.WriteLine(_passed + " passed, " + _failed + " failed");
            return _failed == 0 ? 0 : 1;
        }

        private static void EdgeReaderTests()
        {
            foreach (string feature in new[] { "Chamfer", "Fillet" })
            {
                Check(ModelBuilder.RequiredEdgeValue(feature, "Count", delegate { return 2; }) == 2,
                    feature + " readable value retained");
                try
                {
                    ModelBuilder.RequiredEdgeValue<object>(feature, "Definition", delegate {
                        throw new InvalidOperationException("COM read failed"); });
                    Check(false, "read failure refused");
                }
                catch (InvalidOperationException ex)
                {
                    Check(ex.Message.Contains(feature + "_read: Definition"), "named property refusal");
                    Check(ex.InnerException != null, "read cause retained");
                }
                try
                {
                    ModelBuilder.RequiredEdgeValue<object>(feature, "Edges", delegate { return null; });
                    Check(false, "null refused");
                }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("Edges"), "null property named"); }
            }
            var points = new List<double[]> { new double[] { 1, 2, 3 } };
            string chamfer = W(ModelBuilder.Chamfer("c", "Chamfer1", false, "kEqualDistanceChamfer", 0.2, points));
            Check(chamfer.Contains("\"distance_mm\":2"), "chamfer distance converted to mm");
            Check(chamfer.Contains("[10,20,30]"), "chamfer points converted to mm");
            foreach (double bad in new[] { 0.0, -1.0, double.NaN, double.PositiveInfinity })
            {
                try { ModelBuilder.Chamfer("c", "C", false, "kEqualDistanceChamfer", bad, points); Check(false, "bad distance refused"); }
                catch (InvalidOperationException) { Check(true, "bad distance refused"); }
                try { ModelBuilder.Fillet("f", "F", false, new[] { new KeyValuePair<double, List<double[]>>(bad, points) }); Check(false, "bad radius refused"); }
                catch (InvalidOperationException) { Check(true, "bad radius refused"); }
            }
            Check(!ModelBuilder.ChamferReferenceFlip(1, 0), "top reference is first");
            Check(ModelBuilder.ChamferReferenceFlip(0, 1), "side reference flips first face");
            try { ModelBuilder.ChamferReferenceFlip(0, 0); Check(false, "tie refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("Chamfer_reference_face"), "tie named"); }
            foreach (string kind in new[] { "kTwoDistancesChamfer", "kDistanceAndAngleChamfer" })
            {
                foreach (double bad in new[] { 0.0, -1.0, double.NaN, double.PositiveInfinity })
                {
                    try { ModelBuilder.Chamfer("c", "C", false, kind, 0.1, points, bad, false); Check(false, "bad second size refused"); }
                    catch (InvalidOperationException) { Check(true, "bad second size refused"); }
                }
                try { ModelBuilder.Chamfer("c", "C", false, kind, 0.1, points, 0.2); Check(false, "missing reference refused"); }
                catch (InvalidOperationException) { Check(true, "missing reference refused"); }
            }
            string two = W(ModelBuilder.Chamfer("c", "C", false, "kTwoDistancesChamfer", 0.1, points, 0.2, false));
            Check(two.Contains("\"distance2_mm\":2") && two.Contains("\"reference_flip\":false"), "two distances reference and units");
            string angle = W(ModelBuilder.Chamfer("c", "C", false, "kDistanceAndAngleChamfer", 0.1, points, Math.PI / 6, true));
            Check(angle.Contains("\"angle_deg\":30") && angle.Contains("\"reference_flip\":true"), "angle reference and units");
            try { ModelBuilder.Chamfer("c", "C", false, "kTwoDistancesChamfer", 1, points); Check(false, "unequal chamfer refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("kTwoDistancesChamfer"), "definition named"); }
        }

        private static void HemTests()
        {
            HemCompatibility.RequireSingle(75265);
            Check(HemCompatibility.SinglePlacementVerified, "guarded single placement verified");
            HemCompatibility.RequireVerifiedPlacement("Synthetic single hem");
            foreach (double gapMm in new[] { 1.0, 4.0 })
            foreach (bool flip in new[] { false, true })
            {
                JObj flange = new JObj().Add("position", "inside").Add("height_from", "outer")
                    .Add("flip", false).Add("angle", 90.0).Add("height", 30.0)
                    .Add("edges", new JArr(new JArr(12.0, 0.0, 2.0)));
                JObj row = new JObj().Add("kind", "sheet_flange").Add("suppressed", false).Add("parameters", flange);
                JObj hem = HemCompatibility.Dimensions(1.0, gapMm / 10, 0.2, flip)
                    .Add("edges", new JArr(new JArr(12.0, 0.0, 30.0)));
                Check(Refusal(delegate { HemCompatibility.CorrectUprightFlange(row, hem, 2, true); }).Contains("not supported yet"), "suppressed hem refused");
                Near((double)flange.Get("height"), 30, "refusal leaves flange intact");
                foreach (string option in new[] { "position", "height_from", "angle", "flip" })
                {
                    object original = flange.Get(option);
                    flange.Add(option, "unverified");
                    Check(Refusal(delegate { HemCompatibility.CorrectUprightFlange(row, hem, 2, false); }).Contains("not supported yet"), "hem placement option refused: " + option);
                    Near((double)flange.Get("height"), 30, "option refusal leaves height intact");
                    flange.Add(option, original);
                }
                HemCompatibility.CorrectUprightFlange(row, hem, 2, false);
                Near((double)flange.Get("height"), 30 - 2 - gapMm / 2, "hem envelope inside flange height");
                Near((double)hem.Get("length"), 10, "return leg preserves source material");
                Check((bool)hem.Get("flip") == flip, "fold side retained");
                ((JArr)((JArr)hem.Get("edges"))[0])[0] = 13.0;
                Check(Refusal(delegate { HemCompatibility.CorrectUprightFlange(row, hem, 2, false); }).Contains("attachment"), "mismatched attachment refused");
            }
            Check(Refusal(delegate { HemCompatibility.CorrectUprightFlange(null, new JObj(), 2, false); }).Contains("not supported yet"), "missing flange refused");
            HemCompatibility.RequireFullEdge("kEdgeWidthExtent");
            HemCompatibility.RequireFullEdge("20751");
            // Derivation: Inventor Length 8 mm, gap g, thickness 2 mm -> SolidCraft length 8 - 2 - g/2.
            foreach (double gap in new[] { 0.1, 0.15, 0.0 })
            {
                JObj p = HemCompatibility.Dimensions(0.8, gap, 0.2, false);
                Near((double)p.Get("length"), 8 - 2 - gap * 10 / 2, "hem leg past the outer bend mm");
                Near((double)p.Get("gap"), gap * 10, "hem gap mm, twice inner radius");
                Check(!(bool)p.Get("flip"), "hem negative side");
            }
            JObj flipped = HemCompatibility.Dimensions(1.2, 0.1, 0.2, true);
            Near((double)flipped.Get("length"), 12 - 2 - 0.5, "hem longer leg");
            Check((bool)flipped.Get("flip"), "hem positive side");
            Check(Refusal(delegate { HemCompatibility.Dimensions(0.2, 0.1, 0.2, false); }).Contains("shorter than its bend"), "hem shorter than its bend refused");
            long[] types = { 75268, 75266, 75267 };
            string[] names = { "double", "teardrop", "rolled" };
            for (int i = 0; i < types.Length; i++)
            {
                long type = types[i];
                string reason = Refusal(delegate { HemCompatibility.RequireSingle(type); });
                Check(reason.Contains(names[i]) && reason.Contains("single only"), "hem named type refusal");
            }
            foreach (string width in new[] { "kWidthOffsetWidthExtent", "kOffsetWidthExtent", "kFromToWidthExtent", "kCenteredWidthExtent", "kCutAcrossBendsExtent", "unknown" })
                Check(Refusal(delegate { HemCompatibility.RequireFullEdge(width); }).Contains(width), "hem named width refusal");
            Check(Refusal(delegate { HemCompatibility.Dimensions(0, 0.1, 0.2, false); }) != null, "hem invalid length");
            Check(Refusal(delegate { HemCompatibility.Dimensions(0.8, -0.1, 0.2, false); }) != null, "hem invalid gap");
        }

        public sealed class SyntheticHemFeature { public object Definition { get; set; } }
        public sealed class SyntheticHemDefinition { public object HemType { get; set; } }
        private static void HemRefusalTests()
        {
            foreach (string kind in new[] { "kDoubleHem", "kTeardropHem", "kRolledHem", "kSingleHem", "future-hem", "12345" })
            {
                string reason = HemCompatibility.Refusal("Synthetic hem", new SyntheticHemFeature {
                    Definition = new SyntheticHemDefinition { HemType = kind } });
                Check(reason.Contains("Synthetic hem") && reason.Contains(kind)
                    && reason.Contains("no exact mapping"), "hem refused by feature name and source type");
                string json = W(ModelBuilder.Unsupported("hem1", "Synthetic hem", false, "HemFeature", reason));
                Check(json.Contains(kind) && json.Contains("HemFeature"), "hem type retained in timeline refusal");
            }
            object[] numericTypes = { 75266, 75267L, 75268 };
            string[] typeNames = { "teardrop", "rolled", "double" };
            string[] enumNames = { "kTeardropHem", "kRolledHem", "kDoubleHem" };
            for (int i = 0; i < numericTypes.Length; i++)
            {
                string reason = HemCompatibility.Refusal("S04 hem", new SyntheticHemFeature {
                    Definition = new SyntheticHemDefinition { HemType = numericTypes[i] } });
                Check(reason.Contains("S04 hem") && reason.Contains(typeNames[i])
                    && reason.Contains(enumNames[i]) && reason.Contains(numericTypes[i].ToString())
                    && reason.Contains("not supported yet"), "numeric hem refusal names feature and option");
                string json = W(ModelBuilder.Unsupported("hem1", "S04 hem", false, "HemFeature", reason));
                Check(json.Contains(enumNames[i]) && json.Contains("HemFeature")
                    && !json.Contains("sheet_hem"), "numeric hem emits refusal without substitute geometry");
            }
            foreach (object definition in new object[] { null, new object(), new SyntheticHemDefinition() })
            {
                string reason = HemCompatibility.Refusal("Unreadable hem", new SyntheticHemFeature { Definition = definition });
                Check(reason.Contains("Unreadable hem") && reason.Contains("hem type unavailable")
                    && reason.Contains("exact hem translation refused"), "missing hem definition or type refused explicitly");
            }
            Check(HemCompatibility.Refusal("Missing feature", null).Contains("HemFeature.Definition"),
                "missing hem feature identifies failed member");
        }

        private static void FlangeRefusalTests()
        {
            foreach (string kind in new[] { "kOffsetWidthExtent", "kWidthOffsetWidthExtent", "kFromToWidthExtent" })
                Check(FlangeCompatibility.PartialWidth(kind), "measured width path " + kind);
            Check(!FlangeCompatibility.PartialWidth("kEdgeWidthExtent"), "full width retains old path");
            Check(Refusal(delegate { FlangeCompatibility.PartialWidth("kCenteredWidthExtent"); }).Contains("not supported yet"), "centered width named refusal");
            var cylinders = new List<double[]> { new[] { 0.5, 3.5 }, new[] { 0.5, 3.5 } };
            double[] measured = FlangeCompatibility.MeasuredSetbacks(4, cylinders, null);
            Near(measured[0], 5, "measured start cm to mm");
            Near(measured[1], 5, "measured end cm to mm");
            cylinders[1] = new[] { 0.5, 3.4 };
            Check(Refusal(delegate { FlangeCompatibility.MeasuredSetbacks(4, cylinders, null); }).Contains("inconsistent"), "mismatched bend skins refused");
            cylinders[0] = cylinders[1] = new[] { 0.5, 2.8 };
            Check(Refusal(delegate { FlangeCompatibility.MeasuredSetbacks(4, cylinders, null); }).Contains("growth side"), "unknown growth refuses unequal spans");
            measured = FlangeCompatibility.MeasuredSetbacks(4, cylinders, false);
            Near(measured[0], 12, "reverse orientation start");
            Near(measured[1], 5, "reverse orientation end");
            cylinders[0] = cylinders[1] = new[] { -0.1, 3.5 };
            Check(Refusal(delegate { FlangeCompatibility.MeasuredSetbacks(4, cylinders, null); }).Contains("outside"), "out of edge refused");
            cylinders.Clear();
            Check(Refusal(delegate { FlangeCompatibility.MeasuredSetbacks(4, cylinders, null); }).Contains("pair"), "missing cylinders refused");
            FlangeCompatibility.RequireFullEdgeWidth("kEdgeWidthExtent", false);
            foreach (string kind in new[] { "kEdgeWidthExtent", "kWidthOffsetWidthExtent", "kOffsetWidthExtent", "kFromToWidthExtent", "kCenteredWidthExtent", "unknown" })
            {
                Check(Refusal(delegate { FlangeCompatibility.RequireFullEdgeWidth(kind, true); }).Contains(kind), "width override refused by extent name");
                if (kind != "kEdgeWidthExtent")
                    Check(Refusal(delegate { FlangeCompatibility.RequireFullEdgeWidth(kind, false); }).Contains(kind), "partial width refused by extent name");
            }
            var independent = new List<double[]> {
                new double[] { 0, 0, 0 }, new double[] { 10, 0, 0 },
                new double[] { 0, 10, 0 }, new double[] { 10, 10, 0 } };
            FlangeCompatibility.RequireIndependentEdges(independent, Math.PI / 2, 2);
            Check(Refusal(delegate { FlangeCompatibility.RequireIndependentEdges(independent, Math.PI / 3, 2); }) != null, "multi-edge non-right angle refused");
            Check(Refusal(delegate { FlangeCompatibility.RequireIndependentEdges(independent, Math.PI / 2, 5); }) != null, "touching clearance envelopes refused");
            independent[2] = new double[] { 10, 0, 0 };
            Check(Refusal(delegate { FlangeCompatibility.RequireIndependentEdges(independent, Math.PI / 2, 2); }) != null, "adjacent multi-edge corners refused");
            FlangeCompatibility.RequireIndependentEdges(independent, Math.PI / 2, 2, true);
            Func<object, double> cornerCm = delegate(object value) { return Convert.ToDouble(value); };
            foreach (object choice in new object[] { 28417, 28418, 28419, 28420,
                "kRoundCornerReliefShape", "kSquareCornerReliefShape", "kTearCornerReliefShape",
                "kDefaultCornerReliefShape", "unknown" })
            {
                object cornerChoice = choice;
                foreach (bool autoMiter in new[] { true, false })
                {
                    bool miter = autoMiter;
                    string reason = Refusal(delegate { FlangeCompatibility.ResolveCorner(delegate(string field) {
                        if (field == "CornerOptions.CornerReliefShape") return cornerChoice;
                        if (field == "ApplyAutoMitering") return miter;
                        throw new Exception("unverified geometry must not read dimensions");
                    }, cornerCm); });
                    Check(reason.Contains(Convert.ToString(choice)) && reason.Contains("not verified yet")
                        && reason.Contains("ApplyAutoMitering=" + miter), "corner refused with source shape and miter mode");
                }
            }
            Check(Refusal(delegate { FlangeCompatibility.ResolveCorner(delegate(string field) {
                throw new InvalidOperationException();
            }, cornerCm); }).Contains("unreadable CornerReliefShape"), "missing corner options refused");
            foreach (string kind in new[] { "kButtSeam", "kOverlapSeam", "kReverseOverlapSeam", "unknown" })
            {
                string reason = FlangeCompatibility.CornerSeamRefusal(delegate(string field) { return kind; });
                Check(reason.Contains(kind) && reason.Contains("not verified yet"), "seam refused by source kind");
            }
            Check(FlangeCompatibility.CornerSeamRefusal(delegate(string field) {
                throw new InvalidOperationException();
            }).Contains("unreadable SeamType: not verified yet"), "unreadable seam refused");
            Check(!FlangeCompatibility.FlipFromDirection(20993), "positive flange side");
            Check(FlangeCompatibility.FlipFromDirection(20994), "negative flange side");
            Check(Refusal(delegate { FlangeCompatibility.FlipFromDirection(20995); }) != null, "symmetric flange refused");
            Check(Refusal(delegate { FlangeCompatibility.FlipFromDirection(123); }) != null, "unknown flange side refused");
            var attempts = new List<string>();
            object height = ModelBuilder.FlangeRead("height", delegate(string path) {
                attempts.Add(path);
                if (path == "Distance.Value") throw new InvalidOperationException();
                return path == "Height.Value" ? (object)2.5 : null;
            }, "Distance.Value", "Distance", "Height.Value");
            Near((double)height, 2.5, "height fallback returns source value");
            Check(attempts.Count == 3, "null and missing flange fields advance fallback");
            try {
                ModelBuilder.FlangeRead("edges", delegate(string path) { return null; }, "Edges", "FlangeEdges");
                Check(false, "missing edge selection refused");
            } catch (InvalidOperationException ex) {
                Check(ex.Message.Contains("Edges, FlangeEdges"), "refusal lists every spelling tried");
            }
            string round = W(ModelBuilder.Fillet("round1", "Corner Round1", false,
                new[] { new KeyValuePair<double, List<double[]>>(0.3,
                    new List<double[]> { new double[] { 0, 0, 0.1 } }) }));
            Check(round.Contains("\"radius_mm\":3") && round.Contains("\"point\":[0,0,1]"),
                "corner round radius and input point convert cm to mm");
            var indices = new List<int>();
            var groups = EdgeCompatibility.CornerRoundGroups(2, delegate(int index) {
                indices.Add(index);
                return new KeyValuePair<double, List<double[]>>(index * 0.3,
                    new List<double[]> { new double[] { index, 0, 0 } });
            });
            Check(indices.Count == 2 && indices[0] == 1 && indices[1] == 2,
                "corner round reads every indexed set using one-based indices");
            string multi = W(ModelBuilder.Fillet("round2", "Corners", false, groups));
            Check(multi.Contains("\"radius_mm\":3") && multi.Contains("\"radius_mm\":6") &&
                multi.Contains("[10,0,0]") && multi.Contains("[20,0,0]"),
                "corner round preserves distinct radii and selections in mm");
            Check(Refusal(delegate { EdgeCompatibility.CornerRoundGroups(0, delegate(int i) {
                throw new Exception("must not read an empty definition");
            }); }) != null, "empty corner round definition refused");
            foreach (double invalid in new[] { 0.0, -1.0, Double.NaN, Double.PositiveInfinity })
                Check(Refusal(delegate { EdgeCompatibility.CornerRoundGroups(1, delegate(int i) {
                    return new KeyValuePair<double, List<double[]>>(invalid, groups[0].Value);
                }); }) != null, "invalid corner round radius refused");
            Check(Refusal(delegate { EdgeCompatibility.CornerRoundGroups(1, delegate(int i) {
                return new KeyValuePair<double, List<double[]>>(0.3, new List<double[]>());
            }); }) != null, "corner round with no selected edges refused");
            Check(Refusal(delegate { EdgeCompatibility.CornerRoundGroups(2, delegate(int i) {
                if (i == 2) throw new InvalidOperationException("unreadable second set");
                return groups[0];
            }); }) != null, "unreadable later set refuses the entire corner round");
            var aliases = new List<string>();
            object selected = ModelBuilder.ReadAlias("CornerRound", delegate(string path) {
                aliases.Add(path);
                if (path == "Definition.Radius") throw new InvalidOperationException();
                return path == "Radius" ? (object)2.0 : null;
            }, "Definition.Radius", "CornerRoundDefinition.Radius", "Radius", "unused");
            Near((double)selected, 2, "corner round radius alias");
            Check(aliases.Count == 3, "alias chain stops at readable value");
            try {
                ModelBuilder.ReadAlias("ContourFlange", delegate(string path) { return null; }, "Profile", "Path", "Sketch");
                Check(false, "missing contour aliases refused");
            } catch (InvalidOperationException ex) {
                Check(ex.Message.Contains("Profile=null, Path=null, Sketch=null"), "all contour names reported");
            }
            var reads = new List<string>();
            string audit = ModelBuilder.FlangeAudit(true, delegate(string path) {
                reads.Add(path);
                if (path == "Edge") throw new InvalidOperationException("missing API member");
                return path == "Face" ? null : new object();
            });
            Check(audit.Contains("Edge=unavailable"), "attachment read failure is explicit");
            Check(audit.Contains("Face=null"), "null attachment differs from failed read");
            foreach (string path in new[] { "Extent.Distance", "Extent.Direction", "BendRadius",
                "EdgeSet.WidthExtent", "EdgeSet.Offset", "ApplyAutoMitering",
                "CornerOptions.CornerReliefShape", "CornerOptions.CornerReliefSize" })
                Check(reads.Contains(path), "audit continues after missing attachment: " + path);
            string cornerValues = ModelBuilder.FlangeAudit(false, delegate(string path) {
                if (path == "ApplyAutoMitering") return "synthetic-miter";
                if (path == "MiterGap.Value") return 0.125;
                if (path == "CornerOptions.CornerReliefShape") return "synthetic-round";
                if (path == "CornerOptions.CornerReliefSize.Value") return 0.25;
                if (path == "CornerOptions.CornerReliefSize") return new object();
                throw new InvalidOperationException("missing");
            });
            Check(cornerValues.Contains("ApplyAutoMitering=synthetic-miter"), "corner kind retained");
            Check(cornerValues.Contains("MiterGap.Value=0.125"), "corner gap parameter value retained");
            Check(cornerValues.Contains("CornerOptions.CornerReliefShape=synthetic-round"), "corner shape retained");
            Check(cornerValues.Contains("CornerOptions.CornerReliefSize.Value=0.25"), "corner size parameter value retained");
            Check(cornerValues.Contains("CornerOptions.CornerReliefSize=read"), "corner COM objects are not stringified");
            var cornerReads = new List<string>();
            string corner = ModelBuilder.FeatureReadRefusal("CornerRoundFeature", delegate(string path) {
                cornerReads.Add(path);
                throw new InvalidOperationException("missing API member");
            });
            Check(cornerReads.Count == 2, "corner round probes continue after first failure");
            Check(corner.Contains("Definition=unavailable") && corner.Contains("Definition.EdgeSetCount=unavailable"), "corner round refusal identifies missing properties");
            reads.Clear();
            ModelBuilder.FlangeAudit(false, delegate(string path) { reads.Add(path); return null; });
            Check(reads.Contains("HeightExtent.Distance.Value") && reads.Contains("HeightExtent.Type") && reads.Contains("FlangeAngle"), "edge flange audits actual extent and angle before refusal");
            string edge = ModelBuilder.UnsupportedReason("FlangeFeature");
            foreach (string option in new[] { "edges", "distance/extent type", "height reference",
                "angle", "bend radius", "bend position", "side/direction", "relief" })
                Check(edge.Contains(option), "edge flange refusal names " + option);
            string cfr = ModelBuilder.ContourFlangeRefusal(delegate(string field) {
                if (field == "DefaultWidthExtentType") return "kOffsetWidthExtent";
                if (field == "Edges.Count") return "2";
                throw new InvalidOperationException(field);
            });
            Check(cfr.Contains("unsupported (kOffsetWidthExtent)"), "contour flange names its unsupported width extent");
            Check(cfr.Contains("Edges.Count=2") && cfr.Contains("ExtentDirection=unreadable"), "contour flange reports typed reads and unreadable members");
            Check(ModelBuilder.ContourFlangeRefusal(delegate(string field) { return "kEdgeWidthExtent"; }).Contains("width extent edge-width"), "edge-width extent is named, still refused");
            // Synthetic sheet cut: preserve the feature identity and name every missing semantic.
            string sheetCutReason = ModelBuilder.UnsupportedReason("CutFeature");
            JObj sheetCutFake = ModelBuilder.Unsupported("cut1", "Synthetic sheet cut", false,
                "CutFeature", sheetCutReason);
            Check((string)sheetCutFake.Get("kind") == "unsupported"
                && (string)sheetCutFake.Get("source_type") == "CutFeature"
                && (string)sheetCutFake.Get("name") == "Synthetic sheet cut", "sheet cut refusal retains identity");
            foreach (string missingCutSemantic in new[] { "SheetCut_unmapped", "profile", "extent",
                "material side", "across-bend", "ordinary solid extrusion cut" })
                Check(((string)sheetCutFake.Get("reason")).Contains(missingCutSemantic),
                    "sheet cut refusal names " + missingCutSemantic);
            string contour = ModelBuilder.UnsupportedReason("ContourFlangeFeature");
            foreach (string option in new[] { "profile", "attachment edges", "distance/extent type",
                "side/direction", "bend radius", "relief", "unfold rule" })
                Check(contour.Contains(option), "contour flange refusal names " + option);
            foreach (string type in new[] { "FlangeFeature", "ContourFlangeFeature" })
            {
                JObj item = ModelBuilder.Unsupported("t1", "Flange1", false, type,
                    ModelBuilder.UnsupportedReason(type));
                Check((string)item.Get("kind") == "unsupported", "flange remains explicitly refused");
                Check((string)item.Get("source_type") == type, "flange refusal retains source type");
                Check((string)item.Get("reason") == ModelBuilder.UnsupportedReason(type),
                    "flange refusal retains named missing options");
            }
        }

        // Stand-ins with the members the API reference gives each width extent.
        public sealed class DistanceStandIn { public object Distance { get; set; } public object Direction { get; set; } }
        public sealed class CenteredStandIn { public object Width { get; set; } }
        public sealed class OffsetStandIn
        {
            public object OffsetDistanceOne { get; set; }
            public object OffsetEntityOne { get; set; }
            public object OffsetDistanceTwo { get; set; }
            public object OffsetEntityTwo { get; set; }
        }
        public sealed class WidthOffsetStandIn
        {
            public object Width { get; set; }
            public object OffsetDistance { get; set; }
            public object OffsetEntity { get; set; }
            public object PositiveDirection { get; set; }
        }
        public sealed class FromToStandIn { public object FromEntity { get; set; } public object ToEntity { get; set; } }
        public sealed class AsymmetricStandIn
        {
            public bool IsDistanceWidthExtentAsymmetric { get; set; }
            public object DistanceWidthExtentTwo { get; set; }
        }

        private static JObj Extent(string kind, object extent, object definition)
        {
            return ContourFlangeCompatibility.WidthExtent(new SourceValues(), delegate { return kind; },
                delegate { return extent; }, definition, Convert.ToString,
                delegate(object entity) { return "entity " + entity; });
        }

        private static double[][] Flat(double x, double y, double nx, double ny)
        {
            return new[] { new[] { x, y, 0.0 }, new[] { nx, ny, 0.0 } };
        }

        private static void ContourFlangeTests()
        {
            // An L in the XY plane: 40 mm along +X, then 30 mm along +Y. Thickness 2 mm. Faces are in cm.
            SketchBuilder sketch = new SketchBuilder("s1", "Profile", false);
            sketch.Plane = ModelBuilder.Plane(new double[3], new[] { 1.0, 0, 0 }, new[] { 0.0, 1, 0 });
            JObj along = sketch.LineOrArc(sketch.AddLine(0, 0, 4, 0, false));
            JObj up = sketch.LineOrArc(sketch.AddLine(4, 0, 4, 3, false));
            Check(along != null && up != null && sketch.LineOrArc("l9") == null, "path curves found by id");
            var path = new List<JObj> { along, up };
            var none = new List<double[][]>();
            double[][] endFace = Flat(0, 0, -1, 0), sideFace = new[] { new double[3], new[] { 0.0, 0, 1 } };
            var left = new List<double[][]> { Flat(1, 0, 0, -1), Flat(1, 0.2, 0, 1), endFace, sideFace };
            var right = new List<double[][]> { Flat(1, 0, 0, 1), Flat(1, -0.2, 0, -1), endFace, sideFace };
            Func<IList<JObj>, IList<double[][]>, string> side = delegate(IList<JObj> curves, IList<double[][]> faces) {
                return ContourFlangeCompatibility.ThicknessSide(sketch.Plane, curves, 2, faces, none);
            };
            Check(side(path, left) == "left", "thickness left of the path");
            Check(side(path, right) == "right", "thickness right of the path");
            Check(side(new List<JObj> { up, along }, new List<double[][]> { Flat(1, 0, 0, -1), Flat(1, 0.2, 0, 1) }) == "right",
                "the other travel direction turns the side around");
            Check(side(path, new List<double[][]> { Flat(4, 1, 1, 0), Flat(3.8, 1, -1, 0) }) == "left",
                "a later curve alone shows the side");
            Check(side(new List<JObj> { along }, left) == "left", "a single line runs from its start to its end");
            Check(side(path, new List<double[][]> { Flat(1, 0.1, 0, 1), Flat(1, -0.1, 0, -1) }) == "centered", "thickness on both sides");

            // The same L on a plane whose normal points along -Y, away from the origin.
            JObj turned = ModelBuilder.Plane(new[] { 0.0, 7, 0 }, new[] { 1.0, 0, 0 }, new[] { 0.0, 0, 1 });
            Check(ContourFlangeCompatibility.ThicknessSide(turned, path, 2, new List<double[][]> {
                new[] { new[] { 1.0, 0, 0 }, new[] { 0.0, 0, -1 } }, new[] { new[] { 1.0, 0, 0.2 }, new[] { 0.0, 0, 1 } } }, none) == "left",
                "the side follows the sketch axes on a turned plane");

            // A quarter arc around the origin, radius 10 mm; the exported arc runs counterclockwise.
            JObj arc = sketch.LineOrArc(sketch.AddArc(0, 0, 1, 0, 0, 1, 1, Math.PI / 2, false));
            Func<double, double[][]> round = delegate(double radius) {
                return new[] { new[] { 0.0, 0, 5 }, new[] { 0.0, 0, -1 }, new[] { radius } };
            };
            Check(ContourFlangeCompatibility.ThicknessSide(sketch.Plane, new List<JObj> { arc }, 2, none,
                new List<double[][]> { round(1), round(0.8) }) == "left", "thickness toward the arc center is left");
            Check(ContourFlangeCompatibility.ThicknessSide(sketch.Plane, new List<JObj> { arc }, 2, none,
                new List<double[][]> { round(1), round(1.2) }) == "right", "thickness away from the arc center is right");

            // Sides that can't be told are unread, never guessed, and don't take another value with them.
            foreach (var faces in new[] { none,
                new List<double[][]> { Flat(1, 0, 0, 1) },
                new List<double[][]> { Flat(1, 0, 0, 1), Flat(1, 0.3, 0, 1) },
                new List<double[][]> { Flat(1, 0, 0, 1), Flat(1, 0.2, 0, 1), Flat(1, -0.2, 0, 1) },
                new List<double[][]> { Flat(1, 0, 0, 1), Flat(1, 0.2, 0, 1), Flat(4, 1, 1, 0), Flat(4.2, 1, 1, 0) } })
            {
                List<double[][]> given = faces;
                SourceValues values = SourceValues.OnReplayedFeature();
                values.Read("thickness_side", delegate { return side(path, given); });
                values.Read("later", delegate { return 1.0; });
                JObj unread = values.Build();
                Check(!unread.Has("thickness_side") && unread.Has("later"), "an unclear side is absent, later values stay");
                Check(((string)((JArr)unread.Get("unread"))[0]).StartsWith("thickness_side: "), "an unclear side says why");
                Check(!unread.Has("replayable"), "a replayed feature's observations say nothing about replay");
            }
            Check(Refusal(delegate { side(new List<JObj> { along, arc }, left); }).Contains("do not meet"), "a broken path has no direction");
            JObj back = sketch.LineOrArc(sketch.AddLine(4, 0, 0, 0, false));
            Check(Refusal(delegate { side(new List<JObj> { along, back }, left); }).Contains("ambiguous"), "a path closed by two curves has no direction");
            Check(Refusal(delegate { ContourFlangeCompatibility.ThicknessSide(sketch.Plane, path, 0, left, none); }).Contains("thickness"), "no thickness, no side");

            // Every width extent type of an attached flange.
            Func<double, LimitParameter> cm = delegate(double value) { return new LimitParameter { Value = value }; };
            Check(W(Extent("kEdgeWidthExtent", null, null)) == "{\"replayable\":false,\"type\":\"kEdgeWidthExtent\",\"unread\":[]}", "edge width has a type only");
            Check(W(Extent("kCenteredWidthExtent", new CenteredStandIn { Width = cm(1.2) }, null))
                == "{\"replayable\":false,\"type\":\"kCenteredWidthExtent\",\"width_mm\":12,\"unread\":[]}", "centered width");
            Check(W(Extent("kOffsetWidthExtent", new OffsetStandIn { OffsetDistanceOne = cm(0.3), OffsetEntityOne = "a",
                OffsetDistanceTwo = cm(0.5), OffsetEntityTwo = "b" }, null))
                == "{\"replayable\":false,\"type\":\"kOffsetWidthExtent\",\"offset_one_mm\":3,\"offset_one_from\":\"entity a\","
                + "\"offset_two_mm\":5,\"offset_two_from\":\"entity b\",\"unread\":[]}", "offset width");
            Check(W(Extent("kWidthOffsetWidthExtent", new WidthOffsetStandIn { Width = cm(2), OffsetDistance = cm(0),
                OffsetEntity = "a", PositiveDirection = false }, null))
                == "{\"replayable\":false,\"type\":\"kWidthOffsetWidthExtent\",\"width_mm\":20,\"offset_mm\":0,"
                + "\"offset_from\":\"entity a\",\"positive_direction\":false,\"unread\":[]}", "width and offset; zero and false are values");
            Check(W(Extent("kFromToWidthExtent", new FromToStandIn { FromEntity = "a", ToEntity = "b" }, null))
                == "{\"replayable\":false,\"type\":\"kFromToWidthExtent\",\"from\":\"entity a\",\"to\":\"entity b\",\"unread\":[]}", "from-to width");
            var distance = new DistanceStandIn { Distance = cm(4), Direction = "kNegativeExtentDirection" };
            JObj two = Extent("kDistanceExtent", distance, new AsymmetricStandIn { IsDistanceWidthExtentAsymmetric = true,
                DistanceWidthExtentTwo = new DistanceStandIn { Distance = cm(1) } });
            Check((double)two.Get("distance_mm") == 40 && (string)two.Get("direction") == "kNegativeExtentDirection"
                && (double)two.Get("distance_two_mm") == 10, "distance width with a second distance");
            JObj symmetric = Extent("kDistanceExtent", distance, new AsymmetricStandIn());
            Check((bool)symmetric.Get("asymmetric") == false && !symmetric.Has("distance_two_mm"), "one distance has no second");
            JObj older = Extent("kDistanceExtent", distance, new object());
            Check((double)older.Get("distance_mm") == 40 && !older.Has("asymmetric") && ((JArr)older.Get("unread")).Count == 1,
                "an Inventor without the second distance lists it as unread and keeps the first");

            // One failure keeps the rest.
            JObj partial = Extent("kOffsetWidthExtent", new OffsetStandIn { OffsetDistanceOne = cm(0.3), OffsetEntityOne = "a",
                OffsetEntityTwo = "b" }, null);
            Check((double)partial.Get("offset_one_mm") == 3 && partial.Has("offset_two_from") && !partial.Has("offset_two_mm"), "other extent values stay");
            Check((string)((JArr)partial.Get("unread"))[0] == "offset_two_mm: OffsetDistanceTwo is null", "unread extent value says why");
            Check(((string)((JArr)Extent("kFutureExtent", null, null).Get("unread"))[0]).Contains("kFutureExtent"), "an unknown extent type is named");
            JObj untyped = ContourFlangeCompatibility.WidthExtent(new SourceValues(), delegate { throw new InvalidOperationException("gone"); },
                delegate { return null; }, null, Convert.ToString, delegate(object entity) { return entity; });
            Check(((JArr)untyped.Get("unread")).Count == 2 && !untyped.Has("type"), "an unread type gets no default");
            JArr edges = ContourFlangeCompatibility.Each(3, delegate(int i) {
                if (i == 2) throw new InvalidOperationException("an attachment edge is not straight");
                return new JObj().Add("start", i);
            });
            Check(W(edges) == "[{\"start\":1},{\"unread\":[\"edge: an attachment edge is not straight\"]},{\"start\":3}]",
                "an unread edge keeps its place and the others");
        }

        private static void PatternTests()
        {
            foreach (string compute in new[] { "kOptimizedCompute", "kIdenticalCompute" })
                PatternCompatibility.Compute(compute);
            try { PatternCompatibility.Compute("kAdjustToModelCompute"); Check(false, "adjusted compute refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("pattern_compute_type"), "adjusted refusal named"); }
            JObj grid = new JObj().Add("count1", 3).Add("dir1", new JArr(1.0, 0.0, 0.0))
                .Add("distance1", "count_spacing").Add("spacing1", 2.0);
            PatternCompatibility.Separate(new[] {0.0,0,0}, new[] {1.0,1,1}, grid, false);
            grid.Add("spacing1", 1.0);
            try { PatternCompatibility.Separate(new[] {0.0,0,0}, new[] {1.0,1,1}, grid, false); Check(false, "touch refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("pattern_geometry_overlap"), "overlap named"); }
            grid.Add("spacing1", 0.5);
            try { PatternCompatibility.Separate(new[] {0.0,0,0}, new[] {1.0,1,1}, grid, false); Check(false, "overlap refused"); }
            catch (InvalidOperationException) { }
            grid.Add("distance1", "count_extent").Add("extent1", 6.0)
                .Add("count2", 2).Add("dir2", new JArr(0.0, -1.0, 0.0))
                .Add("distance2", "count_spacing").Add("spacing2", 3.0);
            PatternCompatibility.Separate(new[] {0.0,0,0}, new[] {1.0,1,1}, grid, false);
            JObj ring = new JObj().Add("count", 4).Add("angle", 360.0).Add("reversed", true)
                .Add("axis", new JObj().Add("origin", new JArr(0.0,0.0,0.0)).Add("dir", new JArr(0.0,0.0,1.0)));
            PatternCompatibility.Separate(new[] {9.0,0,0}, new[] {10.0,1,1}, ring, true);
            ring.Add("angle", 180.0);
            PatternCompatibility.Separate(new[] {9.0,0,0}, new[] {10.0,1,1}, ring, true);
            try { PatternCompatibility.Separate(new[] {-1.0,-1,-1}, new[] {1.0,1,1}, ring, true); Check(false, "axis overlap refused"); }
            catch (InvalidOperationException) { }
            try { PatternCompatibility.Separate(new[] {double.NaN,0,0}, new[] {1.0,1,1}, grid, false); Check(false, "invalid bounds refused"); }
            catch (InvalidOperationException) { }
            foreach (string compute in new[] { "kOptimizedCompute", "kIdenticalCompute" })
                ModelBuilder.RectangularPatternOptions(compute, false);
            foreach (string compute in new[] { "kAdjustToModelCompute", "unknown" })
            {
                try { ModelBuilder.RectangularPatternOptions(compute, false); Check(false, "compute refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains(compute), "compute refusal names value"); }
            }
            try { ModelBuilder.RectangularPatternOptions("kOptimizedCompute", true); Check(false, "midplane refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("MidPlanePattern"), "midplane named"); }
            Check(!ModelBuilder.RectangularPatternExtent("kDefault"), "default is per-copy spacing");
            Check(ModelBuilder.RectangularPatternExtent("kFitted"), "fitted is total extent");
            try { ModelBuilder.RectangularPatternExtent("kFitToPathLength"); Check(false, "path length refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("kFitToPathLength"), "path mode named"); }
            foreach (double count in new[] { Double.NaN, Double.PositiveInfinity, 0, 10001 })
            {
                try { ModelBuilder.PatternDirection(new[] {1.0,0,0}, count, 1, false, true); Check(false, "invalid count refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("pattern_count"), "count refusal named"); }
            }
            Check(W(ModelBuilder.PatternSkips(new[] {false, true, false}, 3, 1)) == "[2]", "seed-inclusive skips");
            Check(W(ModelBuilder.PatternSkips(new[] {true, false}, 3, 1)) == "[2]", "copy-only skips");
            Check(W(ModelBuilder.PatternSkips(new[] {false, false}, 3, 2)) == "[]", "unsuppressed grid");
            foreach (int second in new[] {1, 2})
            {
                try { ModelBuilder.PatternSkips(new[] {true}, 4, second); Check(false, "ambiguous skips refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("pattern_skipped_instances"), "skip refusal named"); }
            }
            Check(W(ModelBuilder.MirrorPlane(new[] {0.5, 0, 0}, new[] {-2.0, 0, 0})).Contains("\"origin\":[5,0,0]"), "offset mirror cm to mm");
            Check(W(ModelBuilder.MirrorPlane(new double[3], new[] {-2.0, 0, 0})).Contains("\"normal\":[-1,0,0]"), "mirror normal normalized");
            JObj spacing = ModelBuilder.PatternDirection(new[] {2.0,0.0,0.0}, 3, 2, false, false);
            Check(W(spacing).Contains("count_spacing"), "pattern spacing mode");
            Check(W(spacing.Get("dir")) == "[-1,0,0]", "pattern direction normalized and reversed");
            Near((double)spacing.Get("spacing"), 20, "pattern cm to mm");
            JObj extent = ModelBuilder.PatternDirection(new[] {0.0,1.0,0.0}, 4, 6, true, true);
            Near((double)extent.Get("extent"), 60, "pattern extent retained");
            bool refused = false;
            try { ModelBuilder.PatternDirection(new[] {1.0,0.0,0.0}, 2.5, 1, false, true); }
            catch (InvalidOperationException ex) { refused = ex.Message.StartsWith("pattern_count:"); }
            Check(refused, "fractional pattern count refused by name");
            JObj pattern = ModelBuilder.Pattern("p", "Grid", false, false, false, new JArr("Hole1"), new JObj());
            Check(W(pattern).Contains("rectangular_pattern"), "pattern kind");
            Check(W(pattern).Contains("Hole1"), "pattern parents retained");
        }

        private static void PathFeatureTests()
        {
            var spatial = new SketchBuilder("space", "Spatial", false);
            Check(PathCompatibility.SpatialCurve(spatial, new[] { 1.0, 2.0, 3.0 },
                new[] { 1.0, 2.0, 5.0 }, null, null, 0) == "l1", "3D vertical line exact local frame");
            Check(W(spatial.Build()).Contains("20"), "3D line length converts to mm");
            var arc3 = new SketchBuilder("arc3", "Spatial arc", false);
            Check(PathCompatibility.SpatialCurve(arc3, new[] { 1.0, 0.0, 0.0 },
                new[] { 0.0, 0.0, 1.0 }, new[] { 0.0, 0.0, 0.0 }, new[] { 0.0, -1.0, 0.0 }, Math.PI/2) == "a1",
                "3D arc on XZ plane retains normal and sweep");
            Check(W(arc3.Build()).Contains("90"), "quarter arc sweep retained");
            Check(Refusal(delegate { PathCompatibility.SpatialCurve(new SketchBuilder("b", "Bad", false),
                new[] { 1.0, 0.0, 0.0 }, new[] { 0.0, 0.0, 1.0 }, new[] { 0.0, 0.0, 0.0 },
                new[] { 0.0, 1.0, 0.0 }, Math.PI/2); }) != null, "opposite arc normal refused instead of approximated");
            Check(Refusal(delegate { PathCompatibility.SpatialCurve(spatial, new[] { 0.0, 0.0, 0.0 },
                new[] { 0.0, 0.0, 0.0 }, null, null, 0); }) != null, "degenerate spatial line refused");
            var regions = new List<Region> { Rectangle(1, 0, 1, 1, "p") };
            string coil = W(ModelBuilder.Coil("c", "Coil", false, "s", regions, "axis", 0.5, 4, true, false, 0, "new"));
            Check(coil.Contains("\"sketch\":\"s\""), "coil references its sketch by the given id");
            Check(coil.Contains("\"pitch_mm\":5"), "coil pitch converts cm to mm");
            Check(coil.Contains("\"clockwise\":true"), "coil handedness preserved");
            bool refused = false;
            try { ModelBuilder.Coil("c", "Taper", false, "s", regions, "a", 1, 2, false, false, 0.1, "new"); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "coil taper refused");
            string sweep = W(ModelBuilder.Sweep("w", "Sweep", false, "s", regions, "p",
                new List<string> { "l2", "a1" }, "parallel", "new"));
            Check(sweep.Contains("\"path\":[\"l2\",\"a1\"]"), "ordered sweep path preserved");
            Check((int)PathCompatibility.Read(new ModernPatternInput(), "SweepFeature", "Missing", "XCount") == 99,
                "path reader tries alternate names and prefers feature members");
            try { PathCompatibility.Read(new object(), "SweepFeature", "Orientation", "ProfileOrientation"); Check(false, "missing path option refused"); }
            catch (InvalidOperationException ex) {
                Check(ex.Message.Contains("Definition.Orientation") && ex.Message.Contains("Definition.ProfileOrientation"), "all path spellings named");
            }
            Check((string)PathCompatibility.Read(new LegacyRectInput(), "RectangularPatternFeature",
                "XDirectionSpacingType", "XSpacingType") == "kFitted", "2016 rectangular spacing type member read");
            try { PathCompatibility.Read(new LegacyRectInput(), "RectangularPatternFeature", "YDirectionSpacingType", "YSpacingType"); Check(false, "missing Y spacing refused"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("YDirectionSpacingType") && ex.Message.Contains("YSpacingType"), "both spacing spellings named"); }
            Check((int)PathCompatibility.Read(new ModernPatternInput(), "SweepFeature", "Definition.XCount") == 6,
                "path reader accepts definition members");
            Check(W(PathCompatibility.RevolveAngles(new JObj(), Math.PI, 0, true)).Contains("\"symmetric\":true"), "symmetric revolve direction retained");

            Check(W(ModelBuilder.Revolve("negative", "Negative", false, "s", regions, "axis", -Math.PI / 2, "new")).Contains("\"angle_deg\":-90"), "signed revolve model");
            Near(PathCompatibility.RevolveAngle(Math.PI / 2, "kNegativeExtentDirection"), -Math.PI / 2, "negative revolve direction");
            Check(W(PathCompatibility.RevolveAngles(new JObj(), -Math.PI / 2, -Math.PI / 4, false)).Contains("\"angle2_deg\":-45"), "negative primary preserves opposite second side");
            try { PathCompatibility.RevolveAngles(new JObj(), -Math.PI, Math.PI / 4, false); Check(false, "same-side negative revolve refused"); }
            catch (InvalidOperationException) { }
            JObj rev = ModelBuilder.Revolve("r", "Rev", false, "s", regions, "axis", Math.PI / 2, "new");
            Check(W(PathCompatibility.RevolveAngles(rev, Math.PI / 2, Math.PI / 4, false)).Contains("\"angle2_deg\":45"), "second revolve angle retained");
            foreach (double bad in new[] { Double.NaN, Double.PositiveInfinity, -1, 2 * Math.PI })
            {
                try { PathCompatibility.RevolveAngles(new JObj(), Math.PI, bad, false); Check(false, "invalid second angle refused"); }
                catch (InvalidOperationException ex) { Check(ex.Message.Contains("AngleTwo"), "second angle refusal named"); }
            }

        }

        // A 2 x 1 cm rectangle on XY with a corner at (1, 0), swept 5 cm up from the origin.
        private static StraightSweep Upright(Func<double[], double[]> end)
        {
            var sweep = new StraightSweep { Profile = new SectionMarks(), Result = new SectionMarks(),
                Normal = new[] { 0.0, 0, 1 }, From = new[] { 0.0, 0, 0 }, To = new[] { 0.0, 0, 5 } };
            foreach (double[] p in new[] { new[] { 1.0, 0, 0 }, new[] { 3.0, 0, 0 }, new[] { 3.0, 1, 0 }, new[] { 1.0, 1, 0 } })
            {
                sweep.Profile.Points.Add(p);
                sweep.Result.Points.Add(p);
                sweep.Result.Points.Add(end(p));
            }
            return sweep;
        }

        private static StraightSweep UprightCircle(double endRadius)
        {
            var sweep = new StraightSweep { Profile = new SectionMarks(), Result = new SectionMarks(),
                Normal = new[] { 0.0, 0, 1 }, From = new[] { 0.0, 0, 0 }, To = new[] { 0.0, 0, 5 } };
            sweep.Profile.Circles.Add(new[] { 0.0, 0, 0, 1 });
            sweep.Result.Circles.Add(new[] { 0.0, 0, 0, 1 });
            sweep.Result.Circles.Add(new[] { 0.0, 0, 5, endRadius });
            return sweep;
        }

        private static FaceRecord Flat(double[] point, double[] normal)
        {
            return new FaceRecord { Kind = "plane", Point = point, On = point, Direction = Geo.Normalize(normal), Body = "Solid1" };
        }

        private static FaceRecord Round(double[] point, double[] axis, double radius)
        {
            return new FaceRecord { Kind = "cylinder", Point = point, On = point, Direction = Geo.Normalize(axis), Radius = radius, Body = "Solid1" };
        }

        private static void RibTests()
        {
            // A line along X on the plane Z = 2, its wall 0.2 cm thick, square to the sketch.
            double[] at = { 0, 0, 2 }, up = { 0, 0, 1 };
            var line = new List<PathCurve> { new PathCurve { Start = new[] { 1.0, 0, 2 }, End = new[] { 5.0, 0, 2 } } };
            var faces = new List<FaceRecord> { Flat(new[] { 0.0, 0.1, 0 }, new[] { 0.0, 1, 0 }), Flat(new[] { 0.0, -0.1, 0 }, new[] { 0.0, -1, 0 }),
                Flat(new[] { 1.0, 0, 0 }, new[] { -1.0, 0, 0 }), Flat(at, up) };
            RibShape plain = SolidFeatureCompatibility.RibWalls(true, 0.2, at, up, line, faces);
            Check(plain.Pull == null && plain.Thickness == 0.2, "centered rib without draft");
            string rib = W(SolidFeatureCompatibility.Rib("t3", "Rib1", false, "t2", new[] { "l1" }, false, plain, null, true, false));
            Check(rib.Contains("\"symmetric\":false,\"flip\":false") && !rib.Contains("draft"), "a centered thickness is no growth to both sides");
            Check(Refusal(delegate { SolidFeatureCompatibility.Rib("t3", "Rib1", false, "t2", new[] { "l1" }, false, plain, null, true, true); }).Contains("ExtendProfile"), "extension square to the sketch refused");
            Check(W(SolidFeatureCompatibility.Rib("t3", "Web1", false, "t2", new[] { "l1", "l2" }, true, plain, 1, true, false)).Contains("\"kind\":\"web\""), "separate curves are a web");

            var oneSided = new List<FaceRecord> { Flat(new[] { 0.0, 0.2, 0 }, new[] { 0.0, 1, 0 }), Flat(at, new[] { 0.0, -1, 0 }) };
            Check(Refusal(delegate { SolidFeatureCompatibility.RibWalls(true, 0.2, at, up, line, oneSided); }).Contains("ThicknessDirection"), "one-sided wall refused");

            // Two degrees, widening downward: 0.15 cm from the line at the sketch, whatever Thickness held.
            double sin = Math.Sin(Math.PI / 90), cos = Math.Cos(Math.PI / 90);
            var leaning = new List<FaceRecord> { Flat(new[] { 0.0, 0.15, 2 }, new[] { 0, cos, sin }), Flat(new[] { 0.0, -0.15, 2 }, new[] { 0, -cos, sin }) };
            RibShape draft = SolidFeatureCompatibility.RibWalls(true, 0.4, at, up, line, leaning);
            Near(draft.Thickness, 0.3, "thickness measured at the sketch");
            Near(draft.DraftDegrees, 2, "draft measured from the walls");
            string drafted = W(SolidFeatureCompatibility.Rib("t3", "Rib1", false, "t2", new[] { "l1" }, false, draft, null, true, false));
            Check(drafted.Contains("\"draft_deg\":2,\"pull\":[0,0,1]"), "draft narrows along the pull");
            leaning.Add(Flat(new[] { 1.0, 0, 2 }, new[] { -cos, 0, sin }));
            Check(Refusal(delegate { SolidFeatureCompatibility.RibWalls(true, 0.4, at, up, line, leaning); }).Contains("draft"), "leaning end refused");
            faces.Add(Round(new[] { 3.0, 0, 2 }, up, 0.3));
            Check(Refusal(delegate { SolidFeatureCompatibility.RibWalls(true, 0.2, at, up, line, faces); }).Contains("boss"), "boss refused");

            var arc = new List<PathCurve> { new PathCurve { Start = new[] { 1.0, 0, 2 }, End = new[] { 0.0, 1, 2 }, Center = at, Normal = up, Radius = 1, Sweep = Math.PI / 2 } };
            SolidFeatureCompatibility.RibWalls(true, 0.2, at, up, arc, new List<FaceRecord> { Round(at, up, 0.9), Round(new[] { 0.0, 0, 0 }, up, 1.1) });
            Check(Refusal(delegate { SolidFeatureCompatibility.RibWalls(true, 0.2, at, up, arc, new List<FaceRecord> { Round(at, up, 1), Round(at, up, 1.2) }); }) != null, "one-sided wall along an arc refused");

            // In the sketch's plane the thickness goes across it.
            var inPlane = new List<FaceRecord> { Flat(new[] { 0.0, 0, 2.1 }, up), Flat(new[] { 0.0, 0, 1.9 }, new[] { 0.0, 0, -1 }), Round(at, up, 1) };
            Check(SolidFeatureCompatibility.RibWalls(false, 0.2, at, up, arc, inPlane).Pull == null, "rib in the sketch's plane");
            Check(Refusal(delegate { SolidFeatureCompatibility.RibWalls(false, 0.4, at, up, arc, inPlane); }).Contains("ThicknessDirection"), "off-center rib in the plane refused");
        }

        // The six sides of a block, in the order -X, +X, -Y, +Y, -Z, +Z.
        private static SolidState Block(string body, double x0, double y0, double z0, double x1, double y1, double z1)
        {
            var state = new SolidState { Volume = (x1 - x0) * (y1 - y0) * (z1 - z0) };
            state.Bodies.Add(body);
            state.Volumes[body] = state.Volume;
            double[] low = { x0, y0, z0 }, high = { x1, y1, z1 }, middle = { (x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2 };
            for (int axis = 0; axis < 3; axis++)
                foreach (int side in new[] { -1, 1 })
                {
                    double[] point = (double[])middle.Clone(), normal = { 0, 0, 0 };
                    point[axis] = side < 0 ? low[axis] : high[axis];
                    normal[axis] = side;
                    FaceRecord face = Flat(point, normal);
                    face.Body = body;
                    face.Area = state.Volume / (high[axis] - low[axis]);
                    state.Faces.Add(face);
                }
            return state;
        }

        private static readonly HashSet<string> NoNames = new HashSet<string>();

        private static void FaceDraftTests()
        {
            // A block on Z = 0 whose two X walls lean in by 3 degrees going up, about the plane Z = 1.
            double sin = Math.Sin(Math.PI / 60), cos = Math.Cos(Math.PI / 60);
            SolidState before = Block("Solid1", 0, 0, 0, 6, 4, 3), after = Block("Solid1", 0, 0, 0, 6, 4, 3);
            after.Faces[0] = Flat(new[] { 0.0, 2, 1 }, new[] { -cos, 0, sin });
            after.Faces[1] = Flat(new[] { 6.0, 2, 1 }, new[] { cos, 0, sin });
            JObj draft = FaceChanges.Draft("t2", "Draft1", false, before, after, NoNames);
            JObj p = (JObj)draft.Get("parameters");
            Check(W(p.Get("faces")) == "[[0,20,15],[60,20,15]]", "drafted walls picked before the draft: " + W(p.Get("faces")));
            Near((double)p.Get("angle"), 3, "draft angle measured");
            Check(W(p.Get("neutral")) == "{\"origin\":[0,0,10],\"normal\":[0,0,1]}" && W(p.Get("pull")) == "[0,0,1]", "neutral plane and pull measured: " + W(p));
            Check(!p.Has("body"), "the only body needs no name");
            Check(W(FaceChanges.Draft("t2", "Draft1", false, before, after, new HashSet<string> { "Solid1" })).Contains("\"body\":\"Solid1\""), "named body kept");

            after.Faces[1] = Flat(new[] { 6.0, 2, 1 }, new[] { cos, 0, -sin });
            Check(Refusal(delegate { FaceChanges.Draft("t2", "D", false, before, after, NoNames); }).Contains("single neutral plane"), "walls that lean the same way in space refused");
            after.Faces[1] = Flat(new[] { 6.0, 2, 2 }, new[] { cos, 0, sin });
            Check(Refusal(delegate { FaceChanges.Draft("t2", "D", false, before, after, NoNames); }).Contains("single neutral plane"), "two neutral planes refused");
            after.Faces.Add(Flat(new[] { 6.0, 2, 1 }, new[] { cos, 0, -sin }));
            Check(Refusal(delegate { FaceChanges.Draft("t2", "D", false, before, after, NoNames); }).Contains("parting line"), "split walls refused");
            Check(Refusal(delegate { FaceChanges.Draft("t2", "D", false, before, before, NoNames); }).Contains("no face"), "a draft that changes nothing refused");

            SolidState round = Block("Solid1", 0, 0, 0, 6, 4, 3), cone = Block("Solid1", 0, 0, 0, 6, 4, 3);
            round.Faces.Add(Round(new[] { 3.0, 2, 0 }, new[] { 0.0, 0, 1 }, 1));
            cone.Faces.Add(new FaceRecord { Kind = "cone", Point = new[] { 3.0, 2, 0 }, On = new[] { 4.0, 2, 0 }, Direction = new[] { 0.0, 0, 1 }, Radius = 1, Second = 0.05, Body = "Solid1" });
            Check(Refusal(delegate { FaceChanges.Draft("t2", "D", false, round, cone, NoNames); }).Contains("cylinder"), "round wall refused by name");
        }

        // Blocks of one part together.
        private static SolidState Part(params SolidState[] blocks)
        {
            var part = new SolidState();
            foreach (SolidState block in blocks)
            {
                part.Bodies.AddRange(block.Bodies);
                part.Faces.AddRange(block.Faces);
                part.Volume += block.Volume;
                foreach (KeyValuePair<string, double> volume in block.Volumes) part.Volumes[volume.Key] = volume.Value;
            }
            return part;
        }

        // The eight corners of a block on its faces, and all of it moved: (x, y, z) to (shift - y, shift + x, z) when turned.
        private static SolidState Cornered(SolidState block, double[] low, double[] high, bool turned, double shift)
        {
            Func<double[], double[]> turn = delegate(double[] v) { return turned ? new[] { -v[1], v[0], v[2] } : v; };
            foreach (FaceRecord face in block.Faces)
            {
                foreach (double x in new[] { low[0], high[0] })
                    foreach (double y in new[] { low[1], high[1] })
                        foreach (double z in new[] { low[2], high[2] })
                        {
                            double[] corner = { x, y, z };
                            if (Math.Abs(Geo.Dot(new[] { x - face.Point[0], y - face.Point[1], z - face.Point[2] }, face.Direction)) > 1e-9) continue;
                            corner = turn(corner);
                            face.Corners.Add(new[] { corner[0] + shift, corner[1] + shift, corner[2] });
                        }
                double[] at = turn(face.Point);
                face.Point = face.On = new[] { at[0] + shift, at[1] + shift, at[2] };
                face.Direction = turn(face.Direction);
            }
            return block;
        }

        private static void BodyChangeTests()
        {
            var names = new HashSet<string> { "Solid1", "Solid2", "Srf1" };
            int next = 0;
            Func<string> id = delegate { return "t" + (++next); };
            string other;
            SolidState whole = Block("Solid1", 0, 0, 0, 6, 4, 3), beside = Block("Solid2", 8, 0, 0, 9, 1, 1);
            SolidState halves = Part(Block("Solid1", 0, 0, 0, 2, 4, 3), Block("Solid3", 2, 0, 0, 6, 4, 3), beside);
            double[] at = { 2, 0, 0 }, x = { 1, 0, 0 };
            JObj split = BodyChanges.Split("t5", "Split1", false, Part(whole, beside), halves, names, at, x, null, null, out other);
            Check(other == "Solid3" && W(split) == "{\"id\":\"t5\",\"name\":\"Split1\",\"kind\":\"split\",\"suppressed\":false,\"body\":\"Solid1\",\"plane\":{\"origin\":[20,0,0],\"normal\":[1,0,0]},"
                + "\"keep_name_at\":[0,20,15],\"result_bodies\":[{\"name\":\"Solid1\"},{\"name\":\"Solid3\"}]}", "the piece that keeps the name is told by a point: " + W(split));
            Check(W(BodyChanges.Split("t5", "S", false, Part(whole, beside), halves, names, null, null, "Srf1", new[] { 2.0, 1, 1 }, out other))
                .Contains("\"tool\":{\"body\":\"Srf1\",\"point\":[20,10,10]},\"tool_sheet\":\"body\""), "split by a surface body");
            Check(Refusal(delegate { BodyChanges.Split("t", "S", false, Part(whole, beside), halves, new HashSet<string>(), at, x, null, null, out other); }).Contains("Solid1"), "unnamed solid refused by name");
            Check(Refusal(delegate { BodyChanges.Split("t", "S", false, whole, Part(Block("Solid1", 0, 0, 0, 2, 4, 3), Block("Solid3", 3, 0, 0, 6, 4, 3)), names, at, x, null, null, out other); }).Contains("add up"), "lost material refused");
            Check(Refusal(delegate { BodyChanges.Split("t", "S", false, whole, Part(Block("Solid3", 0, 0, 0, 2, 4, 3), Block("Solid4", 2, 0, 0, 6, 4, 3)), names, at, x, null, null, out other); }).Contains("more than two"), "two new names refused");

            List<JObj> trim = BodyChanges.Trim("Split2", false, Part(whole, beside), Part(Block("Solid1", 0, 0, 0, 2, 4, 3), beside), names, at, x, null, null, id);
            Check(trim.Count == 2 && W(trim[0]).Contains("\"keep_name_at\":[0,20,15]") && W(trim[0]).Contains("\"Split2 rest\"")
                && W(trim[1]).Contains("\"kind\":\"remove\"") && W(trim[1]).Contains("\"bodies\":[\"Split2 rest\"]"), "trim is a split and a remove");
            SolidState notched = Part(Block("Solid1", 0, 0, 0, 2, 4, 3), beside);
            notched.Faces.RemoveAt(3);
            notched.Faces.Add(Flat(new[] { 2.0, 9, 1 }, new[] { 1.0, 0, 0 }));
            Check(Refusal(delegate { BodyChanges.Trim("S", false, Part(whole, beside), notched, names, at, x, null, null, id); }).Contains("2 separate cuts"), "a trim that may cut off two lumps refused");
            Check(Refusal(delegate { BodyChanges.Trim("S", false, whole, Block("Solid1", 0, 0, 0, 7, 4, 3), names, at, x, null, null, id); }).Contains("cut down"), "a solid that grows is no trim");

            SolidState cut = Block("Solid1", 0, 0, 0, 6, 4, 3), top = Block("Solid1", 0, 0, 0, 6, 4, 3);
            cut.Faces.RemoveAt(5);
            foreach (double middle in new[] { 1.0, 4 })
            {
                FaceRecord half = Flat(new[] { middle, 2, 3 }, new[] { 0.0, 0, 1 });
                half.Area = middle == 1 ? 8 : 16;
                cut.Faces.Add(half);
            }
            string body;
            Check(W(BodyChanges.SplitFaces(top, cut, out body)) == "[[30,20,30]]" && body == "Solid1", "only the face that comes apart is split");
            Check(Refusal(delegate { BodyChanges.SplitFaces(top, top, out body); }).Contains("no split face"), "nothing split refused");

            Check(W(BodyChanges.Combine("t", "Combine1", false, "Solid1", new[] { "Solid2" }, "join", false, Block("Solid1", 0, 0, 0, 7, 4, 3), names)).Contains("\"keep_tools\":false"), "combine of named solids");
            Check(Refusal(delegate { BodyChanges.Combine("t", "C", false, "Solid1", new[] { "Solid2" }, "join", true, whole, names); }).Contains("is gone"), "tools that should stay are checked");
            Check(Refusal(delegate { BodyChanges.Combine("t", "C", false, "Solid1", new[] { "Solid9" }, "join", false, whole, names); }).Contains("Solid9"), "unnamed tool refused by name");

            double[] low = { 0, 0, 0 }, high = { 6, 4, 3 };
            Func<bool, double, SolidState> placed = delegate(bool turned, double shift) { return Cornered(Block("Solid1", 0, 0, 0, 6, 4, 3), low, high, turned, shift); };
            List<JObj> move = BodyChanges.Move("Move1", false, Part(placed(false, 0), beside), Part(placed(false, 2), beside), names, id);
            Check(move.Count == 1 && W(move[0].Get("bodies")) == "[\"Solid1\"]" && W(move[0].Get("matrix")) == "[[1,0,0,20],[0,1,0,20],[0,0,1,0],[0,0,0,1]]", "a shift: " + W(move[0]));
            move = BodyChanges.Move("Move1", false, placed(false, 0), placed(true, 2), names, id);
            var matrix = (JArr)move[0].Get("matrix");
            Near((double)((JArr)matrix[0])[1], -1, "a quarter turn"); Near((double)((JArr)matrix[1])[0], 1, "a quarter turn");
            Near((double)((JArr)matrix[0])[3], 20, "the shift with the turn"); Near((double)((JArr)matrix[0])[0], 0, "a quarter turn");
            Check(Refusal(delegate { BodyChanges.Move("M", false, placed(false, 0), placed(false, 2), new HashSet<string>(), id); }).Contains("Solid1"), "unnamed moved solid refused");
            Check(Refusal(delegate { BodyChanges.Move("M", false, placed(false, 0), placed(false, 0), names, id); }).Contains("no solid moves"), "no motion refused");
            Check(Refusal(delegate { BodyChanges.Move("M", false, whole, Block("Solid1", 1, 0, 0, 7, 4, 3), names, id); }).Contains("no single motion"), "solids without corners refused");
        }

        private static void FaceEditTests()
        {
            Func<double, double, double, SolidState> block = delegate(double x, double y, double z) {
                return Cornered(Block("Solid1", 0, 0, 0, x, y, z), new double[3], new[] { x, y, z }, false, 0); };
            int next = 0;
            Func<string> id = delegate { return "t" + (++next); };
            Func<bool, SolidState, SolidState, List<JObj>> moved = delegate(bool replace, SolidState from, SolidState to) {
                return FaceChanges.Moved("MoveFaceFeature", replace, "Move1", false, from, to, NoNames, id); };

            List<JObj> steps = moved(false, block(6, 4, 3), block(7, 4, 3));
            Check(steps.Count == 1 && W(steps[0]) == "{\"id\":\"t1\",\"name\":\"Move1\",\"kind\":\"offset_faces\",\"suppressed\":false,\"distance_mm\":10,\"faces\":[[60,20,15]]}", "one wall moved out: " + W(steps[0]));
            steps = moved(false, block(6, 4, 3), block(7, 5, 3));
            Check(steps.Count == 2 && W(steps[1]).Contains("\"name\":\"Move1 2\"") && W(steps[1]).Contains("[[30,40,15]]"), "two walls, a step each");
            Check(Refusal(delegate { moved(false, Block("Solid1", 0, 0, 0, 6, 4, 3), Block("Solid1", 0, 0, 0, 7, 5, 3)); }).Contains("no point"), "a wall that can't be picked again refused");
            Check(W(FaceChanges.Moved("M", false, "Move1", false, block(6, 4, 3), block(7, 4, 3), new HashSet<string> { "Solid1" }, id)[0]).Contains("\"body\":\"Solid1\""), "named body kept");

            double sin = Math.Sin(Math.PI / 60), cos = Math.Cos(Math.PI / 60);
            SolidState tilted = block(6, 4, 3);
            tilted.Faces[1] = Flat(new[] { 6.0, 2, 1 }, new[] { cos, 0, sin });
            JObj tilt = moved(false, block(6, 4, 3), tilted)[0];
            Check((string)tilt.Get("kind") == "move_face" && W(tilt.Get("face")) == "[60,20,15]" && W(tilt.Get("axis")) == "[0,-1,0]" && W(tilt.Get("origin")) == "[60,0,10]", "tilted wall: " + W(tilt));
            Near((double)tilt.Get("angle_deg"), 3, "tilt angle");

            Func<double, double, double, SolidState> drilled = delegate(double x, double radius, double volume) {
                SolidState part = block(6, 4, 3);
                part.Faces.Add(Round(new[] { x, 2, 0 }, new[] { 0.0, 0, 1 }, radius));
                part.Volume = volume;
                return part; };
            Near((double)moved(false, drilled(3, 1, 60), drilled(3, 0.8, 65))[0].Get("distance_mm"), 2, "a smaller hole adds material");
            Near((double)moved(false, drilled(3, 1, 60), drilled(3, 1.2, 55))[0].Get("distance_mm"), -2, "a larger hole takes material");
            Check(W(moved(false, drilled(3, 1, 60), drilled(4, 1, 60))[0]).Contains("\"translate\":[10,0,0]"), "a hole shifted");
            Check(Refusal(delegate { moved(false, drilled(3, 1, 60), drilled(4, 0.9, 62)); }).Contains("changes its radius"), "a hole shifted and resized refused");
            SolidState row = drilled(3, 1, 60), rowAfter = drilled(4, 1, 60);
            row.Faces.Add(Round(new[] { 3.5, 2, 0 }, new[] { 0.0, 0, 1 }, 1));
            rowAfter.Faces.Add(row.Faces[7]);
            Check(Refusal(delegate { moved(false, row, rowAfter); }).Contains("passes another"), "a hole that passes its like refused");

            FaceRecord ledge = Flat(new[] { 5.0, 2, 2 }, new[] { 1.0, 0, 0 });
            foreach (double[] corner in new[] { new[] { 5.0, 1, 1 }, new[] { 5.0, 3, 1 }, new[] { 5.0, 3, 3 }, new[] { 5.0, 1, 3 } }) ledge.Corners.Add(corner);
            SolidState stepped = block(6, 4, 3);
            stepped.Faces.Add(ledge);
            steps = moved(true, stepped, block(8, 4, 3));
            Check(steps.Count == 2 && W(steps[0]).Contains("\"distance_mm\":20") && W(steps[1]).Contains("\"distance_mm\":30,\"faces\":[[50,20,20]]"), "two faces replaced by one plane");
            Check(Refusal(delegate { moved(false, stepped, block(8, 4, 3)); }).Contains("number of faces"), "faces that merge refused for a move");

            Func<double, double, SolidState> shelf = delegate(double low, double top) {
                SolidState part = block(6, 4, top);
                part.Faces.Add(Flat(new[] { 1.0, 1, low }, new[] { 0.0, 0, 1 }));
                return part; };
            Check(Refusal(delegate { moved(false, shelf(1, 3), shelf(1.2, 3.5)); }).Contains("which of the 2"), "two tops by two distances refused");
            Check(Refusal(delegate { moved(false, shelf(1, 3), shelf(3.5, 3)); }).Contains("passes another"), "a top that passes another refused");
            Check(Refusal(delegate { moved(false, block(6, 4, 3), block(6, 4, 3)); }).Contains("no face"), "nothing moved refused");

            SolidState hole = drilled(3, 1, 60);
            hole.Faces[5].Area -= 3;
            JObj deleted = FaceChanges.Deleted("DeleteFaceFeature", "t9", "Delete1", false, hole, block(6, 4, 3), NoNames);
            Check(W(deleted) == "{\"id\":\"t9\",\"name\":\"Delete1\",\"kind\":\"delete_faces\",\"suppressed\":false,\"faces\":[[30,20,0]],\"heal\":true}", "hole deleted: " + W(deleted));
            SolidState less = block(6, 4, 3);
            less.Faces[5].Area = 10;
            Check(Refusal(delegate { FaceChanges.Deleted("D", "t", "D", false, hole, less, NoNames); }).Contains("only some"), "part of a surface deleted refused");
            Check(Refusal(delegate { FaceChanges.Deleted("D", "t", "D", false, hole, tilted, NoNames); }).Contains("new surface"), "gap closed by a new surface refused");

            var names = new HashSet<string> { "Solid1" };
            JObj scale = BodyChanges.Scale("t9", "Scale1", false, block(6, 4, 3), block(12, 8, 6), names);
            Check(W(scale.Get("parameters")) == "{\"bodies\":[\"Solid1\"],\"factor\":2,\"origin\":[0,0,0]}", "scaled to twice the size: " + W(scale));
            Check(Refusal(delegate { BodyChanges.Scale("t", "S", false, block(6, 4, 3), block(12, 4, 3), names); }).Contains("not all scaled"), "stretched solid refused");
            Check(Refusal(delegate { BodyChanges.Scale("t", "S", false, block(6, 4, 3), block(12, 8, 6), NoNames); }).Contains("Solid1"), "unnamed scaled solid refused");
        }

        // A flat rectangle from a corner along two sides, as a surface body of its own.
        private static SheetRecord Sheet(string name, double[] p, double[] u, double[] v)
        {
            Func<double, double, double[]> at = delegate(double a, double b) {
                return new[] { p[0] + a * u[0] + b * v[0], p[1] + a * u[1] + b * v[1], p[2] + a * u[2] + b * v[2] }; };
            double[] normal = Geo.Cross(u, v);
            FaceRecord face = Flat(at(0.5, 0.5), normal);
            face.Body = name;
            face.Area = Math.Sqrt(Geo.Dot(normal, normal));
            var sheet = new SheetRecord { Name = name };
            sheet.Faces.Add(face);
            double[][] corners = { at(0, 0), at(1, 0), at(1, 1), at(0, 1) }, middles = { at(0.5, 0), at(1, 0.5), at(0.5, 1), at(0, 0.5) };
            for (int i = 0; i < 4; i++)
                sheet.Edges.Add(new SheetEdge { Curve = new PathCurve { Start = corners[i], End = corners[(i + 1) % 4] }, On = middles[i], Open = true });
            return sheet;
        }

        private static void SheetChangeTests()
        {
            var names = new HashSet<string> { "Srf1", "Srf2" };
            var ids = new List<string> { "l1", "l2" };
            Check(W(SurfaceCompatibility.Extrude("t2", "Extrusion1", false, "t1", ids, ModelBuilder.DistanceExtent(1, "symmetric"), 0))
                == "{\"id\":\"t2\",\"name\":\"Extrusion1\",\"kind\":\"surface_extrude\",\"suppressed\":false,\"sketch\":\"t1\",\"curves\":[\"l1\",\"l2\"],\"extent\":{\"type\":\"distance\",\"distance_mm\":10,\"direction\":\"symmetric\"}}", "surface extrusion");
            Check(Refusal(delegate { SurfaceCompatibility.Extrude("t", "E", false, "t1", ids, ModelBuilder.DistanceExtent(1, "positive"), 2); }).Contains("taper"), "surface with taper refused");
            Check(Refusal(delegate { SurfaceCompatibility.Extrude("t", "E", false, "t1", ids, ModelBuilder.ThroughAllExtent("positive"), 0); }).Contains("only distances"), "surface through all refused");
            JObj turned = SurfaceCompatibility.Revolve("t2", "Revolution1", false, "t1", ids, "l9", Math.PI);
            Check(W(turned).Contains("\"kind\":\"surface_revolve\"") && W(turned).Contains("\"entity\":\"l9\"") && W(turned).Contains("\"angle_deg\":180"), "surface revolution");
            Check(Refusal(delegate { SurfaceCompatibility.Revolve("t", "R", false, "t1", ids, "l1", Math.PI); }).Contains("axis"), "a turned axis refused");

            double[] zero = { 0, 0, 0 }, x3 = { 3, 0, 0 }, y3 = { 0, 3, 0 }, z2 = { 0, 0, 2 };
            SheetRecord floor = Sheet("Srf1", zero, new[] { 2.0, 0, 0 }, y3), wall = Sheet("Srf2", new[] { 2.0, 0, 0 }, y3, z2);
            List<PathCurve> loop = SheetChanges.PatchLoop(floor);
            JObj patch = SheetChanges.PatchOnEdges("t3", "Patch1", false, loop, new[] { floor }, names);
            Check(W(patch).Contains("\"body\":\"Srf1\"") && W(patch.Get("edges")) == "[[10,0,0],[20,15,0],[10,30,0],[0,15,0]]", "patch on the edges of a body: " + W(patch));
            Check(SheetChanges.PatchOnEdges("t3", "P", false, loop, new[] { floor }, NoNames) == null && SheetChanges.PatchOnEdges("t3", "P", false, loop, new[] { wall }, names) == null, "no named body has the edges");
            floor.Edges.RemoveAt(2);
            Check(Refusal(delegate { SheetChanges.PatchLoop(floor); }).Contains("closed loop"), "open outline refused");
            floor = Sheet("Srf1", zero, new[] { 2.0, 0, 0 }, y3);
            var ring = new PathCurve { Start = zero, End = zero, Center = zero, Normal = new[] { 0.0, 0, 1 }, Radius = 1, Sweep = 2 * Math.PI };
            Check(SheetChanges.Match(new[] { ring }, new[] { loop[0], ring })[0] == 1, "a circle finds itself");
            Func<double, PathCurve> half = delegate(double sweep) { return new PathCurve { Start = new[] { 1.0, 0, 0 }, End = new[] { -1.0, 0, 0 }, Center = zero, Normal = new[] { 0.0, 0, 1 }, Radius = 1, Sweep = sweep }; };
            Check(!SheetChanges.SameCurve(half(Math.PI), half(-Math.PI)) && SheetChanges.SameCurve(half(Math.PI), half(Math.PI)), "the two halves of a circle differ");

            SheetRecord both = Sheet("Srf1", zero, new[] { 2.0, 0, 0 }, y3), more = Sheet("Srf1", new[] { 2.0, 0, 0 }, y3, z2);
            both.Edges[1].Open = false;
            both.Faces.AddRange(more.Faces);
            more.Edges.RemoveAt(0);
            both.Edges.AddRange(more.Edges);
            JObj stitch = SheetChanges.Stitch("t4", "Stitch1", false, new[] { floor, wall }, new[] { both }, names);
            Check(W(stitch) == "{\"id\":\"t4\",\"name\":\"Stitch1\",\"kind\":\"surface_stitch\",\"suppressed\":false,\"bodies\":[\"Srf1\",\"Srf2\"],\"tolerance_mm\":0.001,\"body_name\":\"Srf1\"}", "two surfaces stitched: " + W(stitch));
            SheetRecord off = Sheet("Srf2", new[] { 2.0, 0.01, 0 }, y3, z2);
            Check(Refusal(delegate { SheetChanges.Stitch("t", "S", false, new[] { floor, off }, new[] { both }, names); }).Contains("exactly"), "edges that a tolerance closes refused");
            Check(Refusal(delegate { SheetChanges.Stitch("t", "S", false, new[] { floor, wall }, new[] { both }, NoNames); }).Contains("Srf1"), "unnamed surface refused by name");
            List<string> used;
            Check(Refusal(delegate { SheetChanges.Sculpt("t", "S", false, new[] { floor, wall }, new[] { floor, wall }, names, out used); }).Contains("no new solid"), "sculpt without a new solid refused");

            SheetRecord wide = Sheet("Srf1", zero, x3, y3), cut = Sheet("Srf1", zero, new[] { 2.0, 0, 0 }, y3);
            JObj trim = SheetChanges.Trim("t5", "Trim1", false, new[] { wide, wall }, new[] { cut, wall }, names);
            Check(W(trim.Get("keep")) == "[[10,15,0],[10,15,0]]" && W(trim.Get("plane")) == "{\"origin\":[20,0,0],\"normal\":[1,0,0]}", "trimmed along a line: " + W(trim));
            Check(Refusal(delegate { SheetChanges.Trim("t", "T", false, new[] { wide }, new[] { cut }, NoNames); }).Contains("Srf1"), "unnamed trimmed surface refused");
            SheetRecord corner = Sheet("Srf1", new[] { 1.0, 1, 0 }, x3, y3);
            corner.Faces[0].Area = 4;
            Check(Refusal(delegate { SheetChanges.Trim("t", "T", false, new[] { wide }, new[] { corner }, names); }).Contains("not straight"), "a cut round a corner refused");

            JObj extend = SheetChanges.Extend("t6", "Extend1", false, new[] { cut, wall }, new[] { wide, wall }, names);
            Check(W(extend.Get("edges")) == "[[20,15,0]]" && W(extend).Contains("\"distance_mm\":10,\"neighbours\":true"), "one edge pushed out: " + W(extend));
            SheetRecord slanted = Sheet("Srf1", zero, x3, new[] { 1.0, 3, 0 }), longer = Sheet("Srf1", zero, x3, new[] { 2.0, 6, 0 });
            Check(Refusal(delegate { SheetChanges.Extend("t", "E", false, new[] { slanted }, new[] { longer }, names); }).Contains("straight out"), "an edge that slides sideways refused");
        }

        private static void ShellWallTests()
        {
            // A 0.2 cm shell of a block on Z = 0 with a 0.5 cm floor. Its finished floor is at 0.5 inside, or -0.5 outside.
            FaceRecord floor = Flat(new[] { 1.0, 1, 0 }, new[] { 0.0, 0, -1 });
            var inside = new List<FaceRecord> { Flat(new[] { 2.0, 1, 0.5 }, new[] { 0.0, 0, 1 }), Flat(new[] { 0.2, 1, 1 }, new[] { 1.0, 0, 0 }) };
            var outside = new List<FaceRecord> { Flat(new[] { 2.0, 1, -0.5 }, new[] { 0.0, 0, -1 }) };
            Func<double, FaceRecord, IList<KeyValuePair<double, List<FaceRecord>>>> one = delegate(double size, FaceRecord face) {
                return new[] { new KeyValuePair<double, List<FaceRecord>>(size, new List<FaceRecord> { face }) }; };
            Func<string> id = delegate { return "t9"; };
            Check(SolidFeatureCompatibility.ShellWalls("Shell1", false, 0.2, 41219, new KeyValuePair<double, List<FaceRecord>>[0], inside, id).Count == 0, "one thickness needs no wall steps");
            string wall = W(SolidFeatureCompatibility.ShellWalls("Shell1", false, 0.2, 41217, one(0.5, floor), inside, id)[0]);
            Check(wall == "{\"id\":\"t9\",\"name\":\"Shell1 wall 1\",\"kind\":\"offset_faces\",\"suppressed\":false,\"distance_mm\":3,\"faces\":[[20,10,2]]}", "thicker floor inside: " + wall);
            wall = W(SolidFeatureCompatibility.ShellWalls("Shell1", false, 0.2, 41218, one(0.5, floor), outside, id)[0]);
            Check(wall.Contains("\"distance_mm\":3") && wall.Contains("[[10,10,-2]]"), "thicker floor outside: " + wall);
            Check(Refusal(delegate { SolidFeatureCompatibility.ShellWalls("S", false, 0.2, 41219, one(0.5, floor), inside, id); }).Contains("both sides"), "own thickness on both sides refused");
            Check(Refusal(delegate { SolidFeatureCompatibility.ShellWalls("S", false, 0.2, 41217, one(0.1, floor), inside, id); }).Contains("FaceSetItem"), "thinner wall refused");
            Check(Refusal(delegate { SolidFeatureCompatibility.ShellWalls("S", false, 0.2, 41217, one(0.6, floor), inside, id); }).Contains("no finished face"), "wall that the shell doesn't show refused");
            Check(Refusal(delegate { SolidFeatureCompatibility.ShellWalls("S", false, 0.2, 41217, one(0.5, Round(new[] { 0.0, 0, 0 }, new[] { 0.0, 0, 1 }, 1)), inside, id); }).Contains("cylinder"), "own thickness of a round face refused");
            inside.Add(Flat(new[] { 5.0, 1, 0.5 }, new[] { 0.0, 0, 1 }));
            Check(Refusal(delegate { SolidFeatureCompatibility.ShellWalls("S", false, 0.2, 41217, one(0.5, floor), inside, id); }).Contains("two finished faces"), "ambiguous wall refused");
        }

        private static void CoilOptionTests()
        {
            double[] origin = { 0, 0, 0 }, up = { 0, 0, 2 };
            CoilCompatibility.CheckAxialSection(new[] { 3.0, 0, 1 }, new[] { 0.0, 1, 0 }, origin, up);
            Check(Refusal(delegate { CoilCompatibility.CheckAxialSection(new[] { 3.0, 1, 1 }, new[] { 0.0, 1, 0 }, origin, up); }).Contains("AxisEntity"), "section plane beside the axis refused");
            Check(Refusal(delegate { CoilCompatibility.CheckAxialSection(origin, new[] { 0.0, 1, 0.1 }, origin, up); }).Contains("AxisEntity"), "leaning section refused");
            // A round section 2 cm out on +X, climbing 1 cm a turn; a quarter turn on, at 0.25 cm up.
            var round = new List<double[]> { new[] { 2.0, 0, 0, 0.25 } };
            double[] facing = { 0, 1, 0 };
            Check(CoilCompatibility.Hand(origin, up, facing, round, 1, new List<double[]> { new[] { 0.0, 2.25, 0.25 } }) == 1, "right-handed coil told by its face");
            Check(CoilCompatibility.Hand(origin, up, facing, round, 1, new List<double[]> { new[] { 0.0, -2.25, 0.25 } }) == -1, "left-handed coil told by its face");
            Check(CoilCompatibility.Hand(origin, new[] { 0.0, 0, -1 }, facing, round, 1, new List<double[]> { new[] { 0.0, 2.25, 3.25 } }) == 1, "the axis sense doesn't change the hand, nor do whole turns");
            Check(CoilCompatibility.Hand(origin, up, facing, round, 1, new List<double[]> { new[] { 2.25, 0, 1.0 }, new[] { -2.25, 0, 0.5 } }) == 0, "points at half turns don't tell");
            var square = new List<double[]> { new[] { 2.0, 0, 0, 2.2, 0, 0 }, new[] { 2.2, 0, 0, 2.2, 0, 0.2 }, new[] { 2.2, 0, 0.2, 2.0, 0, 0.2 }, new[] { 2.0, 0, 0.2, 2.0, 0, 0 } };
            Check(CoilCompatibility.Hand(origin, up, facing, square, 1, new List<double[]> { new[] { 0.0, 2.1, 0.25 } }) == 1, "square coil told by its lower side");
            foreach (int mode in new[] { 20744, 20745, 20746 })
            {
                double[] same = CoilCompatibility.Dimensions(mode, delegate(string key) { return key == "Pitch" ? 0.5 : key == "Height" ? 2 : 4; });
                Near(same[0], 0.5, "pitch of extent " + mode);
                Near(same[1], 4, "turns of extent " + mode);
            }
            Check(Refusal(delegate { CoilCompatibility.Dimensions(20747, delegate(string key) { return 1; }); }).Contains("climbs"), "spiral refused by name");
        }

        private static void SweepOptionTests()
        {
            Check(PathCompatibility.SweepMode("kPathSweepType") == "path", "path sweep");
            Check(PathCompatibility.SweepMode("kPathAndGuideRailSweepType") == "rail", "guide rail sweep");
            Check(PathCompatibility.SweepMode("kPathAndGuideSurfaceSweepType") == "surface", "guide surface sweep");
            Check(Refusal(delegate { PathCompatibility.SweepMode("kOtherSweepType"); }).Contains("kOtherSweepType"), "unknown sweep type named");
            Check(!PathCompatibility.HasAngle("TwistAngle", 0) && PathCompatibility.HasAngle("TwistAngle", -0.1), "a zero angle is none");
            Check(Refusal(delegate { PathCompatibility.HasAngle("TaperAngle", Double.NaN); }).Contains("TaperAngle"), "unreadable angle named");

            // Up is +Z, so right-handed takes +X to +Y.
            StraightSweep right = Upright(delegate(double[] p) { return new[] { -p[1], p[0], 5.0 }; });
            Near(PathCompatibility.TwistDegrees(right, Math.PI / 2), 90, "right-handed twist measured");
            StraightSweep left = Upright(delegate(double[] p) { return new[] { p[1], -p[0], 5.0 }; });
            Near(PathCompatibility.TwistDegrees(left, Math.PI / 2), -90, "left-handed twist measured");
            Check(Refusal(delegate { PathCompatibility.TwistDegrees(right, 1); }).Contains("TwistAngle"), "twist that the end doesn't show refused");
            StraightSweep half = Upright(delegate(double[] p) { return new[] { -p[0], -p[1], 5.0 }; });
            Check(Refusal(delegate { PathCompatibility.TwistDegrees(half, Math.PI); }).Contains("either way"), "half a turn has no readable sense");
            Check(Refusal(delegate { PathCompatibility.TwistDegrees(right, 9 * Math.PI); }).Contains("four turns"), "twist past four turns refused");
            right.Normal = new[] { 0.0, 1, 1 };
            Check(Refusal(delegate { PathCompatibility.TwistDegrees(right, Math.PI / 2); }).Contains("square"), "leaning profile refused");
            Near(PathCompatibility.TwistDegrees(UprightCircle(1), 1), 0, "a twist of a circle around the path changes nothing");

            Near(PathCompatibility.TaperEndScale(UprightCircle(1.5), Math.Atan(0.1)), 1.5, "outward taper as an end scale");
            Near(PathCompatibility.TaperEndScale(UprightCircle(0.5), Math.Atan(0.1)), 0.5, "inward taper as an end scale");
            Check(Refusal(delegate { PathCompatibility.TaperEndScale(UprightCircle(1.4), Math.Atan(0.1)); }).Contains("size"), "taper that the end doesn't show refused");
            Check(Refusal(delegate { PathCompatibility.TaperEndScale(left, 0.1); }).Contains("TaperAngle"), "taper of a rectangle refused");

            double[] railFrom = { 2, 0, 0 }, railTo = { 4, 0, 5 };
            StraightSweep even = Upright(delegate(double[] p) { return new[] { 2 * p[0], 2 * p[1], 5.0 }; });
            Check(PathCompatibility.RailFit(even, railFrom, railTo) == "scale", "rail that scales evenly");
            Check(PathCompatibility.RailFit(even, railTo, railFrom) == "scale", "a rail drawn from the far end is the same rail");
            StraightSweep oneWay = Upright(delegate(double[] p) { return new[] { 2 * p[0], p[1], 5.0 }; });
            Check(PathCompatibility.RailFit(oneWay, railFrom, railTo) == "stretch", "rail that scales one way");
            StraightSweep plain = Upright(delegate(double[] p) { return new[] { p[0], p[1], 5.0 }; });
            Check(Refusal(delegate { PathCompatibility.RailFit(plain, railFrom, railTo); }).Contains("ProfileScaling"), "rail without scaling refused");
            Check(PathCompatibility.RailFit(plain, railFrom, new[] { 2.0, 0, 5 }) == "scale", "a rail beside the path");
            Check(Refusal(delegate { PathCompatibility.RailFit(even, railFrom, new[] { 0.0, 4, 5 }); }).Contains("turns"), "turning rail refused");
            Check(Refusal(delegate { PathCompatibility.RailFit(even, railFrom, new[] { 4.0, 0, 4 }); }).Contains("path's end"), "short rail refused");
            string railed = W(PathCompatibility.Railed(new JObj(), "t4", "l1", "stretch"));
            Check(railed == "{\"rails\":[{\"sketch\":\"t4\",\"curves\":[\"l1\"]}],\"rail_fit\":\"stretch\"}", "rail fields");

            var level = new List<PathCurve> {
                new PathCurve { Start = new[] { 0.0, 0, 2 }, End = new[] { 3.0, 0, 2 } },
                new PathCurve { Start = new[] { 3.0, 0, 2 }, End = new[] { 4.0, 1, 2 }, Center = new[] { 3.0, 1, 2 },
                    Normal = new[] { 0.0, 0, -1 }, Radius = 1, Sweep = Math.PI / 2 } };
            PathCompatibility.FlatGuide(new[] { 9.0, 9, 0 }, new[] { 0.0, 0, 1 }, level);
            level.Add(new PathCurve { Start = new[] { 4.0, 1, 2 }, End = new[] { 4.0, 3, 2.5 } });
            Check(Refusal(delegate { PathCompatibility.FlatGuide(new[] { 9.0, 9, 0 }, new[] { 0.0, 0, 1 }, level); }).Contains("height"), "climbing path beside a flat guide refused");

            var ring = new SketchBuilder("t5", "Ring", false);
            double[] middle = { 1, 2, 3 };
            Check(PathCompatibility.AddCurve(ring, new PathCurve { Start = middle, End = middle, Center = middle,
                Normal = new[] { 0.0, 1, 0 }, Radius = 2, Sweep = 2 * Math.PI }) == "c1", "round edge as a path");
            Check(W(ring.Build()).Contains("\"radius_mm\":20"), "round edge radius in mm");
        }

        private static Region Rectangle(double x, double y, double width, double height, string prefix)
        {
            Region r = new Region();
            Loop loop = new Loop(true);
            double[][] points = { new[] {x,y}, new[] {x+width,y},
                new[] {x+width,y+height}, new[] {x,y+height} };
            for (int i=0; i<4; i++)
            {
                string id = prefix+i;
                loop.Curves.Add(id);
                loop.Boundary.Add(new[] { points[i][0], points[i][1], points[(i+1)%4][0], points[(i+1)%4][1] });
                loop.Pieces.Add(new BoundaryPiece { Parent = id, Min = 0, Max = 1,
                    Start = points[i], End = points[(i+1)%4] });
            }
            r.Loops.Add(loop);
            return r;
        }

        private static void ConnectivityTests()
        {
            Check(ModelBuilder.CheckedExtrudeOperation("new", new[] { Rectangle(-20,-15,40,30,"outer"), Rectangle(-5,-5,10,10,"inner") }) == "new", "X02c nested filled profiles");
            Region disk = new Region();
            Loop diskLoop = new Loop(true);
            ModelBuilder.AddArcBoundary(diskLoop,0,0,5,0,2*Math.PI);
            disk.Loops.Add(diskLoop);
            Check(ModelBuilder.CheckedExtrudeOperation("new", new[] { Rectangle(-20,-15,40,30,"box"), disk }) == "new", "X02c circle nested inside rectangle");
            foreach (string selection in new[] { "X03b", "X03c" })
                Check(ModelBuilder.CheckedExtrudeOperation("new", new[] { Rectangle(0,0,30,20,"first"), Rectangle(20,10,30,20,"second") }) == "new", selection + " overlapping rectangles");
            Check(ModelBuilder.CheckedExtrudeOperation("new", new[] { Rectangle(0,0,2,2,"long"), Rectangle(2,0.5,1,1,"split") }) == "new", "partial shared edge with different curve ids");
            var styleFields = new Dictionary<string, object> {
                { "BendReliefShape", "kRoundBendReliefShape" },
                { "BendReliefWidth", "width_expression" }, { "BendReliefDepth", "depth_expression" }
            };
            Func<string, object> styleRelief = delegate(string field) { return styleFields[field]; };
            Func<object, double> reliefCm = delegate(object value) {
                if ((string)value == "width_expression") return 0.1;
                if ((string)value == "depth_expression") return 0.2;
                throw new InvalidOperationException("unresolved relief expression");
            };
            Func<string, object> unusedBend = delegate(string field) { throw new InvalidOperationException("unexpected bend read"); };
            JObj inheritedRelief = FlangeCompatibility.ResolveRelief("kDefaultBendReliefShape", unusedBend, styleRelief, reliefCm);
            Check((string)inheritedRelief.Get("bend_relief_shape") == "obround", "style shape resolved");
            Near((double)inheritedRelief.Get("relief_width"), 1, "style expression width converted cm to mm");
            Near((double)inheritedRelief.Get("relief_depth"), 2, "style expression depth converted cm to mm");
            Func<string, string, object> evaluated = delegate(string text, string unit) {
                if (text == "2") return unit == "cm" ? 2.0 : 0.2; // Inventor gives cm, and reads a bare number in the unit passed in.
                if (text == "nothing") return Double.NaN;
                return 0.2;
            };
            Check(FlangeCompatibility.ExpressionLengthMm("the size", "2 mm", evaluated) == 2, "a length with its unit is read in mm");
            foreach (string bare in new[] { "2", "nothing" })
            {
                string size = bare;
                string why = Refusal(delegate { FlangeCompatibility.ExpressionLengthMm("the size", size, evaluated); });
                Check(why != null && why.StartsWith("the size \"" + size + "\""), "a size that is no certain length is refused: " + size);
            }
            // The relief kept with a refused contour flange: the same rule, where a replayed flange takes centimeters.
            Func<bool, string, JObj> contourRelief = delegate(bool needsUnit, string size) {
                return FlangeCompatibility.ResolveRelief("kStraightBendReliefShape", delegate(string field) { return size; },
                    delegate(string field) { return "2 mm"; },
                    delegate(object value) { return FlangeCompatibility.ReliefExpressionCm((string)value, needsUnit, evaluated); });
            };
            Near((double)contourRelief(true, "2 mm").Get("relief_width"), 2, "a kept relief size with its unit");
            Near((double)contourRelief(true, "Default").Get("relief_depth"), 2, "a kept relief size from the style");
            Check(Refusal(delegate { contourRelief(true, "2"); }) == "the relief size \"2\" doesn't state its unit", "a kept relief size without a unit is not guessed");
            Near((double)contourRelief(false, "2").Get("relief_width"), 20, "a replayed flange reads a bare number as before");
            Check((string)FlangeCompatibility.ResolveRelief("27907", unusedBend, styleRelief, reliefCm).Get("bend_relief_shape") == "obround", "numeric default shape");
            JObj explicitRelief = FlangeCompatibility.ResolveRelief("kStraightBendReliefShape",
                delegate(string field) { return field == "BendReliefWidth" ? "Default" : "depth_expression"; }, styleRelief, reliefCm);
            Near((double)explicitRelief.Get("relief_width"), 1, "explicit shape inherits width independently");
            JObj defaultDepth = FlangeCompatibility.ResolveRelief("kStraightBendReliefShape",
                delegate(string field) { return field == "BendReliefDepth" ? "Default" : "width_expression"; }, styleRelief, reliefCm);
            Near((double)defaultDepth.Get("relief_depth"), 2, "explicit shape inherits depth independently");
            Check(Refusal(delegate { FlangeCompatibility.ResolveRelief("kDefaultBendReliefShape", unusedBend,
                delegate(string field) { throw new InvalidOperationException("missing active style"); }, reliefCm); }).Contains("missing active style"), "missing style refuses");
            Check(Refusal(delegate { FlangeCompatibility.ResolveRelief("kStraightBendReliefShape",
                delegate(string field) { return "unknown"; }, styleRelief, reliefCm); }).Contains("unresolved"), "unresolved expression refuses");
            FlangeCompatibility.RequireDefaultCorner("kDefaultCornerReliefShape");
            Check(Refusal(delegate { FlangeCompatibility.RequireDefaultCorner("kRoundCornerReliefShape"); }).Contains("kRoundCornerReliefShape"), "corner relief refused by name");
            Check((string)ModelBuilder.FlangeRelief("kStraightBendReliefShape",0.1,0.2).Get("bend_relief_shape") == "rectangular", "straight relief shape");
            Near((double)ModelBuilder.FlangeRelief("kStraightBendReliefShape",0.1,0.2).Get("relief_depth"),2,"relief depth mm");
            Check((string)ModelBuilder.FlangeRelief("kRoundBendReliefShape",0.1,0.2).Get("bend_relief_shape") == "obround", "round relief");
            Check(Refusal(delegate { ModelBuilder.FlangeRelief("kRoundBendReliefShape",1,0.1); }).Contains("relief"), "short obround refused");
            Region a = Rectangle(0,0,1,1,"a");
            Region b = Rectangle(3,0,1,1,"b");
            Check(ModelBuilder.CheckedExtrudeOperation("new", new[] {a}) == "new", "one region new body passes");
            Check(Refusal(delegate { ModelBuilder.CheckedExtrudeOperation("new", new[] {a,b}); }).Contains("MultiRegionNewBody"),
                "X01 new-body extrude of two disjoint regions refused by name");
            Check(ModelBuilder.CheckedExtrudeOperation("join", new[] {a,b}) == "join", "disjoint join regions stay in one extrude");
            Check(ModelBuilder.CheckedExtrudeOperation("cut", new[] {a,b}) == "cut", "disjoint cut regions retained");
            Check(ModelBuilder.CheckedExtrudeOperation("intersect", new[] {a,b}) == "intersect", "disjoint intersect regions retained");
            string multiCut = W(ModelBuilder.Extrude("mc", "Selected regions", false, "s", new[] {a,b},
                ModelBuilder.CheckedExtrudeOperation("cut", new[] {a,b}), ModelBuilder.DistanceExtent(1, "positive"), 0));
            Check(multiCut.Contains("a0") && multiCut.Contains("b0") && multiCut.Contains("cut"),
                "multi-region cut retains both selections and operation");
            string multi = W(ModelBuilder.Extrude("e", "Multi", false, "s", new[] {a,b}, "new", ModelBuilder.DistanceExtent(1, "positive"), 0));
            Check(multi.Contains("a0") && multi.Contains("b0"), "both disconnected loop selections serialized");
            Check(W(ModelBuilder.ToFaceExtent(new[] {1.0,2.0,3.0}, true, "negative")).Contains("\"extend_to_face\":true"), "To face extension retained");
            try { ModelBuilder.ToFaceExtent(new[] {Double.NaN,0.0,0.0}, false, "positive"); Check(false, "invalid To point"); }
            catch (InvalidOperationException ex) { Check(ex.Message.Contains("kToExtent"), "invalid To target named"); }
            var picked = new[] { new Region { Point = new[] { 0.5, 0.25 } }, new Region { Point = new[] { 0.5, 0.75 } } };
            Check(ModelBuilder.CheckedExtrudeOperation("new", picked) == "new", "point-picked crossed cells are not falsely disconnected");
            Check(ModelBuilder.CheckedExtrudeOperation("new", new[] { a, picked[0] }) == "new", "mixed loop and point selection defers disconnection");
            Region edge = Rectangle(1,0,1,1,"edge");
            Check(ModelBuilder.CheckedExtrudeOperation("new", new[] {a,edge}) == "new", "rectangles sharing edge");
            Region corner = Rectangle(1,1,1,1,"corner");
            Check(Refusal(delegate { ModelBuilder.CheckedExtrudeOperation("new", new[] {a,corner}); }).Contains("MultiRegionNewBody"), "point-only contact refused");
            // Opposite cells of a rectangle crossed by its diagonals share the center.
            Region lower = new Region(), upper = new Region();
            Loop l = new Loop(true), u = new Loop(true);
            l.Curves.AddRange(new[] {"bottom","diag1-low","diag2-low"});
            u.Curves.AddRange(new[] {"top","diag1-high","diag2-high"});
            l.Pieces.Add(new BoundaryPiece { Parent="diag1", Min=0, Max=0.5,
                Start=new[] {0.0,0.0}, End=new[] {1.0,1.0} });
            u.Pieces.Add(new BoundaryPiece { Parent="diag1", Min=0.5, Max=1,
                Start=new[] {1.0,1.0}, End=new[] {2.0,2.0} });
            l.Pieces.Add(new BoundaryPiece { Parent="diag2", Min=0, Max=0.5,
                Start=new[] {2.0,0.0}, End=new[] {1.0,1.0} });
            l.Pieces.Add(new BoundaryPiece { Parent="bottom", Min=0, Max=2,
                Start=new[] {0.0,0.0}, End=new[] {2.0,0.0} });
            u.Pieces.Add(new BoundaryPiece { Parent="diag2", Min=0.5, Max=1,
                Start=new[] {1.0,1.0}, End=new[] {0.0,2.0} });
            u.Pieces.Add(new BoundaryPiece { Parent="top", Min=0, Max=2,
                Start=new[] {0.0,2.0}, End=new[] {2.0,2.0} });
            lower.Loops.Add(l); upper.Loops.Add(u);
            Check(Refusal(delegate { ModelBuilder.CheckedExtrudeOperation("new", new[] {lower,upper}); }).Contains("MultiRegionNewBody"), "opposite crossed cells share only a vertex");
            Check(ModelBuilder.CheckedExtrudeOperation("new", new[] {a,edge,Rectangle(2,0,1,1,"third")}) == "new", "transitive graph connectivity");
            // Overlap of trimmed ranges connects even without common endpoints.
            u.Pieces[0].Min = 0.25;
            u.Pieces[0].Start = new[] {0.5,0.5};
            Check(ModelBuilder.CheckedExtrudeOperation("new", new[] {lower,upper}) == "new", "overlapping parent ranges");
            // Isolate the interval test from the triangles' other shared center.
            l.Pieces.RemoveRange(1,2);
            u.Pieces.RemoveRange(1,2);
            u.Pieces[0].Min = 0.75;
            u.Pieces[0].Start = new[] {1.5,1.5};
            bool refused = false;
            try { ModelBuilder.CheckedExtrudeOperation("new", new[] {lower,upper}); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "disjoint trims of same parent refused");
            // Nested: a ring region and the island inside it share the island's curves.
            Region ring = Rectangle(0,0,5,5,"ring");
            Region island = Rectangle(2,2,1,1,"island");
            Loop hole = new Loop(false);
            hole.Curves.AddRange(island.Loops[0].Curves);
            hole.Pieces.AddRange(island.Loops[0].Pieces);
            ring.Loops.Add(hole);
            Check(ModelBuilder.CheckedExtrudeOperation("new", new[] {ring,island}) == "new", "ring and its island form one lump");
            // Two far-apart groups, each connected internally, are still two lumps.
            Region far = Rectangle(10,0,1,1,"far");
            Check(Refusal(delegate { ModelBuilder.CheckedExtrudeOperation("new", new[] {a,edge,far}); }).Contains("MultiRegionNewBody"),
                "a disconnected third region refused by name");
            Check(Refusal(delegate { ModelBuilder.CheckedExtrudeOperation("new", new[] {a,far}); }).Contains("MultiRegionNewBody"),
                "separate squares refused by name");
            Check(ModelBuilder.CheckedExtrudeOperation("join", new[] {a,far}) == "join", "disconnected join regions not refused");
        }

        private static void UnitTests()
        {
            Near(Units.CmToMm(2.5), 25, "cm to mm");
            Near(Units.RadToDeg(Math.PI), 180, "rad to deg");
            Near(Units.Cm3ToMm3(1.2), 1200, "cm3 to mm3");
            Near(Units.Cm2ToMm2(3), 300, "cm2 to mm2");
            Near(Units.Clean(1.0000000000000002), 1, "noise");
            Check(W(Units.Point2Mm(1, 2.5)) == "[10,25]", "point2 " + W(Units.Point2Mm(1, 2.5)));
            Check(W(Units.CmToMm(-0.0)) == "0", "negative zero");
        }

        private static void JsonTests()
        {
            JObj o = new JObj().Add("a", 1).Add("b", "x\"y\n").Add("c", new JArr(1.5, true, null)).Add("d", new JObj());
            Check(W(o) == "{\"a\":1,\"b\":\"x\\\"y\\n\",\"c\":[1.5,true,null],\"d\":{}}", "json " + W(o));
            bool threw = false;
            try { W(double.NaN); } catch (ArgumentException) { threw = true; }
            Check(threw, "NaN is refused");
            o.Add("a", 2);
            Check(W(o).StartsWith("{\"a\":2,"), "Add replaces and keeps the place");
            Check(W(new JArr()) == "[]", "empty array");
        }

        private static void GeometryTests()
        {
            double off;
            Check(Geo.ClassifyPlane(new double[] { 0, 0, 0 }, new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 }, out off) == "XY", "XY plane");
            Check(Geo.ClassifyPlane(new double[] { 0, 0, 5 }, new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 }, out off) == "XY" && off == 5, "XY offset");
            Check(Geo.ClassifyPlane(new double[] { 0, 7, 0 }, new double[] { 1, 0, 0 }, new double[] { 0, 0, -1 }, out off) == "XZ" && off == 7, "XZ offset");
            Check(Geo.ClassifyPlane(new double[] { 3, 0, 0 }, new double[] { 0, 1, 0 }, new double[] { 0, 0, 1 }, out off) == "YZ" && off == 3, "YZ offset");
            Check(Geo.ClassifyPlane(new double[] { 1, 0, 5 }, new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 }, out off) == null, "shifted in plane is not an origin plane");
            Check(Geo.ClassifyPlane(new double[] { 0, 0, 0 }, new double[] { 0, 1, 0 }, new double[] { 1, 0, 0 }, out off) == null, "swapped axes");
            Near(Geo.CcwSweepRad(0, 0, 1, 0, 0, 1), Math.PI / 2, "quarter turn");
            Near(Geo.CcwSweepRad(0, 0, 0, 1, 1, 0), 3 * Math.PI / 2, "three quarters");
            Check(!Geo.ArcEndsSwapped(0, 0, 1, 0, 0, 1, Math.PI / 2), "ccw arc keeps its ends");
            Check(Geo.ArcEndsSwapped(0, 0, 0, 1, 1, 0, Math.PI / 2), "cw arc swaps its ends");
        }

        public sealed class CurvePoint { public double X { get; set; } public double Y { get; set; } }
        public sealed class EllipseGeometry
        {
            public CurvePoint Center { get { return new CurvePoint(); } }
            public CurvePoint MajorAxis { get { return new CurvePoint { X = 1 }; } }
            public double MajorRadius { get { return 2; } }
            public double MinorRadius { get { return 1; } }
            public double StartAngle { get { return 0.3; } }
            public double SweepAngle { get { return -1.2; } }
        }
        public sealed class FullEllipseGeometry
        {
            public CurvePoint Center { get { return new CurvePoint(); } }
            public CurvePoint MajorAxisVector { get { return new CurvePoint { X = 2 }; } }
            public double MinorMajorRatio { get { return 0.5; } }
        }
        public sealed class SplineGeometry
        {
            public bool Periodic;
            public void GetBSplineInfo(out int order, out int poles, out int knots,
                out bool rational, out bool periodic, out bool closed)
            { order = 3; poles = 3; knots = 6; rational = false; periodic = Periodic; closed = false; }
            public void GetBSplineData(out double[] poles, out double[] knots, out double[] weights)
            { poles = new[] { 0.0, 0.0, 1.0, 2.0, 3.0, 0.0 }; knots = new[] { 0.0, 0.0, 0.0, 1.0, 1.0, 1.0 }; weights = new double[0]; }
        }
        public sealed class RationalSplineGeometry
        {
            public int Degree = 3;
            public bool Periodic, Unclamped, MissingWeights, Nonpositive;
            public bool Rational = true;
            public void GetBSplineInfo(out int order, out int poles, out int knots,
                out bool rational, out bool periodic, out bool closed)
            { order = Degree+1; poles = Degree == 2 ? 9 : Degree+1;
              knots = poles+order; rational = Rational; periodic = Periodic; closed = Degree == 2; }
            public void GetBSplineData(out double[] poles, out double[] knots, out double[] weights)
            {
                // Four exact quadratic quarter circles, including the repeated closing pole.
                poles = Degree == 2 ? new double[] { 1,0, 1,1, 0,1, -1,1, -1,0, -1,-1, 0,-1, 1,-1, 1,0 }
                    : new double[2*(Degree+1)];
                knots = Degree == 2 ? new double[] { 0,0,0, 0.25,0.25, 0.5,0.5, 0.75,0.75, 1,1,1 }
                    : new double[2*(Degree+1)];
                if (Degree != 2)
                    for (int i = 0; i <= Degree; i++)
                    { poles[2*i] = i; poles[2*i+1] = i%2; knots[Degree+1+i] = 1; }
                weights = new double[poles.Length/2];
                for (int i = 0; i < weights.Length; i++)
                    weights[i] = i%2 == 0 ? 1 : Degree == 2 ? Math.Sqrt(0.5) : 0.75;
                if (Unclamped) knots[0] = -1;
                if (Nonpositive) weights[1] = 0;
                if (MissingWeights) weights = new double[0];
            }
        }
        public sealed class ClosedSplineGeometry
        {
            public void GetBSplineInfo(out int order, out int poles, out int knots,
                out bool rational, out bool periodic, out bool closed)
            { order = 5; poles = 20; knots = 25; rational = false; periodic = false; closed = true; }
            public void GetBSplineData(out double[] poles, out double[] knots, out double[] weights)
            {
                poles = new double[40];
                // Synthetic clamped closed curve with the observed array structure.
                for (int i = 0; i < 19; i++)
                { poles[2*i] = i < 10 ? -2 : 2; poles[2*i+1] = i < 10 ? 0 : 1; }
                poles[38] = -2;
                knots = new double[25];
                for (int i = 5; i < 20; i++) knots[i] = (i-4)/16.0;
                for (int i = 20; i < 25; i++) knots[i] = 1;
                weights = new double[0];
            }
        }
        public sealed class CurveEntity
        {
            public bool Construction { get; set; }
            public object Geometry { get; set; }
        }
        private static void ExactSketchCurveTests()
        {
            foreach (string kind in new[] { "SketchEllipse", "SketchEllipticalArc", "SketchSpline",
                "SketchControlPointSpline", "SketchEquationCurve" })
            {
                var entity = new CurveEntity { Geometry = kind.Contains("Ellipse") || kind.Contains("Elliptical")
                    ? (kind == "SketchEllipse" ? (object)new FullEllipseGeometry() : new EllipseGeometry()) : new SplineGeometry() };
                JObj curve = SketchCurveCompatibility.Read(entity, kind);
                Check((int)curve.Get("degree") == 2, kind + " exact quadratic");
                var builder = new SketchBuilder("curve", kind, false);
                builder.AddSpline(curve);
                Check(builder.EntityCount == 1 && builder.Build().Has("splines"), kind + " retained");
                entity.Geometry = new SplineGeometry { Periodic = true };
                Check(Refusal(delegate { SketchCurveCompatibility.Read(entity, "SketchSpline"); }).Contains("periodic"),
                    kind + " periodic refusal");
            }
            // Synthetic profiles use the documented flat x,y layout, never part names.
            foreach (int code in new[] { 5254, 5255, 5256 })
            {
                object geometry = code == 5254 ? (object)new FullEllipseGeometry() :
                    code == 5255 ? (object)new EllipseGeometry() : new SplineGeometry();
                JObj forward = SketchCurveCompatibility.ReadProfile(geometry, code, false);
                JObj reverse = SketchCurveCompatibility.ReadProfile(geometry, code, true);
                JArr points = (JArr)forward.Get("points"), reversed = (JArr)reverse.Get("points");
                Check(W(points[0]) == W(reversed[reversed.Count-1]), "profile opposition " + code);
                var builder = new SketchBuilder("profile", "synthetic", false);
                Loop loop = new Loop(true);
                loop.Curves.Add(builder.AddSpline(reverse));
                if (code != 5254)
                {
                    JArr a = (JArr)reversed[0], b = (JArr)reversed[reversed.Count-1];
                    loop.Curves.Add(builder.AddLine((double)b[0]/10, (double)b[1]/10,
                        (double)a[0]/10, (double)a[1]/10, false));
                }
                Check(loop.Curves.Count == (code == 5254 ? 1 : 2), "closed exact profile " + code);
                Check(builder.Build().Has("splines"), "profile spline emitted " + code);
            }
            JObj closed = SketchCurveCompatibility.ReadProfile(new ClosedSplineGeometry(), 5256, true);
            Check((int)closed.Get("degree") == 4 && ((JArr)closed.Get("points")).Count == 20 &&
                ((JArr)closed.Get("knots")).Count == 25, "closed order-five flat-pole profile");
            var reuse = new SketchBuilder("reuse", "synthetic", false);
            JObj natural = SketchCurveCompatibility.ReadProfile(new ClosedSplineGeometry(), 5256, false);
            string original = reuse.AddSpline(natural);
            Check(reuse.AddProfileSpline(SketchCurveCompatibility.ReadProfile(new ClosedSplineGeometry(), 5256, false),
                closed) == original && reuse.EntityCount == 1, "profile reuses sketch curve");
            foreach (int code in new[] { 5249, 5257 })
                Check(Refusal(delegate { SketchCurveCompatibility.ReadProfile(null, code, false); }).Contains(
                    code == 5249 ? "kUnknownCurve2d" : "kPolylineCurve2d"), "named profile refusal");
            foreach (int degree in new[] { 2, 3, 9 })
            {
                var geometry = new RationalSplineGeometry { Degree = degree };
                double[] poles, knots, weights;
                geometry.GetBSplineData(out poles, out knots, out weights);
                JObj curve = SketchCurveCompatibility.Read(new CurveEntity { Geometry = geometry }, "SketchSpline");
                Check((int)curve.Get("degree") == degree, "rational degree preserved");
                JArr ks = (JArr)curve.Get("knots");
                Check(ks.Count == knots.Length, "rational knot count preserved");
                for (int i = 0; i < knots.Length; i++) Check((double)ks[i] == knots[i], "rational knot preserved");
                JArr ps = (JArr)curve.Get("points"), ws = (JArr)curve.Get("weights");
                Check(ps.Count == weights.Length, "rational pole count preserved");
                for (int i = 0; i < weights.Length; i++)
                {
                    Check((double)ws[i] == weights[i], "rational weight preserved");
                    Check(W(ps[i]) == W(Units.Point2Mm(poles[2*i], poles[2*i+1])), "rational pole preserved");
                }
                JObj reverse = SketchCurveCompatibility.ReadProfile(geometry, 5256, true);
                Check(W(((JArr)reverse.Get("weights"))[0]) == W(ws[ws.Count-1]), "rational profile weights reversed");
            }
            foreach (var geometry in new[] {
                new RationalSplineGeometry { Degree = 10 },
                new RationalSplineGeometry { Degree = 0 },
                new RationalSplineGeometry { Periodic = true },
                new RationalSplineGeometry { Unclamped = true },
                new RationalSplineGeometry { Nonpositive = true },
                new RationalSplineGeometry { MissingWeights = true },
                new RationalSplineGeometry { Rational = false } })
            {
                string refusal = Refusal(delegate {
                    SketchCurveCompatibility.Read(new CurveEntity { Geometry = geometry }, "SketchSpline"); });
                Check(refusal.Contains("not supported yet") && refusal.Contains("degree " + geometry.Degree) &&
                    refusal.Contains("weights"), "rational refusal names degree and weight state");
            }
        }

        private static void SketchTests()
        {
            Check(W(ModelBuilder.DirectedTwoSidesExtent(1, 2, "positive", "negative", false)) ==
                W(ModelBuilder.TwoSidesExtent(1, 2)), "two sides preserve distances");
            Check(W(ModelBuilder.DirectedTwoSidesExtent(1, 2, "positive", "negative", true)) ==
                W(ModelBuilder.TwoSidesExtent(2, 1)), "flipped normal swaps distances");
            bool invalidSides = false;
            try { ModelBuilder.DirectedTwoSidesExtent(1, 2, "positive", "positive", false); }
            catch (InvalidOperationException) { invalidSides = true; }
            Check(invalidSides, "same-direction extents are refused");
            Check(W(ModelBuilder.InventorTwoSidesExtent(1, 2, "negative", false)) ==
                W(ModelBuilder.TwoSidesExtent(2, 1)), "Inventor implicit opposite second side");
            Check(W(ModelBuilder.InventorTwoSidesExtent(1, 2, "negative", true)) ==
                W(ModelBuilder.TwoSidesExtent(1, 2)), "Inventor second side with flipped sketch");
            Check(W(ModelBuilder.ParallelPlaneExtent(2, -1)) ==
                W(ModelBuilder.DistanceExtent(3, "negative")), "from/to signed span");
            var tried = new List<string>();
            object recovered = ModelBuilder.ExtrusionProperty(delegate(string n) {
                tried.Add(n); if (n == "FromFace") return new object(); throw new Exception();
            }, "FromEntity", "FromFace", "FromPlane");
            Check(recovered != null && String.Join(",", tried) == "FromEntity,FromFace", "extrusion fallback order");
            bool missingExtent = false;
            try { ModelBuilder.ExtrusionProperty(delegate(string n) { return null; }, "ToEntity", "ToFace", "ToPlane"); }
            catch (InvalidOperationException ex) { missingExtent = ex.Message.Contains("ToEntity, ToFace, ToPlane"); }
            Check(missingExtent, "missing extrusion properties list every attempted name");
            SketchBuilder sb = new SketchBuilder("t1", "Sketch1", false);
            sb.Plane = ModelBuilder.Plane(new double[] { 0, 0, 0 }, new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 });
            string l1 = sb.AddLine(0, 0, 4, 0, false);
            string l2 = sb.AddLine(4, 0, 4, 3, true);
            string c1 = sb.AddCircle(1, 1, 0.5, false);
            string a1 = sb.AddArc(0, 0, 0, 1, 1, 0, 1, Math.PI / 2, false); // clockwise as drawn: ends swap
            sb.AddPoint(4, 3);   // used by a line: dropped
            sb.AddPoint(9, 9);   // free: kept
            Check(l1 == "l1" && l2 == "l2" && c1 == "c1" && a1 == "a1", "entity ids");
            Check(sb.Find(SketchBuilder.LineKey(4, 0, 0, 0)) == "l1", "a line is found with its ends reversed");
            Check(sb.Find(SketchBuilder.CircleKey(1, 1, 0.5)) == "c1", "circle key");
            Check(sb.Find(SketchBuilder.ArcKey(0, 0, 1, 1, 0, 0, 1)) == "a1", "arc key either way round");
            Check(sb.Find("L:none") == null, "unknown key");
            Check(SketchBuilder.LineKey(-0.5, 0, 1, 0) != SketchBuilder.LineKey(0.5, 0, 1, 0), "negative fractional coordinates keep their sign");
            Check(SketchBuilder.LineKey(0.000001, 0, 1, 0) != SketchBuilder.LineKey(0.000002, 0, 1, 0), "nearby curves do not share a rounded key");
            Check(SketchBuilder.CircleKey(-0.5, 0, 1) != SketchBuilder.CircleKey(0.5, 0, 1), "circle centers keep their sign");
            Check(SketchBuilder.CircleKey(-0.0, 0, 1) == SketchBuilder.CircleKey(0.0, 0, 1), "signed zero has one key");
            // Rectangle crossed by a line: pick both cells, strictly away from edges.
            Dictionary<string, double[]> edges = new Dictionary<string, double[]>();
            edges.Add("b", new double[] {0,0,4,0});
            edges.Add("r", new double[] {4,0,4,4});
            edges.Add("t", new double[] {4,4,0,4});
            edges.Add("l", new double[] {0,4,0,0});
            List<double[]> arrangement = new List<double[]>(edges.Values);
            arrangement.Add(new double[] {0,2,4,2});
            Region rectangle = new Region();
            Loop border = new Loop(true);
            border.Curves.AddRange(new string[] {"b","r","t","l"});
            rectangle.Loops.Add(border);
            IList<Region> cells = ModelBuilder.ExactLineRegions(new Region[] {rectangle}, arrangement, edges);
            Check(cells.Count == 2, "crossed rectangle has two exact cells");
            Check(ModelBuilder.SelectLineRegions(new[] {rectangle}, arrangement, edges, false)[0].Point != null,
                "whole parent curves still select crossed cells exactly");
            Check(ModelBuilder.SelectLineRegions(new[] {rectangle}, new List<double[]>(edges.Values), edges, false)[0].Point == null,
                "plain rectangle remains a loop");
            Region annulus = new Region();
            annulus.Loops.Add(border);
            Loop hole = new Loop(false);
            hole.Curves.Add("circle");
            annulus.Loops.Add(hole);
            Check(W(ModelBuilder.Profiles(new[] {annulus})).Contains("\"outer\":false,\"curves\":[\"circle\"]"), "inner circle hole retained");
            rectangle.SourceRegionCount = 2;
            bool collapsed = false;
            try { ModelBuilder.Profiles(new[] {rectangle}); }
            catch (InvalidOperationException ex) { collapsed = ex.Message.StartsWith("profile_region_selection_mismatch:"); }
            Check(collapsed, "collapsed regions refuse by name");
            rectangle.SourceRegionCount = 0;

            Near(cells[0].Point[0], 2, "cell interior x");
            Near(cells[0].Point[1], 1, "lower cell interior y");
            Near(cells[1].Point[1], 3, "upper cell interior y");
            Check(W(ModelBuilder.Profiles(cells)).Contains("\"point\":[20,10]"), "exact points serialized in mm");
            string json = W(sb.Build());
            Check(json.Contains("\"start\":[10,0]"), "swapped arc starts at the old end: " + json);
            Check(json.Contains("\"sweep_deg\":90"), "arc sweep");
            Check(json.Contains("\"points\":[{\"id\":\"p2\",\"position\":[90,90]}]"), "free point only: " + json);
            Check(json.Contains("\"standard\":\"XY\""), "standard plane");
            Check(json.Contains("\"end\":[40,30]"), "line end in mm");
        }

        private static void FeatureTests()
        {
            Region r = new Region();
            Loop outer = new Loop(true);
            outer.Curves.AddRange(new string[] { "l1", "l2" });
            r.Loops.Add(outer);
            List<Region> regions = new List<Region>();
            regions.Add(r);
            JObj ext = ModelBuilder.Extrude("t2", "Extrusion1", false, "t1", regions, "new", ModelBuilder.DistanceExtent(1.5, "positive"), 0);
            string j = W(ext);
            Check(j.Contains("\"distance_mm\":15") && j.Contains("\"direction\":\"positive\""), "extrude distance: " + j);
            Check(j.Contains("\"profiles\":[{\"loops\":[{\"outer\":true,\"curves\":[\"l1\",\"l2\"]}]}]"), "extrude profiles: " + j);
            Check(ModelBuilder.FlipDirection("positive") == "negative" && ModelBuilder.FlipDirection("symmetric") == "symmetric", "flip");

            bool threw = false;
            try { ModelBuilder.DistanceExtent(0, "positive"); } catch (InvalidOperationException) { threw = true; }
            Check(threw, "zero distance is refused");
            threw = false;
            try { ModelBuilder.Revolve("t3", "Rev", false, "t1", regions, "l1", 7.0, "new"); } catch (InvalidOperationException) { threw = true; }
            Check(threw, "a revolve over 360 degrees is refused");
            Check(W(ModelBuilder.Revolve("t3", "Rev", false, "t1", regions, "l1", Math.PI, "new")).Contains("\"angle_deg\":180"), "revolve angle");

            List<KeyValuePair<double, List<double[]>>> sets = new List<KeyValuePair<double, List<double[]>>>();
            List<double[]> pts = new List<double[]>();
            pts.Add(new double[] { 1, 2, 3 });
            sets.Add(new KeyValuePair<double, List<double[]>>(0.2, pts));
            string fj = W(ModelBuilder.Fillet("t4", "Fillet1", false, sets));
            Check(fj.Contains("\"radius_mm\":2") && fj.Contains("\"point\":[10,20,30]"), "fillet: " + fj);

            List<double[]> pos = new List<double[]>();
            pos.Add(new double[] { 1, 1, 0 });
            JObj hole = ModelBuilder.Hole("t5", "Hole1", false, "counterbore", pos, new double[] { 0, 0, -2 }, 0.5,
                new JObj().Add("type", "through_all"), 1.0, 0.3, 0, 0);
            string hj = W(hole);
            Check(hj.Contains("\"direction\":[0,0,-1]") && hj.Contains("\"counterbore_diameter_mm\":10") && hj.Contains("\"counterbore_depth_mm\":3"), "hole: " + hj);

            Check(ModelBuilder.UnsupportedReason("FaceFeature").Contains("unfold rule"), "sheet-metal failure identifies missing rule");
            Check(ModelBuilder.UnsupportedReason("ChamferFeature").Contains("distance-angle"), "chamfer failure identifies missing definition");
            string uj = W(ModelBuilder.Unsupported("t6", "Shell1", false, "ShellFeature", "not supported yet"));
            Check(uj.Contains("\"kind\":\"unsupported\"") && uj.Contains("\"fusion_type\":\"ShellFeature\""), "unsupported: " + uj);

            JArr bodies = new JArr();
            bodies.Add(ModelBuilder.Body("Body1", 12, 38, new double[] { 2, 1.5, 0.5 }));
            JObj root = ModelBuilder.Root("2016", "Part1", new JArr(), new JArr(), bodies, new string[] { "one warning" }, null);
            Check((bool)root.Get("require_complete_timeline"), "Inventor requires complete geometry emission");
            string rj = W(root);
            Check(rj.StartsWith("{\"schema\":\"dutchman-export.model/1\",\"source\":{\"app\":\"inventor\""), "root: " + rj);
            Check(rj.Contains("\"volume_mm3\":12000") && rj.Contains("\"area_mm2\":3800") && rj.Contains("\"center_of_mass_mm\":[20,15,5]"), "body in mm: " + rj);
            Check(!rj.Contains("work_geometry"), "no work geometry when none");
        }

        private static void DesignFileTests()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "dxi-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                string b = System.IO.Path.Combine(dir, "part");
                Check(DesignFiles.FreeDesignPath(b) == b + ".sc", "first design name");
                System.IO.File.WriteAllText(b + ".sc", "");
                Check(DesignFiles.FreeDesignPath(b) == b + " (2).sc", "an existing design is never replaced");
                Check(DesignFiles.FreeScriptPath(b + ".sc") == b + " (2).solidcraft.json", "the whole export takes the next free name");
                Check(DesignFiles.FreeScriptPath(b + " v1.2.SC") == b + " v1.2.solidcraft.json", "only the .sc ending is replaced");
                System.IO.File.WriteAllText(b + " (2).model.json", "");
                Check(DesignFiles.FreeScriptPath(b) == b + " (3).solidcraft.json", "an existing model file is never replaced");
                Check(DesignFiles.InstalledCli(new string[] { null, "", dir }) == null, "no installed SolidCraft");
                Check(DesignFiles.StartProblem(0) == null, "a SolidCraft that starts has no problem");
                Check(DesignFiles.StartProblem(-1073741511) == "SolidCraft did not start. It needs Windows 10 or newer.", "an older Windows is named");
                Check(DesignFiles.StartProblem(3).Contains("exit code 3"), "another start problem gives the code");
                string folder = System.IO.Path.Combine(dir, "SolidCraft");
                System.IO.Directory.CreateDirectory(folder);
                string cli = System.IO.Path.Combine(folder, "solidcraft-cli.exe");
                System.IO.File.WriteAllText(cli, "");
                Check(DesignFiles.InstalledCli(new string[] { null, dir }) == cli, "installed SolidCraft is found");
                Check(DesignFiles.InstalledClis(new string[] { dir, dir }).Count == 1, "one installed SolidCraft is listed once");
                Check(DesignFiles.ParseVersion("solidcraft-cli 0.66.0\n").Equals(new Version(0, 66, 0)), "a printed version is read");
                Check(DesignFiles.ParseVersion("") == null && DesignFiles.ParseVersion(null) == null, "no printed version");
                Check(DesignFiles.Newest(new Version[] { new Version(0, 49, 0), null, new Version(0, 66, 0), new Version(0, 9, 0) }) == 2, "the newest SolidCraft is used");
                Check(DesignFiles.Newest(new Version[] { null }) == -1, "no known version");
                Check(DesignFiles.VersionProblem(new Version(0, 49, 0)) == "SolidCraft 0.49.0 is too old for this exporter. Install SolidCraft 0.61 or newer and export again.", "an old SolidCraft is named");
                Check(DesignFiles.VersionProblem(new Version(0, 61, 0)) == null && DesignFiles.VersionProblem(null) == null, "a new enough SolidCraft has no problem");
            }
            finally { System.IO.Directory.Delete(dir, true); }
        }

        // Stand-ins with Inventor's documented member names; the code reads them late-bound.
        private sealed class FakeBendOptions
        {
            public object BendReliefShape { get; set; }
            public object BendReliefWidth { get; set; }
            public object BendReliefDepth { get; set; }
            public object MinimumRemnant { get; set; }
        }
        private sealed class FakeCornerOptions
        {
            public object CornerReliefShape { get; set; }
            public object CornerReliefSize { get; set; }
        }
        private sealed class FakeFlangeDefinition
        {
            public FakeBendOptions BendOptions { get; set; }
            public FakeCornerOptions CornerOptions { get; set; }
            public object FlangeAngle { get; set; }
        }
        private sealed class FakeContourFlangeDefinition
        {
            public FakeBendOptions BendOptions { get; set; }
            public FakeCornerOptions CornerOptions { get; set; }
            public object Path { get; set; }
        }
        private sealed class FakeSheetStyle
        {
            private object _width = "1 mm";
            public bool WidthFails;
            public object BendReliefShape { get; set; }
            public object BendReliefWidth
            {
                get { if (WidthFails) throw new InvalidOperationException("style width refused"); return _width; }
                set { _width = value; }
            }
            public object BendReliefDepth { get; set; }
            public object MinimumRemnant { get; set; }
            public object CornerReliefShape { get; set; }
            public object CornerReliefSize { get; set; }
        }
        private sealed class FakeSheet { public object ActiveSheetMetalStyle { get; set; } }

        private static JObj ReadStyleDefaults(object definition, Func<object> sheet)
        {
            SourceValues values = new SourceValues();
            Func<object, string> name = delegate(object value) {
                int number = (int)value;
                return number == 27905 ? "kStraightBendReliefShape" : number == 27906 ? "kRoundBendReliefShape"
                    : number == 27907 ? "kDefaultBendReliefShape" : number == 28417 ? "kRoundCornerReliefShape"
                    : number == 28422 ? "kDefaultCornerReliefShape" : number.ToString();
            };
            // Inventor's evaluator: database centimeters; the unit counts only for a bare number.
            Func<string, string, object> evaluate = delegate(string text, string unit) {
                if (text == "Thickness") return 0.2;
                string[] parts = text.Split(' ');
                double number;
                if (!Double.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out number))
                    throw new InvalidOperationException("bad expression " + text);
                return (parts.Length > 1 ? parts[1] : unit) == "mm" ? number / 10 : number;
            };
            string[] fields = { "corner_relief_shape", "CornerOptions.CornerReliefShape", "corner_relief_size", "CornerOptions.CornerReliefSize",
                "bend_relief_shape", "BendOptions.BendReliefShape", "relief_width", "BendOptions.BendReliefWidth",
                "relief_depth", "BendOptions.BendReliefDepth", "relief_remnant", "BendOptions.MinimumRemnant" };
            for (int i = 0; i < fields.Length; i += 2)
                FlangeCompatibility.ReadStyleDefault(values, fields[i], definition, fields[i + 1], sheet,
                    fields[i].EndsWith("shape") ? name : null, evaluate);
            return values.Build();
        }

        private static void StyleDefaultTests()
        {
            foreach (bool contour in new[] { false, true })
            {
                string at = contour ? "contour flange: " : "edge flange: ";
                FakeBendOptions bend = new FakeBendOptions();
                FakeCornerOptions corner = new FakeCornerOptions();
                object definition = contour ? (object)new FakeContourFlangeDefinition { BendOptions = bend, CornerOptions = corner }
                    : new FakeFlangeDefinition { BendOptions = bend, CornerOptions = corner };
                FakeSheetStyle style = new FakeSheetStyle { BendReliefShape = 27906, BendReliefDepth = "Thickness",
                    MinimumRemnant = "0.5 mm", CornerReliefShape = 28417, CornerReliefSize = "0.4 cm" };
                Func<object> sheet = delegate { return new FakeSheet { ActiveSheetMetalStyle = style }; };

                bend.BendReliefShape = 27905; corner.CornerReliefShape = 28417;
                bend.BendReliefWidth = 0.1; bend.BendReliefDepth = new object(); bend.MinimumRemnant = "2 mm"; corner.CornerReliefSize = 0.3;
                string nothing = W(new SourceValues().Build());
                Check(W(ReadStyleDefaults(definition, sheet)) == nothing, at + "explicit values add nothing");
                Check(W(ReadStyleDefaults(definition, delegate { throw new InvalidOperationException("must not read the style"); })) == nothing,
                    at + "explicit values never touch the style");
                corner.CornerReliefShape = null; bend.BendReliefShape = null;
                Check(W(ReadStyleDefaults(definition, sheet)) == nothing, at + "an unread setting is not taken for a default");

                bend.BendReliefShape = 27907; corner.CornerReliefShape = 28422;
                JObj shapes = ReadStyleDefaults(definition, sheet);
                Check((string)shapes.Get("bend_relief_shape_resolved") == "kRoundBendReliefShape", at + "default bend relief resolves");
                Check((string)shapes.Get("corner_relief_shape_resolved") == "kRoundCornerReliefShape", at + "default corner relief resolves");
                Check(!shapes.Has("relief_width_resolved") && !shapes.Has("relief_depth_resolved") && !shapes.Has("corner_relief_size_resolved"),
                    at + "an evaluated size needs no second field");
                Check(((JArr)shapes.Get("unread")).Count == 0 && !(bool)shapes.Get("replayable"), at + "resolved values never authorize replay");

                bend.BendReliefWidth = "Default"; bend.BendReliefDepth = "Default"; bend.MinimumRemnant = "Default"; corner.CornerReliefSize = "Default";
                JObj sizes = ReadStyleDefaults(definition, sheet);
                Near((double)sizes.Get("relief_width_resolved"), 1, at + "default width in mm");
                Near((double)sizes.Get("relief_depth_resolved"), 2, at + "default depth in mm");
                Near((double)sizes.Get("relief_remnant_resolved"), 0.5, at + "default remnant in mm");
                Near((double)sizes.Get("corner_relief_size_resolved"), 4, at + "default corner size in mm");

                style.WidthFails = true; style.BendReliefShape = 27907; style.CornerReliefShape = 28422;
                style.BendReliefDepth = "2"; style.MinimumRemnant = "Default";
                JObj partial = ReadStyleDefaults(definition, sheet);
                string unread = W(partial.Get("unread"));
                Check(((JArr)partial.Get("unread")).Count == 5, at + "each failure is listed once: " + unread);
                Check(unread.Contains("relief_width_resolved: style width refused"), at + "the style's own error is the reason");
                Check(unread.Contains("bend_relief_shape_resolved: the active sheet-metal style's BendReliefShape is itself a default"), at + "a style's default bend relief is named");
                Check(unread.Contains("corner_relief_shape_resolved: the active sheet-metal style's CornerReliefShape is itself a default"), at + "a style's default corner relief is named");
                Check(unread.Contains("relief_remnant_resolved: the active sheet-metal style's MinimumRemnant is itself a default"), at + "a style's default size is named");
                Check(unread.Contains("relief_depth_resolved") && unread.Contains("state its unit"), at + "a size without a unit is not guessed");
                Near((double)partial.Get("corner_relief_size_resolved"), 4, at + "one failure keeps the others");
                Check(!partial.Has("relief_width_resolved") && !partial.Has("relief_depth_resolved") && !partial.Has("bend_relief_shape_resolved"),
                    at + "a failed read writes no value");

                style = null;
                JObj none = ReadStyleDefaults(definition, sheet);
                Check(((JArr)none.Get("unread")).Count == 6 && W(none.Get("unread")).Contains("ActiveSheetMetalStyle is null"), at + "a missing style is named for every default");
            }
        }

        private static void ParameterTests()
        {
            string p = W(ModelBuilder.Parameter("L", "user", "40 mm", "mm", 4.0, ""));
            Check(p.Contains("\"quantity\":\"length\"") && p.Contains("\"value\":40"), "length parameter: " + p);
            string a = W(ModelBuilder.Parameter("A", "user", "90 deg", "deg", Math.PI / 2, ""));
            Check(a.Contains("\"quantity\":\"angle\"") && a.Contains("\"value\":90"), "angle parameter: " + a);
            string n = W(ModelBuilder.Parameter("N", "user", "4 ul", "ul", 4, "count"));
            Check(n.Contains("\"expression\":\"4\"") && n.Contains("\"unit\":\"\"") && n.Contains("\"comment\":\"count\""), "unitless parameter: " + n);
            Check(ModelBuilder.Quantity("in") == "length" && ModelBuilder.Quantity("") == "unitless", "quantity");
        }
    }
}
