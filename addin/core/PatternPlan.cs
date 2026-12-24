using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>One way to read a pattern's values: SolidCraft's parameters, or only where each copy stands.</summary>
    public sealed class PatternCandidate
    {
        public bool Circular;
        /// <summary>The parameters of one SolidCraft pattern; null when each copy needs a step of its own.</summary>
        public JObj Parameters;
        /// <summary>Where each copy stands, in SolidCraft's order; the first is the original.</summary>
        public Func<List<Motion>> Copies;

        public static PatternCandidate Native(JObj parameters, bool circular)
        {
            return new PatternCandidate { Circular = circular, Parameters = parameters,
                Copies = delegate { return PatternPlan.Copies(parameters, circular); } };
        }

        public static PatternCandidate Each(Func<List<Motion>> copies) { return new PatternCandidate { Copies = copies }; }
    }

    /// <summary>One direction of a rectangular pattern, as Inventor states it, in millimeters.</summary>
    public sealed class PatternRun
    {
        /// <summary>A straight direction, or null when the copies follow <see cref="Path"/>.</summary>
        public double[] Direction;
        public CurvePath Path;
        /// <summary>The length of the picked straight edge or line; 0 for an axis, which has none.</summary>
        public double StraightLength;
        public int Count;
        public double DistanceMm;
        /// <summary>Inventor's PatternSpacingTypeEnum name.</summary>
        public string Spacing;
        public bool MidPlane;
        public bool Natural = true;
        /// <summary>The start point on the path, or null when Inventor gives none.</summary>
        public double[] Start;
    }

    /// <summary>A circular pattern, as Inventor states it, in millimeters and degrees.</summary>
    public sealed class PatternRing
    {
        public double[] Origin, Axis;
        public int Count;
        public double AngleDeg;
        /// <summary>The angle runs from the first copy to the last, not from one copy to the next.</summary>
        public bool Fit;
        public bool MidPlane;
        public bool Natural = true;
        /// <summary>Whether the copies turn with the pattern; null when that couldn't be read.</summary>
        public bool? Turns;
        /// <summary>The axis comes from a round face or a circular edge, whose direction isn't stated.</summary>
        public bool AxisSenseUnknown;
    }

    /// <summary>What to write for a pattern.</summary>
    public sealed class PatternChoice
    {
        public PatternCandidate Candidate;
        /// <summary>The numbers of the copies to leave out. The original is 1.</summary>
        public List<int> Missing = new List<int>();
    }

    /// <summary>Decides what a pattern becomes. SolidCraft's rules are those of its pattern commands and their schemas.</summary>
    public static class PatternPlan
    {
        private const int MostCopies = 1000;

        // ---- SolidCraft's own placement ----

        /// <summary>SolidCraft's centered order: the original, one ahead, one behind, two ahead, and so on.</summary>
        public static double Slot(int index, string alignment, bool reversed)
        {
            double at = alignment == "center" ? (index % 2 == 0 ? -(index / 2) : (index + 1) / 2) : alignment == "left" ? -index : index;
            return reversed ? -at : at;
        }

        /// <summary>
        /// Where SolidCraft puts each copy, numbered as it numbers them: the original is 1, and the second
        /// direction advances before the first.
        /// </summary>
        public static List<Motion> Copies(JObj p, bool circular)
        {
            List<Motion> copies = new List<Motion>();
            if (circular)
            {
                JObj axis = (JObj)p.Get("axis");
                double[] origin = Three(axis.Get("origin")), dir = Three(axis.Get("dir"));
                int count = Convert.ToInt32(p.Get("count"));
                double step = RingStep(p);
                for (int i = 0; i < count; i++)
                    copies.Add(Motion.Turn(origin, dir, Slot(i, (string)p.Get("alignment"), true.Equals(p.Get("reversed"))) * step * Math.PI / 180));
                return copies;
            }
            List<Motion> second = Row(p, "2");
            foreach (Motion a in Row(p, "1"))
                foreach (Motion b in second) copies.Add(b.After(a));
            return copies;
        }

        // Degrees from one copy of a circular pattern to the next.
        private static double RingStep(JObj p)
        {
            int count = Convert.ToInt32(p.Get("count"));
            double angle = Convert.ToDouble(p.Get("angle"));
            return Math.Abs(angle - 360) < 1e-7 ? 360.0 / count : count > 1 ? angle / (count - 1) : 0;
        }

        private static List<Motion> Row(JObj p, string k)
        {
            List<Motion> row = new List<Motion>();
            if (p.Get("count" + k) == null) { row.Add(Motion.Identity); return row; }
            int count = Convert.ToInt32(p.Get("count" + k));
            double[] d = Three(p.Get("dir" + k));
            double step = (string)p.Get("distance" + k) == "count_extent"
                ? (count > 1 ? Convert.ToDouble(p.Get("extent" + k)) / (count - 1) : 0) : Convert.ToDouble(p.Get("spacing" + k));
            string alignment = (string)p.Get(k == "1" ? "alignment" : "alignment2");
            bool reversed = true.Equals(p.Get(k == "1" ? "reversed" : "reversed2"));
            for (int i = 0; i < count; i++) row.Add(Along(d, step * Slot(i, alignment, reversed)));
            return row;
        }

        private static Motion Along(double[] d, double by) { return Motion.Move(new[] { d[0] * by, d[1] * by, d[2] * by }); }

        private static double[] Three(object list)
        {
            JArr a = (JArr)list;
            return new[] { Convert.ToDouble(a[0]), Convert.ToDouble(a[1]), Convert.ToDouble(a[2]) };
        }

        // ---- rectangular ----

        /// <summary>
        /// Every reading of a rectangular pattern that its values allow, the most likely first.
        /// <paramref name="needs"/> gets what the values alone don't settle: then the faces of the copies must.
        /// </summary>
        /// <param name="orientation">Inventor's PatternOrientationEnum name, or null when it couldn't be read.</param>
        /// <param name="seedCenter">The middle of what is repeated, or null.</param>
        public static List<PatternCandidate> Rectangular(PatternRun first, PatternRun second, string orientation,
            double[] seedCenter, IList<string> needs)
        {
            CheckRun(first, "the first direction", needs);
            if (second != null) CheckRun(second, "the second direction", needs);
            if ((long)first.Count * (second == null ? 1 : second.Count) > MostCopies)
                throw new InvalidOperationException("pattern_count: more than " + MostCopies + " copies are not supported");
            List<PatternCandidate> found = new List<PatternCandidate>();
            if (first.Path == null && (second == null || second.Path == null))
            {
                // Along a straight line the copies face the same way whatever the orientation is.
                if (orientation != null && !Known(orientation)) throw new InvalidOperationException("pattern_orientation: " + orientation);
                foreach (JObj one in Straight(first))
                {
                    if (second == null) { found.Add(PatternCandidate.Native(Merge(one, null), false)); continue; }
                    foreach (JObj two in Straight(second)) found.Add(PatternCandidate.Native(Merge(one, two), false));
                }
                return found;
            }
            if (orientation == null) needs.Add("whether the copies turn with the path");
            else if (!Known(orientation)) throw new InvalidOperationException("pattern_orientation: " + orientation);
            string problem = null;
            foreach (bool turn in Turns(orientation))
            {
                bool turnFirst = turn && first.Path != null && orientation != "kAdjustToDirection2";
                bool turnSecond = turn && second != null && second.Path != null && orientation != "kAdjustToDirection1";
                if (turn && !turnFirst && !turnSecond && orientation == null) continue;
                List<List<Motion>> rows, across;
                try
                {
                    rows = Rows(first, turnFirst, seedCenter, ref problem);
                    across = second == null
                        ? new List<List<Motion>> { new List<Motion> { Motion.Identity } } : Rows(second, turnSecond, seedCenter, ref problem);
                }
                catch (InvalidOperationException ex)
                {
                    // Such as copies that turn along a path that leaves its plane. Copies that don't turn may still fit.
                    if (problem == null) problem = ex.Message;
                    continue;
                }
                foreach (List<Motion> r in rows)
                    foreach (List<Motion> a in across)
                    {
                        List<Motion> one = r, two = a;
                        found.Add(PatternCandidate.Each(delegate {
                            List<Motion> copies = new List<Motion>();
                            foreach (Motion x in one) foreach (Motion y in two) copies.Add(y.After(x));
                            return copies;
                        }));
                    }
            }
            if (found.Count == 0) throw new InvalidOperationException(problem ?? "pattern_path: no copy could be placed on the path");
            return found;
        }

        private static bool Known(string orientation)
        {
            return orientation == "kIdentical" || orientation == "kAdjustToDirection1" || orientation == "kAdjustToDirection2";
        }

        private static bool[] Turns(string orientation)
        {
            return orientation == null ? new[] { false, true } : new[] { orientation != "kIdentical" };
        }

        private static void CheckRun(PatternRun run, string which, IList<string> needs)
        {
            if (run.Count < 1 || run.Count > 10000) throw new InvalidOperationException("pattern_count: expected an integer from 1 to 10000");
            if (run.Spacing != "kDefault" && run.Spacing != "kFitted" && run.Spacing != "kFitToPathLength")
                throw new InvalidOperationException("RectangularPatternFeature: pattern_spacing_type: " + run.Spacing + " is not mapped");
            if (run.Spacing == "kFitToPathLength")
            {
                if (run.Path == null && !(run.StraightLength > 0))
                    throw new InvalidOperationException("RectangularPatternFeature: pattern_spacing_type: kFitToPathLength: the length of " + which + " could not be read");
                needs.Add("the spacing over the curve's length in " + which);
            }
            else if (!(run.DistanceMm > 0) || double.IsInfinity(run.DistanceMm))
                throw new InvalidOperationException("pattern_distance: expected a positive distance");
            if (run.Path != null) needs.Add("the start and the way along the path in " + which);
            if (run.MidPlane && run.Count > 1) needs.Add("the sides of the symmetric copies in " + which);
        }

        // A straight direction's own fields, without the direction's number.
        private static List<JObj> Straight(PatternRun run)
        {
            bool whole = run.Spacing != "kDefault";
            double distance = run.Spacing == "kFitToPathLength" ? run.StraightLength : run.DistanceMm;
            List<JObj> found = new List<JObj>();
            if (!run.MidPlane || run.Count == 1)
            {
                found.Add(ModelBuilder.PatternDirection(run.Direction, run.Count, distance / Units.CmToMmFactor, whole, run.Natural));
                return found;
            }
            // Not stated: whether a total covers both sides or each one, and which side gets the odd copy of an even count.
            foreach (double times in whole ? new[] { 1.0, 2.0 } : new[] { 1.0 })
                foreach (bool reversed in run.Count % 2 == 0 ? new[] { false, true } : new[] { false })
                    found.Add(ModelBuilder.PatternDirection(run.Direction, run.Count, times * distance / Units.CmToMmFactor, whole, run.Natural)
                        .Add("alignment", "center").Add("reversed", reversed));
            return found;
        }

        private static JObj Merge(JObj one, JObj two)
        {
            JObj p = new JObj();
            foreach (KeyValuePair<string, object> pair in one.Items)
                p.Add(pair.Key == "alignment" || pair.Key == "reversed" ? pair.Key : pair.Key + "1", pair.Value);
            if (two != null)
                foreach (KeyValuePair<string, object> pair in two.Items) p.Add(pair.Key + "2", pair.Value);
            return p;
        }

        // Where one direction puts its copies, for every start, way, and step its values allow.
        private static List<List<Motion>> Rows(PatternRun run, bool turn, double[] seedCenter, ref string problem)
        {
            List<List<Motion>> rows = new List<List<Motion>>();
            if (run.Path == null)
            {
                foreach (JObj straight in Straight(run)) rows.Add(Row(Merge(straight, null), "1"));
                return rows;
            }
            CurvePath path = run.Path;
            List<double> starts = new List<double>();
            if (run.Start != null) AddNew(starts, path.Nearest(run.Start));
            AddNew(starts, 0);
            if (!path.Closed) AddNew(starts, path.Length);
            if (seedCenter != null) AddNew(starts, path.Nearest(seedCenter));
            int gaps = Math.Max(1, run.Count - 1);
            List<double> steps = new List<double>();
            if (run.Spacing == "kDefault") AddNew(steps, run.DistanceMm);
            else
            {
                double whole = run.Spacing == "kFitted" ? run.DistanceMm : path.Length;
                if (run.Spacing == "kFitToPathLength" && path.Closed) AddNew(steps, whole / run.Count);
                AddNew(steps, whole / gaps);
                if (run.MidPlane) AddNew(steps, 2 * whole / gaps);
            }
            double[] normal = turn ? path.Normal() : null;
            foreach (double start in starts)
                foreach (double step in steps)
                    foreach (bool natural in new[] { run.Natural, !run.Natural })
                    {
                        try
                        {
                            double[] from = path.Point(start), along = normal == null ? null : path.Tangent(start);
                            List<Motion> row = new List<Motion> { Motion.Identity };
                            for (int i = 1; i < run.Count; i++)
                            {
                                double at = start + step * Slot(i, run.MidPlane ? "center" : null, !natural);
                                double[] to = path.Point(at);
                                Motion copy = Motion.Move(new[] { to[0] - from[0], to[1] - from[1], to[2] - from[2] });
                                if (normal != null)
                                {
                                    double[] t = path.Tangent(at);
                                    copy = copy.After(Motion.Turn(from, normal, Math.Atan2(Geo.Dot(normal, Geo.Cross(along, t)), Geo.Dot(along, t))));
                                }
                                row.Add(copy);
                            }
                            rows.Add(row);
                        }
                        catch (InvalidOperationException ex) { if (problem == null) problem = ex.Message; }
                    }
            return rows;
        }

        private static void AddNew(List<double> values, double value)
        {
            foreach (double known in values) if (Math.Abs(known - value) < 1e-9) return;
            values.Add(value);
        }

        // ---- circular ----

        /// <summary>
        /// Every reading of a circular pattern that its values allow, the most likely first. The faces only
        /// suggest where a copy that doesn't turn was placed by; <see cref="Choose"/> still checks every copy.
        /// </summary>
        public static List<PatternCandidate> Circular(PatternRing ring, double[] seedCenter, IList<string> needs,
            IList<FaceMark> seed, IList<FaceMark> made)
        {
            int n = ring.Count;
            if (n < 2 || n > MostCopies) throw new InvalidOperationException("pattern_count: invalid circular count");
            double angle = ring.AngleDeg;
            bool natural = ring.Natural;
            if (double.IsNaN(angle) || Math.Abs(angle) < 1e-9 || Math.Abs(angle) > 360 + 1e-7)
                throw new InvalidOperationException("pattern_angle: overlapping or invalid angular range");
            if (angle < 0)
            {
                angle = -angle;
                natural = !natural;
                needs.Add("the way a negative angle turns");
            }
            // A full turn has no duplicate endpoint in SolidCraft.
            bool full = Math.Abs((ring.Fit ? angle : angle * n) - 360) < 1e-7;
            bool middle = ring.MidPlane && !full;
            List<double> spans = new List<double>();
            spans.Add(full ? 360 : ring.Fit ? angle : angle * (n - 1));
            if (middle)
            {
                needs.Add("the sides of the symmetric copies");
                // Not stated: whether the angle covers both sides or each one.
                if (ring.Fit) spans.Add(2 * angle);
            }
            if (ring.AxisSenseUnknown && !full) needs.Add("the way around the round face or edge");
            // From here on, 360 degrees would mean a full turn to SolidCraft, with other places for the copies.
            if (!full) spans.RemoveAll(delegate(double s) { return s >= 360 - 1e-7; });
            if (spans.Count == 0) throw new InvalidOperationException("pattern_angle: overlapping or invalid angular range");
            if (!ring.Turns.HasValue) needs.Add("whether the copies turn");
            bool bothWays = !full && (ring.AxisSenseUnknown || middle && n % 2 == 0);
            List<PatternCandidate> found = new List<PatternCandidate>();
            foreach (bool turns in ring.Turns.HasValue ? new[] { ring.Turns.Value } : new[] { true, false })
                foreach (double span in spans)
                    foreach (bool way in bothWays ? new[] { natural, !natural } : new[] { natural })
                    {
                        JObj p = new JObj().Add("axis", new JObj()
                                .Add("origin", new JArr(Units.Clean(ring.Origin[0]), Units.Clean(ring.Origin[1]), Units.Clean(ring.Origin[2])))
                                .Add("dir", Units.Vector3(ring.Axis[0], ring.Axis[1], ring.Axis[2])))
                            .Add("count", n).Add("angle", Units.Clean(span)).Add("reversed", !way);
                        if (middle) p.Add("alignment", "center");
                        if (turns) { found.Add(PatternCandidate.Native(p, true)); continue; }
                        foreach (double[] point in BasePoints(p, seedCenter, seed, made))
                        {
                            double[] from = point;
                            found.Add(PatternCandidate.Each(delegate {
                                List<Motion> copies = new List<Motion>();
                                foreach (Motion turned in Copies(p, true))
                                {
                                    double[] to = turned.Point(from);
                                    copies.Add(Motion.Move(new[] { to[0] - from[0], to[1] - from[1], to[2] - from[2] }));
                                }
                                return copies;
                            }));
                        }
                    }
            if (ring.Turns.HasValue && !ring.Turns.Value) needs.Add("the point that copies which don't turn are placed by");
            if (found.Count == 0) throw new InvalidOperationException("pattern_orientation: the base point of copies that don't turn could not be read");
            return found;
        }

        // A copy that doesn't turn moves by the way its base point goes around the axis. Inventor's base point
        // isn't read, so this works back from the faces: which point would move the original onto a face like it?
        private static List<double[]> BasePoints(JObj ring, double[] seedCenter, IList<FaceMark> seed, IList<FaceMark> made)
        {
            List<double[]> points = new List<double[]>();
            if (seedCenter != null) points.Add(seedCenter);
            if (seed == null || made == null || seed.Count == 0) return points;
            JObj axis = (JObj)ring.Get("axis");
            double[] origin = Three(axis.Get("origin")), k = Motion.Unit(Three(axis.Get("dir")), "pattern_axis");
            double half = Slot(1, (string)ring.Get("alignment"), true.Equals(ring.Get("reversed"))) * RingStep(ring) * Math.PI / 360;
            if (Math.Abs(Math.Sin(half)) < 1e-9) return points;
            double cot = Math.Cos(half) / Math.Sin(half);
            double[] at = seed[0].Middle();
            foreach (FaceMark face in made)
            {
                if (points.Count >= 200) break;
                if (!seed[0].Alike(face)) continue;
                double[] to = face.Middle(), d = { to[0] - at[0], to[1] - at[1], to[2] - at[2] };
                if (Math.Sqrt(Geo.Dot(d, d)) < PatternProof.Tolerance || Math.Abs(Geo.Dot(d, k)) > PatternProof.Tolerance) continue;
                double[] square = Geo.Cross(k, d), point = new double[3];
                for (int a = 0; a < 3; a++) point[a] = origin[a] - (d[a] + cot * square[a]) / 2;
                points.Add(point);
            }
            return points;
        }

        // ---- sketch points ----

        /// <summary>
        /// Whether a feature is a sketch-driven pattern. The Inventor 2016 interface has no name for its type, so
        /// there it is a bare number, and only its own members tell.
        /// </summary>
        public static bool SketchDriven(string typeName, Func<string, bool> has)
        {
            if (typeName == "SketchDrivenPatternFeature") return true;
            if (string.IsNullOrEmpty(typeName) || !(char.IsDigit(typeName[0]) || typeName[0] == '-')) return false;
            return has("PatternElements") && has("ReferencePoint");
        }

        /// <summary>One copy at each point, moved by its distance from the reference point.</summary>
        public static PatternCandidate Points(IList<double[]> points, double[] reference, IList<string> needs)
        {
            if (reference == null) throw new InvalidOperationException("pattern_reference_point: could not be read");
            List<Motion> copies = new List<Motion> { Motion.Identity };
            List<double[]> seen = new List<double[]> { reference };
            foreach (double[] p in points)
            {
                bool known = false;
                foreach (double[] q in seen) known |= Motion.Distance(p, q) <= 1e-5;
                if (known) continue; // the original's own point, or one drawn twice
                seen.Add(p);
                copies.Add(Motion.Move(new[] { p[0] - reference[0], p[1] - reference[1], p[2] - reference[2] }));
            }
            if (copies.Count == 1) throw new InvalidOperationException("pattern_points: the sketch has no point besides the reference point");
            if (copies.Count > MostCopies) throw new InvalidOperationException("pattern_count: more than " + MostCopies + " copies are not supported");
            needs.Add("the sketch points that have a copy");
            return PatternCandidate.Each(delegate { return copies; });
        }

        /// <summary>One reading for each choice of points that has a copy to make.</summary>
        public static List<PatternCandidate> PointChoices(IList<IList<double[]>> choices, double[] reference, IList<string> needs)
        {
            List<PatternCandidate> found = new List<PatternCandidate>();
            string problem = "pattern_points: the sketch has no point";
            foreach (IList<double[]> points in choices)
            {
                List<string> own = new List<string>();
                try { found.Add(Points(points, reference, own)); }
                catch (InvalidOperationException ex) { problem = ex.Message; continue; }
                foreach (string need in own) if (!needs.Contains(need)) needs.Add(need);
            }
            if (found.Count == 0) throw new InvalidOperationException(problem);
            return found;
        }

        // ---- the decision ----

        /// <summary>
        /// The reading that Inventor's own copies show. Without a need for that, the first reading stands when
        /// the faces say nothing, once <paramref name="unshown"/> has checked it and named its missing copies.
        /// </summary>
        /// <param name="facesUnread">Why the faces could not be read, or null.</param>
        public static PatternChoice Choose(IList<PatternCandidate> candidates, IList<string> needs, IList<FaceMark> seed,
            IList<FaceMark> made, string facesUnread, bool[] suppressed, Func<PatternCandidate, List<int>> unshown)
        {
            if (candidates.Count == 0) throw new InvalidOperationException("pattern_geometry: no copy could be placed");
            int gone = 0;
            foreach (bool s in suppressed) if (s) gone++;
            PatternFinding first = null;
            string why = facesUnread;
            if (facesUnread == null)
                foreach (PatternCandidate candidate in candidates)
                {
                    PatternFinding finding = PatternProof.Compare(seed, made, candidate.Copies(), gone, first != null);
                    if (finding.Fit == PatternFit.Proven) return new PatternChoice { Candidate = candidate, Missing = finding.Missing };
                    if (first == null) first = finding;
                }
            if (first != null) why = first.Why;
            if (needs.Count > 0)
                throw new InvalidOperationException("pattern_unproven: the faces of the copies don't show "
                    + string.Join(", ", new List<string>(needs).ToArray()) + ": " + why);
            if (first != null && first.Fit == PatternFit.Elsewhere) throw new InvalidOperationException("pattern_faces: " + why);
            return new PatternChoice { Candidate = candidates[0], Missing = unshown(candidates[0]) };
        }

        /// <summary>
        /// Whether a mirror copies the very same shape. Without a need, only faces that contradict it refuse it.
        /// </summary>
        public static void Mirror(double[] origin, double[] normal, IList<string> needs, IList<FaceMark> seed,
            IList<FaceMark> made, string facesUnread)
        {
            PatternFinding finding = null;
            if (facesUnread == null)
            {
                finding = PatternProof.Compare(seed, made, new[] { Motion.Identity, Motion.Reflect(origin, normal) }, 0, false);
                if (finding.Fit == PatternFit.Proven) return;
            }
            string why = finding == null ? facesUnread : finding.Why;
            if (needs.Count > 0)
                throw new InvalidOperationException("Mirror_unproven: the mirrored faces don't show "
                    + string.Join(", ", new List<string>(needs).ToArray()) + ": " + why);
            if (finding != null && finding.Fit == PatternFit.Elsewhere) throw new InvalidOperationException("Mirror_faces: " + why);
        }

        /// <summary>
        /// The missing copies of a straight pattern whose faces show nothing: the original's bounds must keep every
        /// copy apart, and only one direction's copies have a known order in Inventor.
        /// </summary>
        /// <param name="min">The original's lowest corner in millimeters, or null.</param>
        public static List<int> Unshown(PatternCandidate candidate, double[] min, double[] max, bool[] suppressed)
        {
            JObj p = candidate.Parameters;
            if (p == null) throw new InvalidOperationException("pattern_unproven: the faces of the copies show no position");
            if (min == null || max == null) throw new InvalidOperationException("pattern_geometry: the bounds of the original could not be read");
            PatternCompatibility.Separate(min, max, p, candidate.Circular);
            object second = candidate.Circular ? null : p.Get("count2");
            List<int> missing = new List<int>();
            foreach (object number in ModelBuilder.PatternSkips(suppressed,
                Convert.ToInt32(p.Get(candidate.Circular ? "count" : "count1")), second == null ? 1 : Convert.ToInt32(second)))
                missing.Add(Convert.ToInt32(number));
            return missing;
        }

        /// <summary>A count that Inventor gives as a number with a fraction.</summary>
        public static int WholeCount(double count)
        {
            if (double.IsNaN(count) || count < 1 || count > 10000 || count != Math.Truncate(count))
                throw new InvalidOperationException("pattern_count: expected an integer from 1 to 10000");
            return (int)count;
        }

        // ---- what is repeated ----

        private static readonly string[] Repeatable = { "ExtrudeFeature", "RevolveFeature", "HoleFeature", "FilletFeature",
            "ChamferFeature", "SweepFeature", "LoftFeature", "RibFeature", "CoilFeature", "ThreadFeature" };
        private static readonly string[] Copying = { "RectangularPatternFeature", "CircularPatternFeature",
            "SketchDrivenPatternFeature", "MirrorFeature" };

        /// <summary>
        /// The names of the SolidCraft steps that make the repeated features. A hole feature with several holes is
        /// one step for each of them there.
        /// </summary>
        /// <param name="label">"pattern_features" or "Mirror_features", to start a refusal with.</param>
        /// <param name="split">Patterns written as more than one step.</param>
        public static JArr Sources(string label, IList<string> names, IList<string> types, JArr timeline,
            ICollection<string> split, IList<string> needs)
        {
            JArr steps = new JArr();
            for (int i = 0; i < names.Count; i++)
            {
                string name = names[i], type = types[i];
                bool copying = Array.IndexOf(Copying, type) >= 0;
                if (!copying && Array.IndexOf(Repeatable, type) < 0)
                    throw new InvalidOperationException(label + ": repeated " + type + " is not supported yet: no exact replay path");
                // SolidCraft keeps the hand of a repeated thread, which a reflection turns around.
                if (type == "ThreadFeature" && label.StartsWith("Mirror", StringComparison.Ordinal))
                    throw new InvalidOperationException(label + ": repeated ThreadFeature is not supported yet: the hand of a mirrored thread is unknown");
                JObj item = Source(label, name, timeline);
                string kind = Convert.ToString(item.Get("kind"));
                if (copying)
                {
                    // SolidCraft repeats only the copies such a step made. That is the same as repeating all of
                    // it only when the originals are repeated too.
                    JObj p = kind == "mirror" ? item : item.Get("parameters") as JObj;
                    JArr originals = p == null ? null : p.Get("features") as JArr;
                    bool all = originals != null && !split.Contains(name);
                    if (all)
                        foreach (object original in originals)
                            all &= steps.Contains(original) || names.Contains(Convert.ToString(original));
                    if (!all)
                        throw new InvalidOperationException(label + ": repeating " + name + " is not supported yet: SolidCraft repeats only its copies, without their original");
                    needs.Add("what repeating " + name + " copies");
                }
                if (kind == "rib" || kind == "web")
                {
                    // SolidCraft builds a rib again at each copy, against the walls there.
                    if (Convert.ToString(item.Get("direction")) == "normal" && !true.Equals(item.Get("symmetric")))
                        throw new InvalidOperationException(label + ": repeating " + name + " is not supported yet: SolidCraft up to 0.69 can build a copy of a one-sided rib on the other side of its sketch");
                    needs.Add("that each copy of " + name + " ends on walls like the original's");
                }
                JArr positions = kind == "hole" ? item.Get("positions") as JArr : null;
                if (positions != null && positions.Count > 1)
                    for (int k = 1; k <= positions.Count; k++) steps.Add(name + "_" + k);
                else steps.Add(name);
            }
            return steps;
        }

        private static JObj Source(string label, string name, JArr timeline)
        {
            JObj found = null;
            int matches = 0;
            foreach (object entry in timeline)
            {
                JObj item = entry as JObj;
                if (item == null || Convert.ToString(item.Get("name")) != name) continue;
                if (Convert.ToString(item.Get("kind")) == "unsupported" || true.Equals(item.Get("suppressed")))
                    throw new InvalidOperationException(label + ": " + name + " is not supported yet: source is refused or suppressed");
                found = item;
                matches++;
            }
            if (matches != 1)
                throw new InvalidOperationException(label + ": " + name + " is not supported yet: source must be exported once before it is repeated");
            return found;
        }

        /// <summary>
        /// A repeated fillet or chamfer needs the feature it rounds repeated with it.
        /// <paramref name="beside"/> lists, for each face it made, the features that made the faces next to it.
        /// </summary>
        public static void Blend(string label, string blend, IList<IList<string>> beside, IList<string> names)
        {
            if (beside.Count == 0) throw new InvalidOperationException(label + ": the faces of " + blend + " could not be read, so the feature it rounds is unknown");
            bool any = false;
            foreach (IList<string> makers in beside)
            {
                string other = null;
                bool repeated = false;
                foreach (string maker in makers)
                {
                    if (maker == blend) continue;
                    if (names.Contains(maker)) repeated = true; else other = maker;
                }
                // A corner patch can touch only the fillet's own faces.
                if (repeated) any = true;
                else if (other != null)
                    throw new InvalidOperationException(label + ": " + blend + " rounds " + other + ", which is not repeated with it");
            }
            if (!any) throw new InvalidOperationException(label + ": the feature that " + blend + " rounds is not repeated with it");
        }

        // ---- what is written ----

        /// <summary>
        /// The model's steps. One SolidCraft pattern where there is one, otherwise a pattern of two for each
        /// copy. Empty when every copy is suppressed.
        /// </summary>
        public static List<JObj> Steps(PatternChoice choice, string name, bool suppressed, bool bodies, JArr sources,
            Func<string> nextId, Func<string, bool> nameTaken)
        {
            List<JObj> steps = new List<JObj>();
            List<Motion> copies = choice.Candidate.Copies();
            if (choice.Missing.Count >= copies.Count - 1) return steps;
            if (choice.Candidate.Parameters != null)
            {
                JObj p = new JObj().Add("join", !bodies);
                foreach (KeyValuePair<string, object> pair in choice.Candidate.Parameters.Items) p.Add(pair.Key, pair.Value);
                if (choice.Missing.Count > 0)
                {
                    JArr skip = new JArr();
                    foreach (int number in choice.Missing) skip.Add(number);
                    p.Add("skip", skip);
                }
                steps.Add(ModelBuilder.Pattern(nextId(), name, suppressed, choice.Candidate.Circular, bodies, sources, p));
                return steps;
            }
            // Every step is worked out before the first gets an id, so a refusal leaves nothing behind.
            List<KeyValuePair<bool, JObj>> singles = new List<KeyValuePair<bool, JObj>>();
            for (int k = 1; k < copies.Count; k++)
            {
                if (choice.Missing.Contains(k + 1)) continue;
                bool circular;
                JObj single = copies[k].SingleCopy(out circular);
                singles.Add(new KeyValuePair<bool, JObj>(circular, single));
            }
            int number2 = 1;
            foreach (KeyValuePair<bool, JObj> single in singles)
            {
                string own = name;
                if (steps.Count > 0) do { own = name + " (" + ++number2 + ")"; } while (nameTaken(own));
                JObj p = new JObj().Add("join", !bodies);
                foreach (KeyValuePair<string, object> pair in single.Value.Items) p.Add(pair.Key, pair.Value);
                JArr repeated = new JArr();
                repeated.AddRange(sources);
                steps.Add(ModelBuilder.Pattern(nextId(), own, suppressed, single.Key, bodies, repeated, p));
            }
            return steps;
        }
    }
}
