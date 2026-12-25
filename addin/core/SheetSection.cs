using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>A cylindrical face as Inventor shows it, in millimeters.</summary>
    public sealed class SheetCylinder
    {
        public double[] Point, Axis, Inside; // a point on the axis, its direction, and a point on the face
        public double Radius;
        public List<double[]> Vertices = new List<double[]>();
        public List<double[]> Rims = new List<double[]>(); // the centers of its full-circle edges
        public bool Square = true; // every edge is a straight line, a circular arc, or a full circle
    }

    /// <summary>A flat face, in millimeters. The normal's sign says nothing.</summary>
    public sealed class SheetPlane
    {
        public double[] Point, Normal;
        public List<double[]> Vertices = new List<double[]>();
        public List<double[][]> Segments = new List<double[][]>(); // its straight edges
        public bool Straight = true; // it has no other edges
    }

    /// <summary>The faces a feature made, or the faces of a body.</summary>
    public sealed class SheetFaces
    {
        public List<SheetCylinder> Cylinders = new List<SheetCylinder>();
        public List<SheetPlane> Planes = new List<SheetPlane>();
        public int Others; // neither flat nor cylindrical

        /// <summary>Add a face unless it is there already: a feature and its bend can both list it.</summary>
        public void Add(SheetPlane face)
        {
            if (!Planes.Exists(delegate(SheetPlane p) { return SameCorners(p.Vertices, face.Vertices); })) Planes.Add(face);
        }

        public void Add(SheetCylinder face)
        {
            if (!Cylinders.Exists(delegate(SheetCylinder c) {
                return Math.Abs(c.Radius - face.Radius) < SheetSection.Tol && SheetSection.Distance(c.Inside, face.Inside) < SheetSection.Tol; }))
                Cylinders.Add(face);
        }

        private static bool SameCorners(List<double[]> a, List<double[]> b)
        {
            if (a.Count != b.Count || a.Count == 0) return false;
            return a.TrueForAll(delegate(double[] p) {
                return b.Exists(delegate(double[] q) { return SheetSection.Distance(p, q) < SheetSection.Tol; }); });
        }
    }

    /// <summary>A straight edge and its two flat faces, as they were before the feature.</summary>
    public sealed class SheetEdge
    {
        public double[] A, B;
        public SheetPlane First, Second;
        public JArr Pick; // the point the export picks it by; the middle when null

        public double Length { get { return SheetSection.Length(SheetSection.Minus(B, A)); } }
    }

    /// <summary>One bend of a chain and the flat wall after it.</summary>
    public sealed class MeasuredBend
    {
        public double Radius, Angle;   // inner radius in mm, radians
        public double Wall;            // the flat length after the bend
        public double Before, After;   // how far the wall runs past the bend's two ends
        public double[] From, To;      // unit normals of the sheet before and after the bend, away from the bend's axis
        public double[] StartLo, StartHi, EndLo, EndHi; // inner skin: ends of the bend's first and last line
        public double[] Out;           // unit direction the wall runs in
        public double[] FarLo, FarHi;  // inner skin: ends of the wall's far edge

        /// <summary>The height from the outer corner that SolidCraft calls "outer".</summary>
        public double OuterHeight(double thickness)
        {
            return Wall + (Radius + thickness) * Math.Tan(Angle / 2);
        }
    }

    /// <summary>What a feature built on one edge.</summary>
    public sealed class MeasuredWall
    {
        public SheetEdge Edge;
        public double[] Along;   // from edge.A to edge.B
        public double[] Outward; // away from the sheet, in its plane
        public double[] Normal;  // out of the picked face
        public double Offset;    // where the first bend starts, measured outward from the edge
        public double Lo, Hi;    // the bend's two ends along the edge
        public bool TowardPick;  // it folds over the picked face's side
        public bool CornerLo, CornerHi; // that end is a mitered corner with another flange

        /// <summary>How much of the edge the bend leaves free at each end. What a mitered corner takes isn't free.</summary>
        public double FreeLo { get { return CornerLo ? 0 : Math.Max(0, Lo); } }
        public double FreeHi { get { return CornerHi ? 0 : Math.Max(0, Edge.Length - Hi); } }
        public List<MeasuredBend> Bends = new List<MeasuredBend>();
    }

    /// <summary>
    /// Reads flanges, hems, contour flanges, and folds back from the faces they left. The words of two programs
    /// for "height", "position", or "width" need not agree; the finished faces are the same for both. Everything
    /// that is not a chain of round bends and rectangular walls is refused with what was measured.
    /// </summary>
    public static class SheetSection
    {
        public const double Tol = 1e-4;      // mm
        public const double AngleTol = 1e-6; // radians

        public static double[] Minus(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
        public static double[] Plus(double[] a, double[] b, double times)
        {
            return new[] { a[0] + b[0] * times, a[1] + b[1] * times, a[2] + b[2] * times };
        }
        public static double Length(double[] v) { return Math.Sqrt(Geo.Dot(v, v)); }
        public static double Distance(double[] a, double[] b) { return Length(Minus(a, b)); }
        public static bool Parallel(double[] a, double[] b) { return Length(Geo.Cross(a, b)) < AngleTol; }
        public static bool Finite(double[] v)
        {
            if (v == null || v.Length != 3) return false;
            foreach (double n in v) if (Double.IsNaN(n) || Double.IsInfinity(n)) return false;
            return true;
        }

        public static string Mm(double v)
        {
            return Math.Round(v, 4).ToString(System.Globalization.CultureInfo.InvariantCulture) + " mm";
        }

        public static string Degrees(double radians)
        {
            return Math.Round(radians * 180 / Math.PI, 4).ToString(System.Globalization.CultureInfo.InvariantCulture) + " degrees";
        }

        internal static InvalidOperationException Refuse(string why)
        {
            return new InvalidOperationException("SheetSection: " + why);
        }

        /// <summary>The angle from a to b, counterclockwise about the axis, in [0, 2 pi).</summary>
        private static double Turn(double[] axis, double[] a, double[] b)
        {
            double angle = Math.Atan2(Geo.Dot(axis, Geo.Cross(a, b)), Geo.Dot(a, b));
            return angle < 0 ? angle + 2 * Math.PI : angle;
        }

        // One skin of a bend: it runs counterclockwise about the axis from Start by Sweep.
        private sealed class Skin
        {
            public double[] Start, End;
            public double Sweep, Lo, Hi;
        }

        private static Skin ReadSkin(SheetCylinder face, double[] origin, double[] axis)
        {
            if (!face.Square || face.Rims.Count != 0 || face.Vertices.Count != 4)
                throw Corners(face);
            var ends = new List<double[]>();
            var spans = new List<List<double>>();
            foreach (double[] vertex in face.Vertices)
            {
                double[] d = Minus(vertex, origin);
                double along = Geo.Dot(d, axis);
                double[] radial = Plus(d, axis, -along);
                if (Math.Abs(Length(radial) - face.Radius) > Tol) throw Corners(face);
                radial = Geo.Normalize(radial);
                int found = ends.FindIndex(delegate(double[] e) { return Distance(e, radial) * face.Radius < Tol; });
                if (found < 0) { found = ends.Count; ends.Add(radial); spans.Add(new List<double>()); }
                spans[found].Add(along);
            }
            if (ends.Count != 2 || spans[0].Count != 2) throw Corners(face);
            foreach (List<double> span in spans) span.Sort();
            if (Math.Abs(spans[0][0] - spans[1][0]) > Tol || Math.Abs(spans[0][1] - spans[1][1]) > Tol
                || spans[0][1] - spans[0][0] <= Tol)
                throw Refuse("a bend's ends are not square to its axis");
            double[] inside = Minus(face.Inside, origin);
            inside = Geo.Normalize(Plus(inside, axis, -Geo.Dot(inside, axis)));
            double sweep = Turn(axis, ends[0], ends[1]), point = Turn(axis, ends[0], inside);
            bool forward = point < sweep;
            return new Skin
            {
                Start = forward ? ends[0] : ends[1], End = forward ? ends[1] : ends[0],
                Sweep = forward ? sweep : 2 * Math.PI - sweep, Lo = spans[0][0], Hi = spans[0][1]
            };
        }

        private static InvalidOperationException Corners(SheetCylinder face)
        {
            return Refuse("a bend face of radius " + Mm(face.Radius) + " has " + face.Vertices.Count
                + " corners, not the four of a square bend");
        }

        /// <summary>A bend: an inner and an outer cylinder on one axis, a thickness apart.</summary>
        public sealed class Pair
        {
            internal double[] Center, Axis, Start, End;
            internal double Lo, Hi;
            public double Radius, Angle;
            public bool Used;
            internal double Thickness;

            // The end's radial direction, and the direction the sheet runs into the bend there.
            internal double[] Radial(bool atStart) { return atStart ? Start : End; }
            internal double[] Into(bool atStart)
            {
                return atStart ? Geo.Cross(Axis, Start) : Geo.Negate(Geo.Cross(Axis, End));
            }
            internal double[] Inner(bool atStart) { return Plus(Center, Radial(atStart), Radius); }
            internal double[] Outer(bool atStart) { return Plus(Center, Radial(atStart), Radius + Thickness); }
        }

        /// <summary>Every bend among the faces whose axis runs along the direction. A cylinder along it that is no bend is refused.</summary>
        public static List<Pair> Bends(SheetFaces faces, double[] along, double thickness)
        {
            var left = new List<SheetCylinder>();
            foreach (SheetCylinder c in faces.Cylinders)
                if (Parallel(Geo.Normalize(c.Axis), along)) left.Add(c);
            var pairs = new List<Pair>();
            while (left.Count > 0)
            {
                SheetCylinder first = left[0];
                left.RemoveAt(0);
                double[] axis = Geo.Normalize(first.Axis);
                List<SheetCylinder> same = left.FindAll(delegate(SheetCylinder c) {
                    double[] d = Minus(c.Point, first.Point);
                    return Length(Plus(d, axis, -Geo.Dot(d, axis))) < Tol; });
                if (same.Count != 1)
                    throw Refuse(same.Count == 0
                        ? "a cylinder of radius " + Mm(first.Radius) + " has no second skin on its axis"
                        : "a bend is in several pieces, or a hole shares its axis");
                left.Remove(same[0]);
                SheetCylinder inner = first.Radius < same[0].Radius ? first : same[0], outer = inner == first ? same[0] : first;
                if (Math.Abs(outer.Radius - inner.Radius - thickness) > Tol)
                    throw Refuse("radii " + Mm(inner.Radius) + " and " + Mm(outer.Radius) + " are not a sheet thickness of "
                        + Mm(thickness) + " apart");
                Skin a = ReadSkin(inner, first.Point, axis), b = ReadSkin(outer, first.Point, axis);
                if (Distance(a.Start, b.Start) * outer.Radius > Tol || Distance(a.End, b.End) * outer.Radius > Tol
                    || Math.Abs(a.Lo - b.Lo) > Tol || Math.Abs(a.Hi - b.Hi) > Tol || Math.Abs(a.Sweep - b.Sweep) > 1e-3)
                    throw Refuse("the two skins of a bend cover different pieces");
                pairs.Add(new Pair { Center = first.Point, Axis = axis, Start = a.Start, End = a.End, Lo = a.Lo, Hi = a.Hi,
                    Radius = inner.Radius, Angle = a.Sweep, Thickness = thickness });
            }
            return pairs;
        }

        /// <summary>
        /// The direction out of the picked big face. Of an edge's two faces one is the sheet's narrow side, exactly
        /// one thickness deep; the picked face's normal is the way from the narrow side's far edge to the picked one.
        /// </summary>
        public static double[] PickedNormal(SheetEdge edge, double thickness, out SheetPlane big)
        {
            double[] u = Geo.Normalize(Minus(edge.B, edge.A));
            double[] first = Reach(edge, u, edge.First), second = Reach(edge, u, edge.Second);
            bool firstThin = Math.Abs(Length(first) - thickness) < Tol, secondThin = Math.Abs(Length(second) - thickness) < Tol;
            if (firstThin == secondThin)
                throw Refuse(firstThin ? "both faces at the edge are one thickness deep, so its big face is unknown"
                    : "neither face at the edge is one thickness deep: " + Mm(Length(first)) + " and " + Mm(Length(second)));
            big = firstThin ? edge.Second : edge.First;
            double[] normal = Geo.Normalize(Geo.Negate(firstThin ? first : second));
            if (!Parallel(normal, Geo.Normalize(big.Normal))) throw Refuse("the sheet's edge is not square to its face");
            return normal;
        }

        // The farthest a face reaches from the edge, square to it.
        private static double[] Reach(SheetEdge edge, double[] u, SheetPlane face)
        {
            if (face == null) throw Refuse("a face at the edge is not flat");
            double[] best = new double[3];
            foreach (double[] v in face.Vertices)
            {
                double[] d = Minus(v, edge.A);
                d = Plus(d, u, -Geo.Dot(d, u));
                if (Length(d) > Length(best)) best = d;
            }
            return best;
        }

        private sealed class Joint { public Pair Bend; public bool AtStart; public double Distance; }

        // The ends of unused bends that carry on a sheet whose inner and outer skins pass through the two points
        // and which runs along the direction.
        private static Joint Next(IList<Pair> pairs, double[] skinA, double[] skinB, double[] way, double[] along,
            double[] origin, double lo, double hi)
        {
            Joint best = null;
            foreach (Pair pair in pairs)
            {
                if (pair.Used || !Parallel(pair.Axis, along)) continue;
                foreach (bool atStart in new[] { true, false })
                {
                    if (Distance(pair.Into(atStart), way) > AngleTol * 10) continue;
                    double[] a = pair.Inner(atStart), b = pair.Outer(atStart);
                    if (!(On(a, skinA, way, along) && On(b, skinB, way, along)) && !(On(a, skinB, way, along) && On(b, skinA, way, along))) continue;
                    double s = Geo.Dot(Minus(a, skinA), way);
                    if (s < -Tol) continue;
                    double[] span = Span(pair, along, origin);
                    if (Math.Abs(span[0] - lo) > Tol || Math.Abs(span[1] - hi) > Tol) continue;
                    if (best == null || s < best.Distance) best = new Joint { Bend = pair, AtStart = atStart, Distance = s };
                }
            }
            return best;
        }

        // Whether a point lies in the plane through skin spanned by the two directions.
        private static bool On(double[] point, double[] skin, double[] way, double[] along)
        {
            return Math.Abs(Geo.Dot(Minus(point, skin), Geo.Cross(way, along))) < Tol;
        }

        private static double[] Span(Pair pair, double[] along, double[] origin)
        {
            double a = Geo.Dot(Minus(Plus(pair.Center, pair.Axis, pair.Lo), origin), along);
            double b = Geo.Dot(Minus(Plus(pair.Center, pair.Axis, pair.Hi), origin), along);
            return a < b ? new[] { a, b } : new[] { b, a };
        }

        /// <summary>What the feature built on each edge. Every bend the feature made must belong to one of them.</summary>
        public static List<MeasuredWall> Read(IList<SheetEdge> edges, SheetFaces made, double thickness)
        {
            if (edges.Count == 0) throw Refuse("no attachment edge");
            if (made.Others > 0) throw Refuse("the feature has " + made.Others + " faces that are neither flat nor cylindrical");
            var pairs = new List<Pair>();
            var directions = new List<double[]>();
            foreach (SheetEdge edge in edges)
            {
                if (!Finite(edge.A) || !Finite(edge.B) || edge.Length <= Tol) throw Refuse("an attachment edge has no length");
                double[] u = Geo.Normalize(Minus(edge.B, edge.A));
                if (directions.Exists(delegate(double[] d) { return Parallel(d, u); })) continue;
                directions.Add(u);
                pairs.AddRange(Bends(made, u, thickness));
            }
            var walls = new List<MeasuredWall>();
            foreach (SheetEdge edge in edges) walls.Add(Follow(edge, made, pairs, thickness));
            int unused = pairs.FindAll(delegate(Pair p) { return !p.Used; }).Count;
            if (unused > 0) throw Refuse(unused + " bends of the feature lead to none of its edges");
            return walls;
        }

        private static MeasuredWall Follow(SheetEdge edge, SheetFaces made, IList<Pair> pairs, double thickness)
        {
            SheetPlane big;
            double[] normal = PickedNormal(edge, thickness, out big);
            double[] u = Geo.Normalize(Minus(edge.B, edge.A));
            Joint first = null;
            double[] outward = null;
            foreach (Pair pair in pairs)
            {
                if (pair.Used || !Parallel(pair.Axis, u)) continue;
                double[] span = Span(pair, u, edge.A);
                if (span[0] < -Tol || span[1] > edge.Length + Tol) continue;
                foreach (bool atStart in new[] { true, false })
                {
                    if (!Parallel(pair.Radial(atStart), normal)) continue;
                    double inner = Geo.Dot(Minus(pair.Inner(atStart), edge.A), normal);
                    double outer = Geo.Dot(Minus(pair.Outer(atStart), edge.A), normal);
                    if (!(Math.Abs(inner) < Tol && Math.Abs(outer + thickness) < Tol)
                        && !(Math.Abs(outer) < Tol && Math.Abs(inner + thickness) < Tol)) continue;
                    double[] into = pair.Into(atStart);
                    // The sheet lies behind the edge.
                    if (!big.Vertices.Exists(delegate(double[] v) { return Geo.Dot(Minus(v, edge.A), into) < -Tol; })) continue;
                    double offset = Geo.Dot(Minus(pair.Inner(atStart), edge.A), into);
                    if (first == null || Math.Abs(offset) < Math.Abs(first.Distance))
                    { first = new Joint { Bend = pair, AtStart = atStart, Distance = offset }; outward = into; }
                }
            }
            if (first == null) throw Refuse("no bend of the feature starts in the sheet at the picked edge");
            double most = (first.Bend.Radius + thickness) * Math.Max(1, Math.Tan(Math.Min(first.Bend.Angle, 2.8) / 2));
            if (Math.Abs(first.Distance) > most + thickness)
                throw Refuse("the nearest bend starts " + Mm(first.Distance) + " from the picked edge, too far to belong to it for certain");
            double[] ends = Span(first.Bend, u, edge.A);
            var wall = new MeasuredWall { Edge = edge, Along = u, Outward = outward, Normal = normal, Offset = first.Distance,
                Lo = ends[0], Hi = ends[1], TowardPick = Geo.Dot(first.Bend.Radial(first.AtStart), normal) < 0 };
            Joint joint = first;
            while (joint != null)
            {
                joint.Bend.Used = true;
                MeasuredBend bend = Describe(joint, wall);
                wall.Bends.Add(bend);
                double[] inner = joint.Bend.Inner(!joint.AtStart), outer = joint.Bend.Outer(!joint.AtStart);
                joint = Next(pairs, inner, outer, bend.Out, u, edge.A, wall.Lo, wall.Hi);
                ReadWall(bend, wall, made, inner, outer, joint == null ? (double?)null : joint.Distance);
            }
            return wall;
        }

        private static MeasuredBend Describe(Joint joint, MeasuredWall wall)
        {
            Pair pair = joint.Bend;
            Func<bool, double, double[]> line = delegate(bool atStart, double along) {
                double[] p = pair.Inner(atStart);
                return Plus(p, wall.Along, along - Geo.Dot(Minus(p, wall.Edge.A), wall.Along)); };
            return new MeasuredBend { Radius = pair.Radius, Angle = pair.Angle,
                From = pair.Radial(joint.AtStart), To = pair.Radial(!joint.AtStart),
                Out = Geo.Negate(pair.Into(!joint.AtStart)),
                StartLo = line(joint.AtStart, wall.Lo), StartHi = line(joint.AtStart, wall.Hi),
                EndLo = line(!joint.AtStart, wall.Lo), EndHi = line(!joint.AtStart, wall.Hi) };
        }

        private static void ReadWall(MeasuredBend bend, MeasuredWall wall, SheetFaces made, double[] inner, double[] outer, double? next)
        {
            double[] a = WallSkin(bend, wall, made, inner), b = WallSkin(bend, wall, made, outer);
            if ((a == null) != (b == null)) throw Refuse("the wall after a bend has only one flat skin");
            if (a == null)
            {
                if (!next.HasValue || next.Value > Tol) throw Refuse("no flat wall follows the bend");
                throw Refuse("two bends follow each other without a flat wall between them");
            }
            for (int i = 0; i < 3; i++)
                if (Math.Abs(a[i] - b[i]) > Tol) throw Refuse("the wall's end or side is not square to it");
            if (next.HasValue && Math.Abs(next.Value - a[0]) > Tol)
                throw Refuse("the wall is " + Mm(a[0]) + " long, but the next bend starts after " + Mm(next.Value));
            bend.Wall = a[0];
            bend.Before = wall.Lo - a[1];
            bend.After = a[2] - wall.Hi;
            bend.FarLo = Plus(Plus(bend.EndLo, bend.Out, bend.Wall), wall.Along, -bend.Before);
            bend.FarHi = Plus(Plus(bend.EndHi, bend.Out, bend.Wall), wall.Along, bend.After);
        }

        // The length and the two sides of one flat skin after a bend, or null when there is none.
        private static double[] WallSkin(MeasuredBend bend, MeasuredWall wall, SheetFaces made, double[] skin)
        {
            double[] found = null;
            foreach (SheetPlane plane in made.Planes)
            {
                if (!Parallel(Geo.Normalize(plane.Normal), bend.To) || Math.Abs(Geo.Dot(Minus(plane.Point, skin), bend.To)) > Tol) continue;
                double length = 0, back = 0, lo = Double.PositiveInfinity, hi = Double.NegativeInfinity;
                foreach (double[] v in plane.Vertices)
                {
                    double s = Geo.Dot(Minus(v, skin), bend.Out), z = Geo.Dot(Minus(v, wall.Edge.A), wall.Along);
                    length = Math.Max(length, s); back = Math.Min(back, s);
                    lo = Math.Min(lo, z); hi = Math.Max(hi, z);
                }
                if (hi < wall.Lo + Tol || lo > wall.Hi - Tol || length <= Tol) continue; // another edge's wall, or behind the bend
                if (found != null) throw Refuse("a wall's skin is in several pieces");
                if (back < -Tol || !plane.Straight) throw Refuse("a wall is not a plain rectangle");
                int far = 0;
                foreach (double[] v in plane.Vertices)
                {
                    double s = Geo.Dot(Minus(v, skin), bend.Out), z = Geo.Dot(Minus(v, wall.Edge.A), wall.Along);
                    bool side = Math.Abs(z - lo) < Tol || Math.Abs(z - hi) < Tol;
                    bool end = Math.Abs(z - wall.Lo) < Tol || Math.Abs(z - wall.Hi) < Tol;
                    if (Math.Abs(s - length) < Tol && side) { far++; continue; }
                    if (Math.Abs(s) < Tol && (side || end)) continue;
                    throw Refuse("a wall is not a plain rectangle: a corner is " + Mm(s) + " after the bend and "
                        + Mm(z) + " along the edge");
                }
                if (far != 2) throw Refuse("a wall is not a plain rectangle");
                if (lo > wall.Lo + Tol || hi < wall.Hi - Tol) throw Refuse("a wall is narrower than its bend");
                found = new[] { length, lo, hi };
            }
            return found;
        }

        /// <summary>
        /// The one edge of the sheet a single feature stands on, for a feature that doesn't say which. Both skins'
        /// edges fit; the one on the side it folds toward is taken.
        /// </summary>
        public static SheetEdge Choose(IList<SheetEdge> candidates, SheetFaces made, double thickness)
        {
            SheetEdge found = null;
            string last = "no straight edge of the sheet lies along its bend";
            foreach (SheetEdge edge in candidates)
            {
                List<MeasuredWall> walls;
                try { walls = Read(new[] { edge }, made, thickness); }
                catch (InvalidOperationException ex) { last = ex.Message; continue; }
                if (!walls[0].TowardPick) continue;
                if (found != null) throw Refuse("two edges of the sheet fit the feature's bend");
                found = edge;
            }
            if (found == null) throw Refuse("no edge of the sheet before it fits its bend; the last one tried: " + last);
            return found;
        }

        /// <summary>Whether an edge runs along one of the bends, near enough to carry it. A quick check before its faces are read.</summary>
        public static bool MayCarry(double[] a, double[] b, SheetFaces made, double thickness)
        {
            if (Distance(a, b) <= Tol) return false;
            double[] u = Geo.Normalize(Minus(b, a));
            return made.Cylinders.Exists(delegate(SheetCylinder c) {
                if (!Parallel(u, Geo.Normalize(c.Axis))) return false;
                double[] d = Minus(c.Point, a);
                return Length(Plus(d, u, -Geo.Dot(d, u))) < 12 * (c.Radius + thickness); });
        }

        /// <summary>
        /// SolidCraft's word for where the bend starts, and the offset that goes with it. For an inner radius R,
        /// thickness T, and angle a, the bend of a flange "inside" starts (R+T) tan(a/2) before the edge, "middle"
        /// half as far, "material_outside" R tan(a/2), and "outside" at the edge. Any other start is "outside" moved by an offset.
        /// </summary>
        public static void Position(JObj parameters, double offset, double radius, double thickness, double angle)
        {
            double tan = Math.Tan(angle / 2), outer = (radius + thickness) * tan;
            string name = Math.Abs(offset) < Tol ? "outside"
                : Math.Abs(offset + outer) < Tol ? "inside"
                : Math.Abs(offset + outer / 2) < Tol ? "middle"
                : Math.Abs(offset + radius * tan) < Tol ? "material_outside" : null;
            parameters.Add("position", name ?? "outside");
            if (name == null) parameters.Add("offset", Units.Clean(offset));
        }
    }
}
