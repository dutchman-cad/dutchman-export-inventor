using System;
using System.Collections.Generic;
using Dutchman.Export;

namespace Dutchman.Export.Tests
{
    /// <summary>
    /// Fillets and chamfers of a block of 40 x 30 x 20 mm (24000 mm3), in centimeters as Inventor gives them. The
    /// expected volumes are worked out by hand: a round of radius r takes (1 - pi/4) r^2 off for each mm of a square
    /// edge, and a chamfer half the product of its two distances.
    /// </summary>
    internal static class RoundTests
    {
        private const double Round = 1 - Math.PI / 4;
        private static readonly double[] Up = { 0, 0, 1 }, Front = { 0, -1, 0 }, Back = { 0, 1, 0 }, Left = { -1, 0, 0 };

        private static RoundEdge Edge(double[] start, double[] end, double[] n1, string f1, double[] n2, string f2, int pick)
        {
            return new RoundEdge
            {
                Start = start, End = end, Straight = true, Pick = pick, Normals = new[] { n1, n2 }, Faces = new object[] { f1, f2 },
                Point = new[] { (start[0] + end[0]) / 2, (start[1] + end[1]) / 2, (start[2] + end[2]) / 2 }
            };
        }

        private static RoundEdge TopFront(int pick) { return Edge(new[] { 0.0, 0, 2 }, new[] { 4.0, 0, 2 }, Up, "top", Front, "front", pick); }
        private static RoundEdge TopBack(int pick) { return Edge(new[] { 0.0, 3, 2 }, new[] { 4.0, 3, 2 }, Up, "top", Back, "back", pick); }
        private static RoundEdge TopLeft(int pick) { return Edge(new[] { 0.0, 0, 2 }, new[] { 0.0, 3, 2 }, Up, "top", Left, "left", pick); }
        private static RoundEdge FrontLeft(int pick) { return Edge(new[] { 0.0, 0, 0 }, new[] { 0.0, 0, 2 }, Front, "front", Left, "left", pick); }

        private static RoundSet Set(double radius, params RoundEdge[] edges)
        {
            var set = new RoundSet { Radius = radius, Connected = new List<RoundEdge>() };
            set.Edges.AddRange(edges);
            return set;
        }

        private static KeyValuePair<double, double> At(double position, double radius) { return new KeyValuePair<double, double>(position, radius); }
        private static Func<int?> Faces(int? count) { return delegate { return count; }; }

        private static Func<int?> NotAsked()
        {
            return delegate { throw new Exception("Inventor's history was moved without need"); };
        }

        private static string Refused(Action act)
        {
            try { act(); return "(not refused)"; }
            catch (InvalidOperationException ex) { return ex.Message; }
        }

        private static JObj Fillet(IList<RoundSet> sets)
        {
            var groups = new List<KeyValuePair<double, List<double[]>>>();
            foreach (RoundSet set in sets)
            {
                var points = new List<double[]>();
                foreach (RoundEdge edge in set.Edges) points.Add(edge.Point);
                groups.Add(new KeyValuePair<double, List<double[]>>(set.Radius, points));
            }
            return ModelBuilder.Fillet("f", "Fillet1", false, groups);
        }

        // The volume of the block after a fillet whose edges all run the 40 mm along x.
        private static double VolumeAlongX(JObj fillet)
        {
            double volume = 24000;
            foreach (object set in (JArr)fillet.Get("edge_sets"))
            {
                double radius = Convert.ToDouble(((JObj)set).Get("radius_mm"));
                foreach (object edge in (JArr)((JObj)set).Get("edges"))
                {
                    var stations = new List<double[]> { new[] { 0, radius } };
                    JArr mid = fillet.Get("mid") as JArr;
                    if (mid != null) foreach (object m in mid) stations.Add(new[] { Convert.ToDouble(((JArr)m)[0]), Convert.ToDouble(((JArr)m)[1]) });
                    stations.Add(new[] { 1, fillet.Has("radius2_mm") ? Convert.ToDouble(fillet.Get("radius2_mm")) : radius });
                    for (int i = 0; i + 1 < stations.Count; i++)
                    {
                        double a = stations[i][1], b = stations[i + 1][1];
                        volume -= Round * 40 * (stations[i + 1][0] - stations[i][0]) * (a * a + a * b + b * b) / 3;
                    }
                }
            }
            return volume;
        }

        // The distance from a point to the finished round on the top front edge, whose radius at x is given.
        private static Func<double[], double> TopFrontRound(Func<double, double> radiusAt)
        {
            return delegate(double[] p)
            {
                double r = radiusAt(p[0] / 4), y = p[1] - r, z = p[2] - (2 - r);
                return Math.Abs(Math.Sqrt(y * y + z * z) - r);
            };
        }

        public static void Run(Action<bool, string> check, Action<double, double, string> near)
        {
            Chains(check);
            Sets(check, near);
            ChangingRadius(check, near);
            Setbacks(check);
            Order(check);
            Chamfers(check, near);
        }

        private static void Chains(Action<bool, string> check)
        {
            RoundEdge more = Edge(new[] { 4.0, 0, 2 }, new[] { 5.0, 0, 2 }, Up, "top2", Front, "front2", 0);
            Func<RoundSet> picked = delegate { RoundSet set = Set(0.3, TopFront(0)); set.Connected.Add(TopFront(0)); set.Connected.Add(more); return set; };

            RoundSet one = picked();
            RoundPlan.TakeChains(new[] { one }, true, NotAsked(), null);
            check(one.Edges.Count == 2, "the automatic edge chain adds the edge that goes on smoothly, once");
            one = picked();
            RoundPlan.TakeChains(new[] { one }, false, NotAsked(), null);
            check(one.Edges.Count == 1, "without the automatic edge chain only the picked edge is rounded");
            one = picked();
            RoundPlan.TakeChains(new[] { one }, null, Faces(2), null);
            check(one.Edges.Count == 2, "an unread chain switch: two finished faces show that both edges were taken");
            one = picked();
            RoundPlan.TakeChains(new[] { one }, null, Faces(1), null);
            check(one.Edges.Count == 1, "an unread chain switch: one finished face shows that only the picked edge was taken");
            check(Refused(delegate { RoundPlan.TakeChains(new[] { picked() }, null, Faces(null), null); }).Contains("automatic edge chain"),
                "an unread chain switch without faces is refused by name");

            one = Set(0.3, TopFront(0));
            RoundPlan.TakeChains(new[] { one }, null, NotAsked(), null);
            check(one.Edges.Count == 1, "an edge that nothing continues needs no chain switch");
            one.Connected = null;
            RoundPlan.TakeChains(new[] { one }, true, Faces(1), null);
            check(one.Edges.Count == 1, "an unread chain: one finished face for one edge proves it whole");
            check(Refused(delegate { RoundPlan.TakeChains(new[] { one }, true, Faces(2), null); }).Contains("tangent chain"),
                "an unread chain with a face too many is refused");

            // An edge picked in another set keeps that set's radius.
            RoundSet other = Set(0.5, more);
            one = picked();
            RoundPlan.TakeChains(new[] { one, other }, true, NotAsked(), null);
            check(one.Edges.Count == 1 && other.Edges.Count == 1, "a chain takes no edge from another set");

            RoundSet corner = Set(0.3, TopFront(0), TopLeft(1), FrontLeft(2));
            check(RoundPlan.Corners(corner.Edges) == 1, "three edges of the block meet at one corner");
            RoundPlan.TakeChains(new[] { corner }, null, Faces(4), "all rounds");
            check(corner.Edges.Count == 3, "all rounds: three rounds and a corner account for four faces");
            check(Refused(delegate { RoundPlan.TakeChains(new[] { corner }, null, Faces(20), "all rounds"); }).Contains("all rounds"),
                "all rounds with 12 edges and 8 corners in the result, but 3 edges read, is refused");
        }

        private static void Sets(Action<bool, string> check, Action<double, double, string> near)
        {
            // 3 mm and 5 mm on the two long top edges: 24000 - (1 - pi/4)(9 + 25) 40 = 23708.1415.
            var sets = new[] { Set(0.3, TopFront(0)), Set(0.5, TopBack(0)) };
            List<List<RoundSet>> steps = RoundPlan.Steps(sets, delegate(string note) { check(false, "no note for independent edges: " + note); });
            check(steps.Count == 1 && steps[0].Count == 2, "several constant radii stay one step");
            JObj two = Fillet(steps[0]);
            check(Math.Abs(VolumeAlongX(two) - 23708.1415) < 1e-4, "two radii in one fillet: volume");
            check(RoundPlan.StepNames("Fillet1", 1)[0] == "Fillet1" && RoundPlan.StepNames("Fillet1", 2)[1] == "Fillet1_s2", "step names");

            // A face fillet between the top and the front, 4 mm: 24000 - (1 - pi/4) 16 40 = 23862.6548.
            var top = new List<List<RoundEdge>> { new List<RoundEdge> { TopFront(0), TopBack(1), TopLeft(2) } };
            List<RoundEdge> between = RoundPlan.Between(top, new List<object> { "front" });
            check(between.Count == 1 && between[0].Pick == 0, "a face fillet takes the edge between its two sets of faces");
            check(Math.Abs(VolumeAlongX(Fillet(new[] { Set(0.4, between.ToArray()) })) - 23862.6548) < 1e-4, "face fillet: volume");
            check(Refused(delegate { RoundPlan.Between(top, new List<object> { "bottom" }); }).Contains("don't meet"), "a face fillet across a gap is refused");
        }

        private static void ChangingRadius(Action<bool, string> check, Action<double, double, string> near)
        {
            var none = new List<KeyValuePair<double, double>>();
            RoundSet set = Set(0.5, TopFront(0));
            set.Radii = RoundPlan.Radii(0.2, 0.5, none);

            // 2 mm to 5 mm along 40 mm: 24000 - (1 - pi/4) 40 (4 + 10 + 25) / 3 = 23888.4070.
            JObj straight = RoundPlan.Variable("f", "Fillet1", false, set, TopFrontRound(delegate(double x) { return 0.2 + 0.3 * x; }));
            check(Math.Abs(VolumeAlongX(straight) - 23888.4070) < 1e-4, "variable radius: volume");
            string json = Json.Write(straight, false);
            check(json.Contains("\"start\":[0,0,20]") && json.Contains("\"radius2_mm\":5") && !json.Contains("mid") && !json.Contains("smooth"),
                "variable radius from the start of the edge");
            JObj backward = RoundPlan.Variable("f", "Fillet1", false, set, TopFrontRound(delegate(double x) { return 0.5 - 0.3 * x; }));
            check(Json.Write(backward, false).Contains("\"start\":[40,0,20]"), "the finished round shows that the radii start at the other end");
            check(Refused(delegate { RoundPlan.Variable("f", "F", false, set, TopFrontRound(delegate(double x) { return 0.2 + 0.3 * x * x * (3 - 2 * x); })); })
                .Contains("eases"), "Inventor's smooth radius transition is refused by name");
            check(Refused(delegate { RoundPlan.Variable("f", "F", false, set, TopFrontRound(delegate(double x) { return 0.1; })); })
                .Contains("isn't known"), "a round that fits no change is refused");

            // 2 mm, 5 mm at a quarter, 3 mm: 24000 - (1 - pi/4)(10 (4 + 10 + 25) / 3 + 30 (25 + 15 + 9) / 3) = 23866.9469.
            set.Radii = RoundPlan.Radii(0.2, 0.3, new List<KeyValuePair<double, double>> { At(0.25, 0.5) });
            JObj mid = RoundPlan.Variable("f", "Fillet1", false, set, TopFrontRound(delegate(double x) {
                return x < 0.25 ? 0.2 + 1.2 * x : 0.5 - 0.2 * (x - 0.25) / 0.75; }));
            check(Json.Write(mid, false).Contains("\"mid\":[[0.25,5]]") && !mid.Has("smooth"), "a radius between the ends keeps its place");
            check(Math.Abs(VolumeAlongX(mid) - 23866.9469) < 1e-4, "radius between the ends: volume");
            JObj smooth = RoundPlan.Variable("f", "Fillet1", false, set, TopFrontRound(delegate(double x) {
                return RoundPlan.RadiusAt(set.Radii, RoundPlan.Law.Smooth, x); }));
            check(Equals(smooth.Get("smooth"), true), "a smooth change through all radii is told from a straight one");
            near(RoundPlan.RadiusAt(set.Radii, RoundPlan.Law.Smooth, 0.25), 0.5, "the smooth change goes through the given radius");

            set.Radii = RoundPlan.Radii(0.3, 0.3, none);
            check(!RoundPlan.Variable("f", "F", false, set, delegate { return double.NaN; }).Has("fillet_type"), "one radius all along is a constant one");
            check(Refused(delegate { RoundPlan.Radii(0.2, 0.3, new List<KeyValuePair<double, double>> { At(0.5, 0.1), At(0.5, 0.2) }); }).Contains("separate"),
                "two radii at one place are refused");
            check(Refused(delegate { RoundPlan.Radii(0.2, double.NaN, none); }).Contains("positive"), "a radius that isn't a number is refused");
            set.Radii = RoundPlan.Radii(0.2, 0.5, none);
            set.Edges.Add(TopLeft(1));
            check(Refused(delegate { RoundPlan.Variable("f", "F", false, set, delegate { return 0; }); }).Contains("2 edges"), "a chain of edges is refused");
        }

        private static void Setbacks(Action<bool, string> check)
        {
            JObj fillet = Fillet(new[] { Set(0.3, TopFront(0), TopLeft(1), FrontLeft(2)) })
                .Add("setbacks", new JArr(new JObj().Add("vertex", new JArr(0.0, 0.0, 20.0)).Add("distance", 5.0)));
            RoundPlan.CheckSetbacks(fillet, new[] { TopFront(0), TopLeft(1), FrontLeft(2) });
            check(true, "a corner of three rounded edges can be set back");
            check(Refused(delegate { RoundPlan.CheckSetbacks(fillet, new[] { TopFront(0), TopLeft(1) }); }).Contains("only 2"),
                "a setback where two edges meet is refused");
        }

        private static void Order(Action<bool, string> check)
        {
            Action<string> silent = delegate { };
            RoundSet changing = Set(0.5, TopFront(0));
            changing.Radii = RoundPlan.Radii(0.2, 0.5, new List<KeyValuePair<double, double>>());
            List<List<RoundSet>> steps = RoundPlan.Steps(new[] { changing, Set(0.3, TopBack(0)) }, silent);
            check(steps.Count == 2 && steps[0][0] == changing, "a changing radius and a constant one are a step each");
            check(Refused(delegate { RoundPlan.Steps(new[] { changing, Set(0.3, TopLeft(0)) }, silent); }).Contains("share a corner"),
                "two steps that share a corner are refused");
            // 25 mm and 5 mm take up the whole 30 mm between the two edges.
            changing.Radius = 2.5;
            check(Refused(delegate { RoundPlan.Steps(new[] { changing, Set(0.5, TopBack(0)) }, silent); }).Contains("too close"),
                "two steps that touch are refused");

            // A step of 18 mm: a convex edge at its top and a concave one at its foot, each rounded by 10 mm.
            double[] right = { 1, 0, 0 };
            RoundEdge convex = Edge(new[] { 6.0, 0, 3.8 }, new[] { 6.0, 5, 3.8 }, Up, "top", right, "wall", 0);
            RoundEdge concave = Edge(new[] { 6.0, 0, 2 }, new[] { 6.0, 5, 2 }, Up, "floor", right, "wall", 1);
            string said = null;
            Action<string> listen = delegate(string note) { said = note; };
            steps = RoundPlan.Steps(new[] { Set(1, concave, convex) }, listen);
            check(steps.Count == 2 && steps[0][0].Edges[0] == concave && steps[1][0].Edges[0] == convex, "the edge listed first is rounded first");
            check(said != null && said.Contains("order"), "the order taken from the list is said");
            said = null;
            steps = RoundPlan.Steps(new[] { Set(0.7, concave, convex) }, listen);
            check(steps.Count == 1 && said == null, "two rounds that fit on the wall stay one step");
            check(Refused(delegate { RoundPlan.Steps(new[] { Set(1.8, concave, convex) }, listen); }).Contains("whole wall"),
                "a first round that uses up the wall is refused");
        }

        // The flat that a chamfer leaves on the top front edge, `top` cm along the top and `front` cm down the front.
        private static List<FlatFace> Flat(double top, double front)
        {
            return new List<FlatFace> { new FlatFace { Point = new[] { 1, top, 2 }, Normal = Geo.Normalize(new[] { 0, -front, top }) } };
        }

        private static void Chamfers(Action<bool, string> check, Action<double, double, string> near)
        {
            RoundEdge edge = TopFront(0);
            // 2 mm on both faces: 24000 - 2 2 / 2 40 = 23920.
            double[] ends = RoundPlan.Distances(edge, 0, 0.2, 0.2, false);
            near(24000 - ends[0] * ends[1] / 2 * 4 * 1000, 23920, "equal distances: volume");

            // 2 mm on the top and 4 mm on the front: 24000 - 2 4 / 2 40 = 23840.
            check(RoundPlan.FirstFace(edge, "top", 0.2, 0.4, false, Flat(0.2, 0.4)) == 0, "the flat proves the first distance on the named face");
            check(RoundPlan.FirstFace(edge, "top", 0.2, 0.4, false, Flat(0.4, 0.2)) == 1, "a flat the other way around counts more than the named face");
            check(RoundPlan.FirstFace(edge, "front", 0.2, 0.4, false, Flat(0.4, 0.2)) == 1, "the first distance on the front");
            check(RoundPlan.FirstFace(edge, "front", 0.2, 0.4, false, null) == 1, "without a readable flat the named face counts");
            check(Refused(delegate { RoundPlan.FirstFace(edge, "top", 0.2, 0.4, false, Flat(0.3, 0.3)); }).Contains("no flat"), "a flat of other sizes is refused");
            check(Refused(delegate { RoundPlan.FirstFace(edge, "bottom", 0.2, 0.4, false, null); }).Contains("not adjacent"), "a face elsewhere is refused");
            ends = RoundPlan.Distances(edge, 1, 0.2, 0.4, false);
            check(ends[0] == 0.4 && ends[1] == 0.2, "each distance on its own face");
            near(24000 - ends[0] * ends[1] / 2 * 4 * 1000, 23840, "two distances: volume");

            // 3 mm on the top at 30 degrees: 3 tan 30 = 1.7321 mm down the front, 24000 - 3 1.7321 / 2 40 = 23896.0770.
            ends = RoundPlan.Distances(edge, 0, 0.3, Math.PI / 6, true);
            check(Math.Abs(24000 - ends[0] * ends[1] / 2 * 4 * 1000 - 23896.0770) < 1e-4, "distance and angle: volume");
            check(RoundPlan.FirstFace(edge, "top", 0.3, Math.PI / 6, true, Flat(0.3, 0.3 * Math.Tan(Math.PI / 6))) == 0, "distance and angle: side");
            check(Refused(delegate { RoundPlan.Distances(edge, 0, 0.3, Math.PI / 2, true); }).Contains("never reaches"), "an angle past the other face is refused");

            // The whole flat of 2 mm is 40 x 2.8284 = 113.137 mm2; half of it is a partial chamfer.
            Func<RoundEdge, double[]> both = delegate { return new[] { 0.2, 0.2 }; };
            check(RoundPlan.CheckWhole(new[] { edge }, both, null, 1.13137085), "a chamfer along its whole edge");
            check(Refused(delegate { RoundPlan.CheckWhole(new[] { edge }, both, null, 0.56568542); }).Contains("Chamfer_partial"), "half a chamfer is refused");
            check(Refused(delegate { RoundPlan.CheckWhole(new[] { edge }, both, true, null); }).Contains("Chamfer_partial"), "a partial chamfer named by Inventor is refused");
            check(!RoundPlan.CheckWhole(new[] { edge }, both, null, null), "nothing read: it can't be told");
            check(RoundPlan.CheckWhole(new[] { new RoundEdge { Circle = true, Point = new[] { 1.0, 1, 2 } } }, both, null, null),
                "a full circle has no end to stop short of");

            var corner = new[] { TopFront(0), TopLeft(1), FrontLeft(2) };
            check(!RoundPlan.FlatCorner(corner, true, 3) && RoundPlan.FlatCorner(corner, false, 4), "the finished faces show the corner");
            check(RoundPlan.FlatCorner(corner, true, null) && !RoundPlan.FlatCorner(corner, false, null), "the setting tells the corner when no face does");
            check(Refused(delegate { RoundPlan.FlatCorner(corner, null, null); }).Contains("Chamfer_setback"), "an unread corner is refused");
            check(!RoundPlan.FlatCorner(new[] { edge }, null, null), "one edge has no corner to ask about");
        }
    }
}
