using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Dutchman.Export;
using Dutchman.Export.Inv;

namespace Dutchman.Export.Tests
{
    public static partial class Program
    {
        private static DesignState Block(double volume = 6, string body = "Solid1", string[] afterMarker = null, bool dirty = false, double x = 0)
        {
            DesignState s = new DesignState();
            s.Add("feature count", 2);
            s.Add("feature order", new[] { "Extrusion1", "Fillet1" });
            s.Add("end-of-part position", afterMarker ?? new string[0]);
            s.Add("body 1: name", body);
            s.Add("body 1: volume", volume, StateRule.Relative, "cm^3");
            s.Add("body 1: center of mass", new[] { x, 1.0, 1.5 }, StateRule.Position, "cm");
            s.Add("Dirty flag", dirty, StateRule.Flag);
            return s;
        }

        private static void OneDifference(DesignState after, string expected, string what)
        {
            StateResult r = StateComparison.Compare(Block(), after);
            Check(!r.Unchanged && r.Differences.Count == 1 && W(r.Differences[0]) == expected, what + ": " + W(r.Differences));
        }

        private static void StateComparisonTests()
        {
            StateResult equal = StateComparison.Compare(Block(), Block());
            Check(equal.Unchanged && equal.Complete && equal.Compared == 7 && equal.Differences.Count == 0, "equal states are unchanged");
            Check(StateComparison.Compare(Block(), Block(6 * (1 + 9e-7), x: 9e-7)).Unchanged, "differences inside both tolerances are unchanged");
            OneDifference(Block(6.001), "{\"item\":\"body 1: volume\",\"before\":6,\"after\":6.001,\"unit\":\"cm^3\"}", "one volume differs");
            Check(!StateComparison.Compare(Block(), Block(6 * (1 + 2e-6))).Unchanged, "a volume outside 1e-6 relative differs");
            Check(!StateComparison.Compare(Block(), Block(x: 2e-6)).Unchanged, "a position outside 1e-6 cm differs");
            OneDifference(Block(body: "Solid2"), "{\"item\":\"body 1: name\",\"before\":\"Solid1\",\"after\":\"Solid2\"}", "renamed body");
            OneDifference(Block(afterMarker: new[] { "Fillet1" }),
                "{\"item\":\"end-of-part position\",\"before\":[],\"after\":[\"Fillet1\"]}", "moved end-of-part");
            OneDifference(Block(dirty: true), "{\"item\":\"Dirty flag\",\"before\":false,\"after\":true}", "Dirty flag set");

            StateResult already = StateComparison.Compare(Block(dirty: true), Block(dirty: true));
            Check(already.Unchanged && !already.Complete && W(already.NotChecked).Contains("already set"), "a flag set before the export shows nothing");
            Check(!StateComparison.Compare(new DesignState(), new DesignState()).Unchanged, "two empty readings prove nothing");

            DesignState b = Block(), a = Block();
            b.AddMissing("body 1: extra", "MassProperties is not available", true);
            a.AddMissing("body 1: extra", "MassProperties is not available", true);
            StateResult older = StateComparison.Compare(b, a);
            Check(older.Unchanged && !older.Complete && W(older.NotChecked).Contains("not available"), "a member an older release lacks is named");
            b = Block(); a = Block();
            b.AddMissing("body 1: extra", "E_FAIL", false);
            a.AddMissing("body 1: extra", "E_FAIL", false);
            Check(!StateComparison.Compare(b, a).Unchanged, "a failed read is not proof of an unchanged design");
            a = Block();
            a.Add("body 2: name", "Solid2");
            StateResult added = StateComparison.Compare(Block(), a);
            Check(!added.Unchanged && W(added.Differences).Contains("\"before_reason\":\"not in the design\""), "an added body differs");
            Check(!StateComparison.Compare(a, Block()).Unchanged, "a removed body differs");
            DesignState bad = new DesignState();
            bad.Add("v", double.NaN);
            Check(bad.Find("v").Reason != null, "a number that is not finite is a failed read");

            string report = W(StateComparison.Report("Part.ipt", "Inventor 2016", "build", null, equal, new[] { "note" }));
            Check(report.StartsWith("{\"design\":\"Part.ipt\",\"unchanged\":true,\"complete\":true,") && report.Contains("\"differences\":[]")
                && report.Contains("\"notes\":[\"note\"]"), "the report: " + report);
        }

        // Stand-ins with only the members the reader uses. Collections count from 1, as Inventor's do.
        public sealed class FakeList
        {
            private readonly object[] _items;
            public FakeList(params object[] items) { _items = items; }
            public int Count { get { return _items.Length; } }
            public object this[int i] { get { return _items[i - 1]; } }
        }
        public sealed class FakeNode { public string Name { get; set; } public bool Suppressed { get; set; } public int HealthStatus { get; set; } }
        public sealed class FakePoint { public double X { get; set; } public double Y { get; set; } public double Z { get; set; } }
        public sealed class FakeBox { public FakePoint MinPoint { get; set; } public FakePoint MaxPoint { get; set; } }
        public sealed class FakeEvaluator { public double Area { get { return 2; } } }
        public sealed class FakeFace { public FakeEvaluator Evaluator { get { return new FakeEvaluator(); } } }
        public sealed class FakeBody
        {
            public string Name { get; set; }
            public bool IsSolid { get { return true; } }
            public double AskedTolerance;
            public double Volume(double tolerance) { AskedTolerance = tolerance; return 6; }
            public FakeList Faces { get { return new FakeList(new FakeFace(), new FakeFace()); } }
            public FakeList Edges { get { return new FakeList(1, 2, 3); } }
            public FakeBox RangeBox { get { return new FakeBox { MinPoint = new FakePoint(), MaxPoint = new FakePoint { X = 1, Y = 2, Z = 3 } }; } }
        }
        public sealed class FakeMass
        {
            private readonly FakeDocument _document;
            public FakeMass(FakeDocument document) { _document = document; }
            public object Accuracy { get; set; }
            // Reading mass properties marks the document, as Inventor can.
            public FakePoint CenterOfMass { get { _document.Dirty = true; return new FakePoint { X = 0.5 }; } }
            public double Volume { get { return 6; } }
            public double Area { get { return 4; } }
        }
        public sealed class FakeMatrix { public double Cell(int r, int c) { return r == c ? 1 : c == 4 ? r : 0; } }
        public sealed class FakeOccurrence
        {
            public string Name { get; set; }
            public bool Suppressed { get; set; }
            public FakeMatrix Transformation { get { if (Suppressed) throw new COMException("unresolved"); return new FakeMatrix(); } }
            public FakeList SubOccurrences { get; set; }
        }
        public sealed class FakeDefinition
        {
            public FakeList Features { get; set; }
            public FakeList SurfaceBodies { get; set; }
            public FakeList Occurrences { get; set; }
            public FakeList Sketches { get { return new FakeList(new FakeNode { Name = "Sketch1", HealthStatus = 1 }); } }
            public FakeList Sketches3D { get { throw new COMException("Unknown name.", unchecked((int)0x80020006)); } }
            public FakeList WorkPlanes { get { return new FakeList(); } }
            public FakeList WorkAxes { get { return new FakeList(); } }
            public FakeList WorkPoints { get { return new FakeList(); } }
            public FakeMass MassProperties { get; set; }
        }
        public sealed class FakeDocument { public bool Dirty { get; set; } public FakeDefinition ComponentDefinition { get; set; } }

        private static StateDocument FakePart(params FakeBody[] bodies)
        {
            FakeDocument d = new FakeDocument();
            d.ComponentDefinition = new FakeDefinition {
                Features = new FakeList(new FakeNode { Name = "Extrusion1", HealthStatus = 1 }, new FakeNode { Name = "Fillet1", HealthStatus = 1 }),
                SurfaceBodies = new FakeList(bodies), MassProperties = new FakeMass(d) };
            return new StateDocument { Name = "P.ipt", Document = d };
        }

        private static void StateReaderTests()
        {
            StateReader reader = new StateReader("Inventor 2016", "very high", 99);
            FakeBody body = new FakeBody { Name = "Solid1" };
            StateDocument part = FakePart(body);
            FakeDocument document = (FakeDocument)part.Document;
            List<string> notes = new List<string>();
            StateDocument[] documents = new[] { part };
            DesignState before = reader.Before(documents, notes);
            Check(!document.Dirty && notes.Count == 1 && notes[0].Contains("cleared"), "a flag the reading set is cleared and noted");
            Check(body.AskedTolerance == 0.000001 && (string)document.ComponentDefinition.MassProperties.Accuracy == "very high", "one fixed accuracy");
            DesignState after = reader.After(documents);
            StateResult same = StateComparison.Compare(before, after);
            Check(same.Unchanged && same.NotChecked.Count == 1, "an untouched part is unchanged: " + W(same.Differences) + W(same.NotChecked));
            Check(W(same.NotChecked).Contains("Sketches3D is not available on Inventor 2016"), "a missing member names itself and the release");
            Check((double)before.Find("P.ipt: body 1: volume").Value == 6 && (double)before.Find("P.ipt: body 1: area").Value == 4
                && (int)before.Find("P.ipt: body 1: face count").Value == 2 && (int)before.Find("P.ipt: body 1: edge count").Value == 3
                && ((double[])before.Find("P.ipt: body 1: bounding box maximum").Value)[2] == 3
                && ((double[])before.Find("P.ipt: part: center of mass").Value)[0] == 0.5, "body values are read");

            // An export that leaves the marker before the last feature, suppresses one, and marks the document.
            document.Dirty = false;
            before = reader.Before(documents, notes);
            FakeNode last = (FakeNode)document.ComponentDefinition.Features[2];
            last.HealthStatus = 99;
            last.Suppressed = true;
            document.Dirty = true;
            string differences = W(StateComparison.Compare(before, reader.After(documents)).Differences);
            Check(differences.Contains("{\"item\":\"P.ipt: Dirty flag\",\"before\":false,\"after\":true}")
                && differences.Contains("{\"item\":\"P.ipt: end-of-part position: Features after it\",\"before\":[],\"after\":[\"Fillet1\"]}")
                && differences.Contains("{\"item\":\"P.ipt: feature Fillet1: suppressed\",\"before\":false,\"after\":true}"),
                "changes by the export are listed: " + differences);

            StateReading center = reader.After(new[] { FakePart(new FakeBody { Name = "A" }, new FakeBody { Name = "B" }) })
                .Find("P.ipt: body 2: center of mass");
            Check(center.MissingMember && center.Reason.Contains("MassProperties is not available on Inventor 2016")
                && center.Reason.Contains("the part's own center"), "no per-body center on an older release: " + center.Reason);

            StateReading marker = new StateReader("Inventor 2016", "very high", null).After(new[] { FakePart(body) })
                .Find("P.ipt: end-of-part position: Features after it");
            Check(marker.MissingMember && marker.Reason.Contains("kBeyondStopNodeHealth is not available on Inventor 2016"),
                "a release without the marker value says so");

            FakeDocument assembly = new FakeDocument();
            assembly.ComponentDefinition = new FakeDefinition { Features = new FakeList(), MassProperties = new FakeMass(assembly),
                Occurrences = new FakeList(
                    new FakeOccurrence { Name = "Sub:1", SubOccurrences = new FakeList(new FakeOccurrence { Name = "P:1", SubOccurrences = new FakeList() }) },
                    new FakeOccurrence { Name = "Gone:1", Suppressed = true }) };
            DesignState placed = reader.After(new[] { new StateDocument { Name = "A.iam", Document = assembly, IsAssembly = true } });
            double[] rows = (double[])placed.Find("A.iam: occurrence Sub:1/P:1: placement").Value;
            Check(rows.Length == 12 && rows[0] == 1 && rows[3] == 1 && rows[11] == 3, "a nested placement is read in rows");
            Check((bool)placed.Find("A.iam: occurrence Gone:1: suppressed").Value && placed.Find("A.iam: occurrence Gone:1: placement") == null,
                "a suppressed occurrence has no placement to read");
            Check((double)placed.Find("A.iam: assembly: volume").Value == 6, "assembly totals are read");
        }
    }
}
