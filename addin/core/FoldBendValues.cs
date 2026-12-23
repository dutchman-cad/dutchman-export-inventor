using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>The surface under one bend face, in Inventor's centimeters: a cylinder when folded, a plane when flat.</summary>
    public sealed class FoldBendSurface
    {
        public bool Flat;
        public double[] Point;
        public double[] Direction; // the cylinder's axis, or the plane's normal
        public double Radius;
    }

    /// <summary>A straight edge of a bend face. NeighborNormal is null when the face beyond it isn't a plane.</summary>
    public sealed class FoldBendEdge
    {
        public double[] Start;
        public double[] End;
        public double[] NeighborNormal;
    }

    public sealed class FoldBendFace
    {
        public Func<FoldBendSurface> Surface;
        public Func<double[]> PointOnFace; // inside the face, not on its border
        public Func<IList<FoldBendEdge>> StraightEdges;
    }

    /// <summary>How to read one bend. Every member is called on its own, so one failure can't lose the others.</summary>
    public sealed class FoldBendSource
    {
        public Func<bool> Flat;
        public Func<IList<FoldBendFace>> Front;
        public Func<IList<FoldBendFace>> Back;
    }

    /// <summary>What one bend said at one moment: each value, or why it has none.</summary>
    public sealed class FoldBendReading
    {
        public const string FinishedPart = "finished_part";
        public const string BeforeFeature = "before_feature";
        public const string AfterFeature = "after_feature";
        private const string FlatHere = "the bend is flat here";
        private const double Parallel = 1e-8, SameCm = 1e-6, SameRadius = 1e-7, SameAngle = 1e-6;

        public readonly string State;
        public bool MatchedByPosition;
        private readonly Dictionary<string, object> _values = new Dictionary<string, object>();
        private readonly Dictionary<string, string> _failures = new Dictionary<string, string>();

        private FoldBendReading(string state) { State = state; }

        public static FoldBendReading Read(string state, Func<object> name, Func<FoldBendSource> source)
        {
            FoldBendReading r = new FoldBendReading(state);
            r.Keep("name", name);
            r.Keep("flat", delegate { return source().Flat(); });
            r.Keep("axis", delegate {
                FoldBendSurface c = Either(source(), delegate(IList<FoldBendFace> side) { return SideCylinder(side); });
                return new JObj().Add("point", Units.Point3Mm(c.Point[0], c.Point[1], c.Point[2]))
                    .Add("direction", Units.Vector3(c.Direction[0], c.Direction[1], c.Direction[2]));
            });
            r.Keep("front_edges", delegate { return EdgeValues(source().Front()); });
            r.Keep("back_edges", delegate { return EdgeValues(source().Back()); });
            r.Keep("angle_deg", delegate {
                return Units.RadToDeg(Either(source(), delegate(IList<FoldBendFace> side) { return SideAngle(side); }));
            });
            r.Keep("inner_radius_mm", delegate { return Units.CmToMm(InnerRadius(source())); });
            return r;
        }

        private void Keep(string field, Func<object> read)
        {
            try
            {
                object value = read();
                if (value == null) throw new InvalidOperationException("value is null");
                _values[field] = value;
            }
            catch (Exception ex) { _failures[field] = ex.Message; }
        }

        public object Value(string field)
        {
            string why;
            if (_failures.TryGetValue(field, out why)) throw new InvalidOperationException(why);
            return _values[field];
        }

        // The two sides of a bend share one axis and one angle, so either side can answer.
        private static T Either<T>(FoldBendSource source, Func<IList<FoldBendFace>, T> read)
        {
            string front;
            try { return read(source.Front()); }
            catch (Exception ex) { front = ex.Message; }
            try { return read(source.Back()); }
            catch (Exception ex)
            {
                throw new InvalidOperationException(ex.Message == front ? front
                    : "front faces: " + front + "; back faces: " + ex.Message);
            }
        }

        private static IList<FoldBendFace> NotEmpty(IList<FoldBendFace> side)
        {
            if (side == null || side.Count == 0) throw new InvalidOperationException("Inventor lists no faces for the bend");
            return side;
        }

        private static FoldBendSurface Cylinder(FoldBendFace face)
        {
            FoldBendSurface surface = face.Surface();
            if (surface.Flat) throw new InvalidOperationException(FlatHere);
            return surface;
        }

        // A cut can split one side into several faces; they must still be one cylinder.
        private static FoldBendSurface SideCylinder(IList<FoldBendFace> side)
        {
            FoldBendSurface first = null;
            foreach (FoldBendFace face in NotEmpty(side))
            {
                FoldBendSurface surface = Cylinder(face);
                if (first == null) first = surface;
                else if (!Coaxial(first, surface) || Math.Abs(first.Radius - surface.Radius) > SameRadius)
                    throw new InvalidOperationException("the bend's faces don't share one cylinder");
            }
            return first;
        }

        private static double InnerRadius(FoldBendSource source)
        {
            FoldBendSurface front = SideCylinder(source.Front()), back = SideCylinder(source.Back());
            if (!Coaxial(front, back) || Math.Abs(front.Radius - back.Radius) <= SameRadius)
                throw new InvalidOperationException("the bend's two sides aren't an inner and an outer cylinder on one axis");
            return Math.Min(front.Radius, back.Radius);
        }

        private static double SideAngle(IList<FoldBendFace> side)
        {
            double? shared = null;
            foreach (FoldBendFace face in NotEmpty(side))
            {
                double angle = FaceAngle(face);
                if (shared.HasValue && Math.Abs(shared.Value - angle) > SameAngle)
                    throw new InvalidOperationException("the bend's faces turn through different angles");
                shared = angle;
            }
            return shared.Value;
        }

        // The face runs from one bend line to the other, on the side where its inner point is.
        private static double FaceAngle(FoldBendFace face)
        {
            FoldBendSurface c = Cylinder(face);
            double[] zero = Radial(c, face.PointOnFace());
            double[] quarter = Cross(c.Direction, zero);
            List<double> lines = new List<double>();
            foreach (FoldBendEdge edge in BendLines(face, c))
            {
                double[] radial = Radial(c, edge.Start);
                double turn = Math.Atan2(Dot(radial, quarter), Dot(radial, zero));
                if (turn < 0) turn += 2 * Math.PI;
                if (turn <= SameAngle || 2 * Math.PI - turn <= SameAngle)
                    throw new InvalidOperationException("the face's inner point is on a bend line");
                if (!lines.Exists(delegate(double other) { return Math.Abs(other - turn) <= SameAngle; })) lines.Add(turn);
            }
            if (lines.Count != 2)
                throw new InvalidOperationException("a bend face has " + lines.Count + " bend lines, not two");
            return 2 * Math.PI - Math.Abs(lines[0] - lines[1]);
        }

        // Bend lines are the straight edges where the sheet goes on flat without a kink.
        // The side walls of cuts and the ends of the bend don't pass this test.
        private static List<FoldBendEdge> BendLines(FoldBendFace face, FoldBendSurface surface)
        {
            List<FoldBendEdge> lines = new List<FoldBendEdge>();
            foreach (FoldBendEdge edge in face.StraightEdges())
            {
                if (edge.NeighborNormal == null) continue;
                double[] normal = surface.Direction;
                if (!surface.Flat)
                {
                    double[] along = Unit(Minus(edge.End, edge.Start));
                    if (Math.Abs(Math.Abs(Dot(along, surface.Direction)) - 1) > Parallel) continue;
                    normal = Radial(surface, edge.Start);
                }
                if (Math.Abs(Math.Abs(Dot(normal, edge.NeighborNormal)) - 1) <= Parallel) lines.Add(edge);
            }
            return lines;
        }

        private static JArr EdgeValues(IList<FoldBendFace> side)
        {
            JArr result = new JArr();
            foreach (FoldBendFace face in NotEmpty(side))
                foreach (FoldBendEdge edge in BendLines(face, face.Surface()))
                    result.Add(new JObj().Add("start", Units.Point3Mm(edge.Start[0], edge.Start[1], edge.Start[2]))
                        .Add("end", Units.Point3Mm(edge.End[0], edge.End[1], edge.End[2])));
            if (result.Count == 0) throw new InvalidOperationException("no straight edge joins the bend to a flat face");
            return result;
        }

        private static bool Coaxial(FoldBendSurface a, FoldBendSurface b)
        {
            if (Math.Abs(Math.Abs(Dot(a.Direction, b.Direction)) - 1) > Parallel) return false;
            double[] off = Across(a, b.Point);
            return Math.Sqrt(Dot(off, off)) <= SameCm;
        }

        // The part of a point's offset from the axis that is square to the axis.
        private static double[] Across(FoldBendSurface c, double[] point)
        {
            double[] off = Minus(point, c.Point);
            double along = Dot(off, c.Direction);
            for (int k = 0; k < 3; k++) off[k] -= along * c.Direction[k];
            return off;
        }

        private static double[] Radial(FoldBendSurface c, double[] point) { return Unit(Across(c, point)); }
        private static double[] Minus(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
        private static double Dot(double[] a, double[] b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }
        private static double[] Cross(double[] a, double[] b)
        {
            return new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        }
        private static double[] Unit(double[] v)
        {
            double length = Math.Sqrt(Dot(v, v));
            if (!(length > 0)) throw new InvalidOperationException("a bend direction has no length");
            return new[] { v[0] / length, v[1] / length, v[2] / length };
        }
    }

    /// <summary>The bends of a refused unfold or refold, as source values.</summary>
    public static class FoldBendValues
    {
        /// <summary>Read the bends now, while the end of part stands where the exporter needed it anyway. Null when they can't be counted.</summary>
        public static List<FoldBendReading> See<T>(string state, Func<int> count, Func<int, T> item,
            Func<T, object> name, Func<T, FoldBendSource> source, Func<int, bool> matchedByPosition)
        {
            int length;
            try { length = count(); }
            catch (Exception) { return null; }
            List<FoldBendReading> seen = new List<FoldBendReading>();
            for (int i = 1; i <= length; i++)
            {
                int index = i;
                FoldBendReading reading = FoldBendReading.Read(state,
                    delegate { return name(item(index)); }, delegate { return source(item(index)); });
                reading.MatchedByPosition = matchedByPosition != null && matchedByPosition(index);
                seen.Add(reading);
            }
            return seen;
        }

        /// <summary>
        /// The bend to read before an unfold: the selected object when the part still lists it there,
        /// else the bend at the same place in the part's list, which the export's own check relies on too.
        /// </summary>
        public static T BendBefore<T>(T picked, int id, IList<T> partBends, out bool byPosition) where T : class
        {
            byPosition = !partBends.Contains(picked) && id >= 1 && id <= partBends.Count;
            return byPosition ? partBends[id - 1] : picked;
        }

        /// <summary>
        /// One entry per bend in Inventor's order. Positions come from what was seen during the
        /// feature's own read, else from the finished part. An angle or inner radius that couldn't be
        /// seen there (a flat bend has none) is read from the same bend in the finished part.
        /// </summary>
        public static JArr Values(Func<int> count, Func<int, object> name, Func<int, FoldBendSource> finished,
            IList<FoldBendReading> seen)
        {
            bool anySeen = seen != null && seen.Count > 0;
            int length;
            try { length = count(); }
            catch (Exception) { if (!anySeen) throw; length = 0; }
            // A later refold empties an unfold's list; then only what was seen earlier is left.
            bool onlySeen = length == 0 && anySeen;
            if (onlySeen) length = seen.Count;
            bool useSeen = anySeen && seen.Count == length;
            JArr result = new JArr();
            for (int i = 1; i <= length; i++)
            {
                int index = i;
                FoldBendReading last = null;
                Func<FoldBendReading> finishedPart = delegate {
                    if (last == null) last = FoldBendReading.Read(FoldBendReading.FinishedPart,
                        delegate { return null; }, delegate { return finished(index); });
                    return last;
                };
                FoldBendReading reading = useSeen ? seen[i - 1] : finishedPart();
                SourceValues bend = new SourceValues();
                bend.Read("name", delegate { return onlySeen ? reading.Value("name") : name(index); });
                bend.Read("positions_from", delegate { return reading.State; });
                if (reading.MatchedByPosition) bend.Read("matched_by_position", delegate { return true; });
                foreach (string field in new[] { "flat", "axis", "front_edges", "back_edges" })
                {
                    string key = field;
                    bend.Read(key, delegate { return reading.Value(key); });
                }
                foreach (string field in new[] { "angle_deg", "inner_radius_mm" })
                {
                    string key = field;
                    bend.Read(key, delegate {
                        try { return reading.Value(key); }
                        catch (Exception ex)
                        {
                            if (!useSeen || onlySeen) throw;
                            try { return finishedPart().Value(key); }
                            catch (Exception later) { throw new InvalidOperationException(ex.Message + "; finished part: " + later.Message); }
                        }
                    });
                }
                result.Add(bend.Build());
            }
            return result;
        }
    }
}
