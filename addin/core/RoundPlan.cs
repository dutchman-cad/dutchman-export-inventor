using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>An edge that a fillet or chamfer rounds or cuts, as it was just before the step. Lengths are in centimeters.</summary>
    public sealed class RoundEdge
    {
        /// <summary>A point on the edge, away from its ends.</summary>
        public double[] Point;
        /// <summary>Its two ends. Null when they weren't read.</summary>
        public double[] Start, End;
        public bool Straight;
        /// <summary>A full circle: it has no ends, so nothing on it can stop short.</summary>
        public bool Circle;
        /// <summary>The outward normals of the two flat faces beside it. Null when a face isn't flat or wasn't read.</summary>
        public double[][] Normals;
        /// <summary>What tells those two faces apart from others, in the order of the normals. Null when unread.</summary>
        public object[] Faces;
        /// <summary>The number of the pick that this edge came from. Edges of one tangent chain share it.</summary>
        public int Pick;
    }

    /// <summary>Edges with one radius, or with one law of radii.</summary>
    public sealed class RoundSet
    {
        /// <summary>The set's own size (cm). For a changing radius: the largest one.</summary>
        public double Radius;
        /// <summary>For a changing radius: position from 0 to 1 and radius (cm), both ends included. Null for a constant one.</summary>
        public List<KeyValuePair<double, double>> Radii;
        public List<RoundEdge> Edges = new List<RoundEdge>();
        /// <summary>The edges that continue the picked ones smoothly. Null when they weren't read.</summary>
        public List<RoundEdge> Connected;
    }

    /// <summary>A flat face that the step made: a point on it (cm) and its normal.</summary>
    public sealed class FlatFace
    {
        public double[] Point, Normal;
    }

    /// <summary>
    /// What a fillet or chamfer becomes: which edges it really took, how many steps it needs, and what its finished
    /// faces prove. No Inventor objects in here. Everything that isn't proven is refused with its reason.
    /// </summary>
    public static class RoundPlan
    {
        private const double Same = 1e-6;
        private const double Smooth = 1e-3;

        private static InvalidOperationException Refuse(string why) { return new InvalidOperationException(why); }

        private static double[] Sub(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
        private static double[] Along(double[] p, double[] v, double t) { return new[] { p[0] + t * v[0], p[1] + t * v[1], p[2] + t * v[2] }; }
        private static double Length(double[] v) { return Math.Sqrt(Geo.Dot(v, v)); }

        // ---- a switch that a release may not have ----

        /// <summary>A yes or no of Inventor's, by the first of these names it has. Null when it has none of them.</summary>
        public static bool? Switch(object source, params string[] names)
        {
            foreach (string name in names)
            {
                try
                {
                    object value = EdgeCompatibility.Property(source, name);
                    if (value is bool) return (bool)value;
                }
                catch (Exception) { }
            }
            return null;
        }

        // ---- the edges ----

        /// <summary>How many corners there are where three or more of these edges meet.</summary>
        public static int Corners(IList<RoundEdge> edges)
        {
            var places = new List<double[]>();
            var meeting = new List<int>();
            foreach (RoundEdge edge in edges)
            {
                if (edge.Start == null || edge.End == null || Geo.Close(edge.Start, edge.End, Same)) continue;
                foreach (double[] end in new[] { edge.Start, edge.End })
                {
                    int at = places.FindIndex(delegate(double[] place) { return Geo.Close(place, end, Same); });
                    if (at < 0) { places.Add(end); meeting.Add(1); }
                    else meeting[at]++;
                }
            }
            return meeting.FindAll(delegate(int n) { return n > 2; }).Count;
        }

        private static List<RoundEdge> All(IList<RoundSet> sets)
        {
            var all = new List<RoundEdge>();
            foreach (RoundSet set in sets) all.AddRange(set.Edges);
            return all;
        }

        // Every edge makes a face of its own, and a corner of three or more can make one more.
        private static bool Accounts(int? faces, IList<RoundEdge> edges)
        {
            return faces.HasValue && (faces.Value == edges.Count || faces.Value == edges.Count + Corners(edges));
        }

        private static string Number(int? faces) { return faces.HasValue ? faces.Value.ToString() : "unread"; }

        /// <summary>
        /// Leaves in each set exactly the edges Inventor took. <paramref name="chain"/> is its automatic edge chain,
        /// null when unread. <paramref name="finished"/> counts the faces of the finished step, null when unread. It is only
        /// asked when the edges alone don't settle it, since Inventor has to move its history for it.
        /// <paramref name="every"/> names a choice such as "all rounds", which takes edges that nobody picked.
        /// </summary>
        public static void TakeChains(IList<RoundSet> sets, bool? chain, Func<int?> finished, string every)
        {
            var picked = All(sets);
            if (picked.Count == 0) throw Refuse("no edges could be read");
            int? faces;
            if (every != null)
            {
                faces = finished();
                if (!Accounts(faces, picked))
                    throw Refuse(every + ": the edges read (" + picked.Count + ") don't account for the faces of the finished step ("
                        + Number(faces) + "), so some of its edges are missing");
                return;
            }
            if (chain == false) return;

            bool read = true;
            var added = new List<List<RoundEdge>>();
            var full = new List<RoundEdge>(picked);
            foreach (RoundSet set in sets)
            {
                var more = new List<RoundEdge>();
                added.Add(more);
                if (set.Connected == null) { read = false; continue; }
                foreach (RoundEdge edge in set.Connected)
                {
                    double[] point = edge.Point;
                    // An edge that another set picked keeps that set's size.
                    if (full.Exists(delegate(RoundEdge known) { return Geo.Close(known.Point, point, Same); })) continue;
                    full.Add(edge);
                    more.Add(edge);
                }
            }
            if (read && full.Count == picked.Count) return;
            faces = read && chain == true ? null : finished();
            bool take = read && (chain == true || !Accounts(faces, picked) && Accounts(faces, full));
            if (!take && Accounts(faces, picked)) return;
            if (!take)
                throw Refuse(read ? "whether it follows its tangent chain (automatic edge chain) couldn't be read"
                    : "the tangent chain of its edges couldn't be read, and the faces of the finished step ("
                        + Number(faces) + ") don't match the edges read (" + picked.Count + ")");
            for (int i = 0; i < sets.Count; i++) sets[i].Edges.AddRange(added[i]);
        }

        /// <summary>The edges between two sets of faces, for a fillet between faces. <paramref name="beside"/> gives a face's edges.</summary>
        public static List<RoundEdge> Between(IList<List<RoundEdge>> beside, IList<object> others)
        {
            var found = new List<RoundEdge>();
            foreach (List<RoundEdge> edges in beside)
                foreach (RoundEdge edge in edges)
                {
                    if (edge.Faces == null) throw Refuse("face fillet: the faces beside one of the edges couldn't be read");
                    if (Array.Exists(edge.Faces, delegate(object face) { return others.Contains(face); })) found.Add(edge);
                }
            if (found.Count == 0)
                throw Refuse("face fillet: the two sets of faces don't meet at an edge, and a round across a gap has no step in the model");
            foreach (RoundEdge edge in found)
                if (edge.Normals != null && Length(Sub(edge.Normals[0], edge.Normals[1])) < Smooth)
                    throw Refuse("face fillet: the two sets of faces meet smoothly, with no edge to round");
            return found;
        }

        // ---- one step, or several ----

        /// <summary>How far from its edge a round (cm) of this radius touches the flat faces beside the edge.</summary>
        private static double Reach(RoundEdge edge, double radius)
        {
            double both = Length(new[] { edge.Normals[0][0] + edge.Normals[1][0], edge.Normals[0][1] + edge.Normals[1][1],
                edge.Normals[0][2] + edge.Normals[1][2] });
            if (both < Smooth) throw Refuse("two faces beside an edge fold back on each other");
            return radius * Length(Sub(edge.Normals[0], edge.Normals[1])) / both;
        }

        private static bool SharesEnd(RoundEdge a, RoundEdge b)
        {
            foreach (double[] p in new[] { a.Start, a.End })
                foreach (double[] q in new[] { b.Start, b.End })
                    if (p == null || q == null || Geo.Close(p, q, Same)) return true;
            return false;
        }

        // At most the distance between two straight edges: the gap between the boxes around them.
        private static double Gap(RoundEdge a, RoundEdge b)
        {
            double sum = 0;
            for (int i = 0; i < 3; i++)
            {
                double gap = Math.Max(0, Math.Max(Math.Min(b.Start[i], b.End[i]) - Math.Max(a.Start[i], a.End[i]),
                    Math.Min(a.Start[i], a.End[i]) - Math.Max(b.Start[i], b.End[i])));
                sum += gap * gap;
            }
            return Math.Sqrt(sum);
        }

        /// <summary>
        /// Proves that steps made one after the other give what Inventor makes at once: no two of them share a corner,
        /// and none reaches an edge of another one.
        /// </summary>
        public static void Independent(IList<List<RoundEdge>> steps, Func<int, RoundEdge, double> reach)
        {
            for (int later = 1; later < steps.Count; later++)
                for (int sooner = 0; sooner < later; sooner++)
                    foreach (RoundEdge a in steps[sooner])
                        foreach (RoundEdge b in steps[later])
                        {
                            string which = "edge sets " + (sooner + 1) + " and " + (later + 1);
                            if (a.Start == null || a.End == null || b.Start == null || b.End == null)
                                throw Refuse(which + ": the ends of their edges couldn't be read, so a shared corner can't be ruled out");
                            if (SharesEnd(a, b))
                                throw Refuse(which + " share a corner, whose shape depends on both being made together");
                            if (!a.Straight || !b.Straight || a.Normals == null || b.Normals == null)
                                throw Refuse(which + " need a step each, and it isn't proven for curved edges or faces that neither changes an edge of the other");
                            if (!(Gap(a, b) > reach(sooner, a) + reach(later, b) + Same))
                                throw Refuse(which + " are too close together to prove that neither changes an edge of the other");
                        }
        }

        // The wall between a convex and a concave edge that is too low for both rounds: its height, and how much of
        // it the round of the first edge takes (cm). Null when there is no such conflict.
        private static double[] LowWall(RoundEdge first, double firstRadius, RoundEdge second, double secondRadius)
        {
            var edges = new[] { first, second };
            foreach (RoundEdge edge in edges)
                if (!edge.Straight || edge.Start == null || edge.End == null || edge.Normals == null || edge.Faces == null) return null;
            int own = -1, theirs = -1, walls = 0;
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                    if (Equals(first.Faces[i], second.Faces[j])) { own = i; theirs = j; walls++; }
            if (walls != 1) return null;
            double[] run = Sub(first.End, first.Start), way = Geo.Normalize(run);
            if (Length(Geo.Cross(way, Geo.Normalize(Sub(second.End, second.Start)))) > 1e-6) return null;
            // Only where the two edges run beside each other can their rounds meet.
            double one = Geo.Dot(Sub(second.Start, first.Start), way), two = Geo.Dot(Sub(second.End, first.Start), way);
            if (Math.Min(Length(run), Math.Max(one, two)) - Math.Max(0, Math.Min(one, two)) <= Same) return null;
            double[] offset = Sub(second.Start, first.Start);
            double[] across = Along(offset, way, -Geo.Dot(offset, way));
            double height = Length(across);
            if (height <= Same) return null;
            double[] up = Geo.Normalize(across);
            // The other face looks away from the wall at a convex edge, and toward it at a concave one.
            double lean = Geo.Dot(first.Normals[1 - own], up), theirLean = Geo.Dot(second.Normals[1 - theirs], Geo.Negate(up));
            if (Math.Abs(lean) < Smooth || Math.Abs(theirLean) < Smooth || lean < 0 == theirLean < 0) return null;
            double reach = Reach(first, firstRadius);
            if (height >= reach + Reach(second, secondRadius) - Same) return null;
            return new[] { height, reach };
        }

        /// <summary>
        /// The sets of every step, in order. Several constant radii are one step. A changing radius needs a step of its
        /// own. Where a convex and a concave round don't both fit on the wall between them, the first in Inventor's list
        /// goes first, as in the Fusion exporter; <paramref name="note"/> then says that this order is taken from the list.
        /// </summary>
        public static List<List<RoundSet>> Steps(IList<RoundSet> sets, Action<string> note)
        {
            var steps = new List<List<RoundSet>>();
            bool changing = false;
            foreach (RoundSet set in sets) changing |= set.Radii != null;
            if (changing)
            {
                var edges = new List<List<RoundEdge>>();
                foreach (RoundSet set in sets)
                {
                    steps.Add(new List<RoundSet> { set });
                    edges.Add(set.Edges);
                }
                Independent(edges, delegate(int step, RoundEdge edge) { return Reach(edge, sets[step].Radius); });
                return steps;
            }

            var picks = new List<KeyValuePair<RoundSet, List<RoundEdge>>>();
            foreach (RoundSet set in sets)
            {
                var own = new Dictionary<int, List<RoundEdge>>();
                foreach (RoundEdge edge in set.Edges)
                {
                    List<RoundEdge> pick;
                    if (!own.TryGetValue(edge.Pick, out pick))
                    {
                        own[edge.Pick] = pick = new List<RoundEdge>();
                        picks.Add(new KeyValuePair<RoundSet, List<RoundEdge>>(set, pick));
                    }
                    pick.Add(edge);
                }
            }
            var turn = new int[picks.Count];
            var clash = new bool[picks.Count];
            int last = 0;
            for (int later = 1; later < picks.Count; later++)
                for (int sooner = 0; sooner < later; sooner++)
                    foreach (RoundEdge a in picks[sooner].Value)
                        foreach (RoundEdge b in picks[later].Value)
                        {
                            double[] wall = LowWall(a, picks[sooner].Key.Radius, b, picks[later].Key.Radius);
                            if (wall == null) continue;
                            if (wall[1] >= wall[0] - Same)
                                throw Refuse("the rounds of two edges overlap on the wall between them, and the first one uses up the whole wall");
                            clash[sooner] = clash[later] = true;
                            turn[later] = Math.Max(turn[later], turn[sooner] + 1);
                            last = Math.Max(last, turn[later]);
                        }
            if (last == 0)
            {
                steps.Add(new List<RoundSet>(sets));
                return steps;
            }
            for (int i = 0; i < picks.Count; i++)
                for (int k = 0; clash[i] && k < picks.Count; k++)
                    if (k != i)
                        foreach (RoundEdge a in picks[i].Value)
                            foreach (RoundEdge b in picks[k].Value)
                                if (SharesEnd(a, b))
                                    throw Refuse("the rounds of two edges overlap on the wall between them, and one of these edges meets another "
                                        + "edge of the step in a corner; the corner needs both in one step, and the overlap needs them one after the other");
            for (int step = 0; step <= last; step++)
            {
                var group = new List<RoundSet>();
                foreach (RoundSet set in sets)
                {
                    var part = new RoundSet { Radius = set.Radius };
                    for (int i = 0; i < picks.Count; i++)
                        if (picks[i].Key == set && turn[i] == step) part.Edges.AddRange(picks[i].Value);
                    if (part.Edges.Count > 0) group.Add(part);
                }
                steps.Add(group);
            }
            note("two of its rounds overlap on a wall that is too low for both. They are made in the order Inventor lists them, "
                + "which isn't proven to be the order it gives way in; compare the volume");
            return steps;
        }

        /// <summary>The names of the steps that one feature becomes: its own name, or that name with "_s1", "_s2", and so on.</summary>
        public static List<string> StepNames(string name, int count)
        {
            var names = new List<string>();
            for (int i = 1; i <= count; i++) names.Add(count == 1 ? name : name + "_s" + i);
            return names;
        }

        /// <summary>A corner can only be set back where at least three rounded edges meet.</summary>
        public static void CheckSetbacks(JObj fillet, IList<RoundEdge> edges)
        {
            JArr setbacks = fillet.Get("setbacks") as JArr;
            if (setbacks == null) return;
            foreach (object entry in setbacks)
            {
                JArr vertex = (JArr)((JObj)entry).Get("vertex");
                double[] at = { Convert.ToDouble(vertex[0]) / 10, Convert.ToDouble(vertex[1]) / 10, Convert.ToDouble(vertex[2]) / 10 };
                int ends = 0;
                foreach (RoundEdge edge in edges)
                {
                    if (edge.Start == null || edge.End == null) throw Refuse("setback fillet: the ends of its edges couldn't be read");
                    if (Geo.Close(edge.Start, at, 1e-5)) ends++;
                    if (Geo.Close(edge.End, at, 1e-5)) ends++;
                }
                if (ends < 3)
                    throw Refuse("setback fillet: only " + ends + " of its edges meet at a corner that is set back; at least 3 are needed");
            }
        }

        // ---- a changing radius ----

        /// <summary>The radii (cm) from 0 to 1 with both ends, sorted. Two at one place are refused.</summary>
        public static List<KeyValuePair<double, double>> Radii(double start, double end, IList<KeyValuePair<double, double>> between)
        {
            var radii = new List<KeyValuePair<double, double>>(between);
            radii.Sort(delegate(KeyValuePair<double, double> a, KeyValuePair<double, double> b) { return a.Key.CompareTo(b.Key); });
            radii.Insert(0, new KeyValuePair<double, double>(0, start));
            radii.Add(new KeyValuePair<double, double>(1, end));
            for (int i = 0; i < radii.Count; i++)
            {
                double radius = radii[i].Value;
                if (!(radius > 0) || double.IsInfinity(radius)) throw Refuse("variable radius: every radius must be finite and positive");
                if (i > 0 && !(radii[i].Key - radii[i - 1].Key > 1e-9))
                    throw Refuse("variable radius: the positions of the radii between the ends aren't separate shares of the edge from 0 to 1");
            }
            if (radii.Count > 100) throw Refuse("variable radius: more than 100 radii");
            return radii;
        }

        /// <summary>
        /// How a radius changes between two given ones: straight, along SolidCraft's smooth curve through all of them, or
        /// level at each of them. SolidCraft has no step for the last one; it is here to tell it from the other two.
        /// </summary>
        public enum Law { Straight, Smooth, Eased }

        /// <summary>The radius at a share of the edge.</summary>
        public static double RadiusAt(IList<KeyValuePair<double, double>> radii, Law law, double share)
        {
            int i = 0;
            while (i < radii.Count - 2 && share > radii[i + 1].Key) i++;
            double step = radii[i + 1].Key - radii[i].Key, t = (share - radii[i].Key) / step;
            double a = radii[i].Value, b = radii[i + 1].Value;
            if (law == Law.Eased) return a + t * t * (3 - 2 * t) * (b - a);
            // With a radius at the ends only, SolidCraft's smooth change is straight too.
            if (law == Law.Straight || radii.Count < 3) return a + t * (b - a);
            double u = Slope(radii, i) * step, v = Slope(radii, i + 1) * step;
            return (2 * t * t * t - 3 * t * t + 1) * a + (t * t * t - 2 * t * t + t) * u
                + (3 * t * t - 2 * t * t * t) * b + (t * t * t - t * t) * v;
        }

        private static double Slope(IList<KeyValuePair<double, double>> radii, int i)
        {
            var a = radii[Math.Max(i - 1, 0)];
            var b = radii[Math.Min(i + 1, radii.Count - 1)];
            return (b.Value - a.Value) / (b.Key - a.Key);
        }

        /// <summary>
        /// The step for a changing radius. Inventor states neither the end its radii start from nor how they change
        /// between two of them, so both are taken from the finished round: <paramref name="toRound"/> gives the distance
        /// (cm) from a point to it. Works for one straight edge between flat faces.
        /// </summary>
        public static JObj Variable(string id, string name, bool suppressed, RoundSet set, Func<double[], double> toRound)
        {
            var radii = set.Radii;
            if (set.Edges.Count != 1)
                throw Refuse("variable radius: its " + set.Edges.Count + " edges are one chain or several, and where the radii are along them isn't read");
            RoundEdge edge = set.Edges[0];
            var single = new[] { new KeyValuePair<double, List<double[]>>(radii[0].Value, new List<double[]> { edge.Point }) };
            if (radii.TrueForAll(delegate(KeyValuePair<double, double> r) { return Math.Abs(r.Value - radii[0].Value) <= 1e-10; }))
                return ModelBuilder.Fillet(id, name, suppressed, single);
            if (!edge.Straight || edge.Start == null || edge.End == null || edge.Normals == null)
                throw Refuse("variable radius: how the radius changes can only be proven along a straight edge between two flat faces");
            double[] first = edge.Normals[0], second = edge.Normals[1];
            double[] middle = { first[0] + second[0], first[1] + second[1], first[2] + second[2] };
            double half = Length(middle) / 2; // the cosine of half the angle between the normals
            if (half < Smooth || Length(Sub(first, second)) < Smooth)
                throw Refuse("variable radius: the two faces beside its edge don't meet at an angle");
            middle = Geo.Normalize(middle);

            // The shares to look at, the same ones seen from both ends.
            var shares = new List<double>();
            double steepest = 0, length = Length(Sub(edge.End, edge.Start));
            for (int i = 0; i + 1 < radii.Count; i++)
            {
                double step = radii[i + 1].Key - radii[i].Key;
                steepest = Math.Max(steepest, Math.Abs(radii[i + 1].Value - radii[i].Value) / (step * length));
                foreach (double part in new[] { 0.25, 0.5, 0.75 })
                {
                    double share = radii[i].Key + part * step;
                    shares.Add(share);
                    shares.Add(1 - share);
                }
            }
            double best = double.PositiveInfinity, over = double.PositiveInfinity;
            bool fromStart = true;
            Law found = Law.Straight;
            foreach (bool forward in new[] { true, false })
                foreach (Law law in new[] { Law.Straight, Law.Smooth, Law.Eased })
                    foreach (double side in new[] { -1.0, 1.0 }) // the round lies inside a convex edge, and outside a concave one
                    {
                        double worst = 0, beyond = double.NegativeInfinity;
                        foreach (double share in shares)
                        {
                            double radius = RadiusAt(radii, law, forward ? share : 1 - share);
                            double[] on = Along(edge.Start, Sub(edge.End, edge.Start), share);
                            double off = toRound(Along(on, middle, side * radius * (1 / half - 1)));
                            if (double.IsNaN(off)) off = double.PositiveInfinity;
                            worst = Math.Max(worst, off);
                            // A ball rolling along a growing radius isn't cut square to the edge. Between square faces
                            // that moves the middle of the round by less than 0.1 r slope^2; leave a bit more.
                            beyond = Math.Max(beyond, off - 1e-4 - 0.25 * radius * steepest * steepest);
                        }
                        if (worst < best - 1e-9) { best = worst; over = beyond; fromStart = forward; found = law; }
                    }
            if (over <= 0 && found == Law.Eased)
                throw Refuse("variable radius: the finished round eases in and out of each radius (Inventor's smooth radius transition), "
                    + "and SolidCraft's step has no such change");
            if (over > 0)
                throw Refuse("variable radius: the finished round doesn't show its radii changing straight or smoothly from one end to the other, "
                    + "so how they change isn't known (off by " + Units.CmToMm(best) + " mm)");

            double[] start = fromStart ? edge.Start : edge.End;
            JObj result = ModelBuilder.Fillet(id, name, suppressed, single).Add("fillet_type", "variable")
                .Add("radius2_mm", Units.CmToMm(radii[radii.Count - 1].Value)).Add("start", Units.Point3Mm(start[0], start[1], start[2]));
            if (radii.Count > 2)
            {
                JArr mid = new JArr();
                for (int i = 1; i + 1 < radii.Count; i++) mid.Add(new JArr(Units.Clean(radii[i].Key), Units.CmToMm(radii[i].Value)));
                result.Add("mid", mid);
                if (found == Law.Smooth) result.Add("smooth", true);
            }
            return result;
        }

        // ---- a chamfer ----

        /// <summary>
        /// How far (cm) from the edge the chamfer ends on each of the two faces, where <paramref name="reference"/> (0 or 1)
        /// is the face with the first distance. <paramref name="angle"/> is measured from that face.
        /// </summary>
        public static double[] Distances(RoundEdge edge, int reference, double distance, double second, bool angle)
        {
            double other = second;
            if (angle)
            {
                double[][] into = Into(edge);
                double inside = Math.Acos(Math.Max(-1, Math.Min(1, Geo.Dot(into[0], into[1]))));
                if (!(inside + second < Math.PI - 1e-9))
                    throw Refuse("Chamfer_angle: a cut at this angle never reaches the other face");
                other = distance * Math.Sin(second) / Math.Sin(inside + second);
            }
            return reference == 0 ? new[] { distance, other } : new[] { other, distance };
        }

        // Square to the edge, along each of the two faces and away from the edge, for a convex edge. A concave one has both reversed.
        private static double[][] Into(RoundEdge edge)
        {
            double[] a = edge.Normals[0], b = edge.Normals[1];
            double both = Geo.Dot(a, b);
            if (1 - Math.Abs(both) < 1e-9) throw Refuse("Chamfer_faces: the two faces beside an edge don't meet at an angle");
            return new[] { Geo.Negate(Geo.Normalize(Along(b, a, -both))), Geo.Negate(Geo.Normalize(Along(a, b, -both))) };
        }

        /// <summary>
        /// Which face has the first distance, proven by the finished flat: 0 or 1, by the order of the edge's faces.
        /// <paramref name="reference"/> is the face Inventor names. Null for the flats means that they weren't read; then
        /// the named face counts.
        /// </summary>
        public static int FirstFace(RoundEdge edge, object reference, double distance, double second, bool angle, IList<FlatFace> flats)
        {
            if (edge.Normals == null || edge.Faces == null)
                throw Refuse("Chamfer_reference_face: non-planar adjacent faces are not mapped exactly");
            int named = Equals(edge.Faces[0], reference) ? 0 : Equals(edge.Faces[1], reference) ? 1 : -1;
            if (named < 0) throw Refuse("Chamfer_reference_face: Face is not adjacent to every selected edge");
            if (flats == null) return named;
            foreach (int first in new[] { named, 1 - named })
            {
                double[] ends = Distances(edge, first, distance, second, angle);
                double[][] into = Into(edge);
                foreach (double side in new[] { 1.0, -1.0 })
                {
                    double[] a = Along(edge.Point, into[0], side * ends[0]), b = Along(edge.Point, into[1], side * ends[1]);
                    foreach (FlatFace flat in flats)
                        if (Math.Abs(Geo.Dot(Sub(a, flat.Point), flat.Normal)) < 1e-5 && Math.Abs(Geo.Dot(Sub(b, flat.Point), flat.Normal)) < 1e-5)
                            return first;
                }
            }
            throw Refuse("Chamfer_reference_face: no flat of the finished chamfer has these sizes on the faces beside its edge");
        }

        /// <summary>
        /// Refuses a chamfer that stops before the ends of its edge. A whole one has at least the area of its flat without a
        /// piece as long as its larger distance at each end, where it can meet another cut. False when it can't be told.
        /// </summary>
        public static bool CheckWhole(IList<RoundEdge> edges, Func<RoundEdge, double[]> distances, bool? partial, double? area)
        {
            const string Why = "Chamfer_partial: the chamfer covers only a part of its edge";
            if (partial == true) throw Refuse(Why);
            double least = 0;
            foreach (RoundEdge edge in edges)
            {
                if (edge.Circle) continue;
                if (!edge.Straight || edge.Start == null || edge.End == null || edge.Normals == null) return partial.HasValue;
                double[] ends = distances(edge);
                double[][] into = Into(edge);
                double width = Length(Sub(Along(new double[3], into[0], ends[0]), Along(new double[3], into[1], ends[1])));
                least += width * Math.Max(0, Length(Sub(edge.End, edge.Start)) - 2 * Math.Max(ends[0], ends[1]));
            }
            if (least == 0) return true;
            if (!area.HasValue) return partial.HasValue;
            if (area.Value < least * (1 - 1e-6)) throw Refuse(Why + ", or something else cut it away");
            return true;
        }

        /// <summary>
        /// Whether Inventor cut a small flat where three or more chamfers meet (its corner setback). SolidCraft's step comes to a
        /// point there. The faces of the finished chamfer count first, then the setting.
        /// </summary>
        public static bool FlatCorner(IList<RoundEdge> edges, bool? setback, int? faces)
        {
            int corners = Corners(edges);
            if (corners == 0) return false;
            if (faces == edges.Count) return false;
            if (faces == edges.Count + corners) return true;
            if (!setback.HasValue) throw Refuse("Chamfer_setback: whether the corners are set back couldn't be read");
            return setback.Value;
        }
    }
}
