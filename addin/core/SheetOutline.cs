using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>A side of a cut through the sheet, seen on one skin: a line, an arc, or a full circle.</summary>
    public sealed class OutlinePiece
    {
        public double[] A, B;            // both null for a full circle
        public double[] Center, Inside;  // an arc's or circle's middle, and a point on the arc
        public double Radius;
    }

    /// <summary>
    /// Holes through a flat panel, read from their finished sides. A punch, a rip, and a chamfered corner are all
    /// such cuts; a side that isn't square to the panel, or doesn't go right through, isn't one and is refused.
    /// </summary>
    public sealed class SheetOutline
    {
        public double[] Origin, X, Y, Into; // the sketch's frame on one skin, and the way through the sheet
        public List<List<OutlinePiece>> Loops = new List<List<OutlinePiece>>();

        /// <summary>The closed outlines that the sides form on one skin.</summary>
        public static SheetOutline Punch(SheetFaces made, double thickness, string what)
        {
            double[] through = Through(made, what);
            var outline = Frame(made, through, thickness, what);
            var pieces = new List<OutlinePiece>();
            foreach (SheetPlane plane in made.Planes) pieces.Add(Line(plane, outline, thickness, what));
            foreach (SheetCylinder c in made.Cylinders) pieces.Add(Arc(c, outline, thickness, what));
            while (pieces.Count > 0)
            {
                var loop = new List<OutlinePiece>();
                OutlinePiece first = pieces[0];
                pieces.RemoveAt(0);
                loop.Add(first);
                if (first.A != null)
                {
                    double[] end = first.B;
                    while (SheetSection.Distance(end, first.A) > SheetSection.Tol)
                    {
                        List<OutlinePiece> next = pieces.FindAll(delegate(OutlinePiece p) {
                            return p.A != null && (SheetSection.Distance(p.A, end) < SheetSection.Tol || SheetSection.Distance(p.B, end) < SheetSection.Tol); });
                        if (next.Count != 1) throw SheetSection.Refuse(what + ": its sides don't close into an outline, so it isn't a hole inside one panel");
                        pieces.Remove(next[0]);
                        loop.Add(next[0]);
                        end = SheetSection.Distance(next[0].A, end) < SheetSection.Tol ? next[0].B : next[0].A;
                    }
                }
                outline.Loops.Add(loop);
            }
            for (int i = 0; i < outline.Loops.Count; i++)
                for (int j = i + 1; j < outline.Loops.Count; j++)
                    if (outline.Overlap(outline.Loops[i], outline.Loops[j]))
                        throw SheetSection.Refuse(what + ": two of its outlines lie in or across each other");
            return outline;
        }

        /// <summary>A rip: two parallel sides, facing each other across the gap.</summary>
        public static SheetOutline Rip(SheetFaces made, double thickness, string what)
        {
            if (made.Cylinders.Count > 0 || made.Others > 0 || made.Planes.Count != 2)
                throw SheetSection.Refuse(what + ": a rip is mapped when it leaves two flat sides, and this one leaves "
                    + made.Planes.Count + " flat and " + (made.Cylinders.Count + made.Others) + " other faces");
            double[] across = Geo.Normalize(made.Planes[0].Normal);
            if (!SheetSection.Parallel(across, Geo.Normalize(made.Planes[1].Normal))) throw SheetSection.Refuse(what + ": the two sides aren't parallel");
            // Each side is a rectangle: one thickness deep, and as long as the rip.
            double[] through = null;
            foreach (double[][] s in made.Planes[0].Segments)
            {
                double[] d = SheetSection.Minus(s[1], s[0]);
                if (Math.Abs(SheetSection.Length(d) - thickness) > SheetSection.Tol) continue;
                d = Geo.Normalize(d);
                if (through != null && !SheetSection.Parallel(through, d)) throw SheetSection.Refuse(what + ": the rip is as short as the sheet is thick");
                through = d;
            }
            if (through == null) throw SheetSection.Refuse(what + ": its side isn't one thickness deep");
            SheetOutline outline = Frame(made, through, thickness, what);
            OutlinePiece a = Line(made.Planes[0], outline, thickness, what), b = Line(made.Planes[1], outline, thickness, what);
            if (SheetSection.Distance(a.A, b.A) > SheetSection.Distance(a.A, b.B)) { double[] t = b.A; b.A = b.B; b.B = t; }
            double[] endA = SheetSection.Minus(b.A, a.A), endB = SheetSection.Minus(b.B, a.B);
            if (SheetSection.Distance(endA, endB) > SheetSection.Tol || !SheetSection.Parallel(Geo.Normalize(endA), across) || SheetSection.Length(endA) <= SheetSection.Tol)
                throw SheetSection.Refuse(what + ": the two sides don't bound a rectangular gap");
            outline.Loops.Add(new List<OutlinePiece> { a, new OutlinePiece { A = a.B, B = b.B },
                new OutlinePiece { A = b.B, B = b.A }, new OutlinePiece { A = b.A, B = a.A } });
            return outline;
        }

        /// <summary>A strip along an edge: the rectangle from the edge back into the sheet.</summary>
        public static SheetOutline Strip(MeasuredWall wall, double depth)
        {
            double[] a = wall.Edge.A, b = wall.Edge.B, back = Geo.Negate(wall.Outward);
            double[] c = SheetSection.Plus(b, back, depth), d = SheetSection.Plus(a, back, depth);
            var outline = new SheetOutline { Origin = a, X = wall.Along, Y = Geo.Cross(wall.Normal, wall.Along), Into = Geo.Negate(wall.Normal) };
            outline.Loops.Add(new List<OutlinePiece> { new OutlinePiece { A = a, B = b }, new OutlinePiece { A = b, B = c },
                new OutlinePiece { A = c, B = d }, new OutlinePiece { A = d, B = a } });
            return outline;
        }

        /// <summary>
        /// Chamfered corners: one flat side each, across a corner edge that was there before. Each takes the triangle
        /// between its two ends and the old corner.
        /// </summary>
        public static SheetOutline Corners(SheetFaces made, IList<SheetEdge> before, double thickness, string what)
        {
            if (made.Planes.Count == 0 || made.Cylinders.Count > 0 || made.Others > 0) throw SheetSection.Refuse(what + ": a corner chamfer leaves only flat faces");
            SheetOutline outline = null;
            foreach (SheetPlane side in made.Planes)
            {
                OutlinePiece cut = null;
                double[] corner = null;
                foreach (SheetEdge edge in before)
                {
                    if (Math.Abs(edge.Length - thickness) > SheetSection.Tol || edge.First == null || edge.Second == null) continue;
                    double[] through = Geo.Normalize(SheetSection.Minus(edge.B, edge.A));
                    if (Math.Abs(Geo.Dot(through, Geo.Normalize(side.Normal))) > SheetSection.AngleTol) continue;
                    SheetOutline frame = outline;
                    if (frame == null)
                    {
                        var one = new SheetFaces();
                        one.Planes.Add(side);
                        frame = Frame(one, through, thickness, what);
                    }
                    if (!SheetSection.Parallel(frame.Into, through)) continue;
                    double[] q = Math.Abs(frame.Depth(edge.A)) < Math.Abs(frame.Depth(edge.B)) ? edge.A : edge.B;
                    if (Math.Abs(frame.Depth(q)) > SheetSection.Tol) continue;
                    OutlinePiece line = Line(side, frame, thickness, what);
                    bool straight = OnFace(edge.First, line.A) && OnFace(edge.Second, line.B), turned = OnFace(edge.First, line.B) && OnFace(edge.Second, line.A);
                    if (!straight && !turned) continue;
                    if (corner != null) throw SheetSection.Refuse(what + ": two old corners fit one chamfer");
                    corner = q; cut = line; outline = frame;
                }
                if (corner == null) throw SheetSection.Refuse(what + ": no corner of the sheet before it fits its face");
                if (SheetSection.Distance(corner, cut.A) <= SheetSection.Tol || SheetSection.Distance(corner, cut.B) <= SheetSection.Tol)
                    throw SheetSection.Refuse(what + ": a chamfer without a size");
                outline.Loops.Add(new List<OutlinePiece> { new OutlinePiece { A = corner, B = cut.A }, cut, new OutlinePiece { A = cut.B, B = corner } });
            }
            return outline;
        }

        private static bool OnFace(SheetPlane face, double[] p)
        {
            return Math.Abs(Geo.Dot(SheetSection.Minus(p, face.Point), Geo.Normalize(face.Normal))) < SheetSection.Tol;
        }

        // The one direction every side runs along.
        private static double[] Through(SheetFaces made, string what)
        {
            if (made.Others > 0) throw SheetSection.Refuse(what + ": " + made.Others + " of its faces are neither flat nor round, so it shapes the sheet instead of only cutting it");
            if (made.Planes.Count + made.Cylinders.Count == 0) throw SheetSection.Refuse(what + ": no faces to read");
            double[] through = null;
            if (made.Cylinders.Count > 0) through = Geo.Normalize(made.Cylinders[0].Axis);
            else
                foreach (SheetPlane plane in made.Planes)
                {
                    double[] cross = Geo.Cross(Geo.Normalize(made.Planes[0].Normal), Geo.Normalize(plane.Normal));
                    if (SheetSection.Length(cross) > 1e-3) { through = Geo.Normalize(cross); break; }
                }
            if (through == null) throw SheetSection.Refuse(what + ": its sides don't show which way it goes through the sheet");
            return through;
        }

        // Put a sketch frame on the skin the sides start at; every side must end exactly one thickness deeper.
        private static SheetOutline Frame(SheetFaces made, double[] through, double thickness, string what)
        {
            var points = new List<double[]>();
            foreach (SheetPlane plane in made.Planes) points.AddRange(plane.Vertices);
            foreach (SheetCylinder c in made.Cylinders) { points.AddRange(c.Vertices); points.AddRange(c.Rims); }
            if (points.Count == 0) throw SheetSection.Refuse(what + ": its faces have no corners to read");
            double[] top = points[0];
            foreach (double[] p in points) if (Geo.Dot(SheetSection.Minus(p, top), through) < 0) top = p;
            foreach (double[] p in points)
            {
                double depth = Geo.Dot(SheetSection.Minus(p, top), through);
                if (Math.Abs(depth) > SheetSection.Tol && Math.Abs(depth - thickness) > SheetSection.Tol)
                    throw SheetSection.Refuse(what + ": a side ends " + SheetSection.Mm(depth) + " deep, not at the sheet's " + SheetSection.Mm(thickness));
            }
            double[] seed = Math.Abs(through[0]) < 0.9 ? new[] { 1.0, 0, 0 } : new[] { 0, 1.0, 0 };
            double[] x = Geo.Normalize(SheetSection.Plus(seed, through, -Geo.Dot(seed, through)));
            return new SheetOutline { Origin = top, X = x, Y = Geo.Cross(Geo.Negate(through), x), Into = through };
        }

        private double Depth(double[] p) { return Geo.Dot(SheetSection.Minus(p, Origin), Into); }

        private static OutlinePiece Line(SheetPlane plane, SheetOutline frame, double thickness, string what)
        {
            if (Math.Abs(Geo.Dot(Geo.Normalize(plane.Normal), frame.Into)) > SheetSection.AngleTol)
                throw SheetSection.Refuse(what + ": a side isn't square to the sheet, or it has a floor");
            var ends = new List<double[]>();
            foreach (double[] v in plane.Vertices) if (Math.Abs(frame.Depth(v)) < SheetSection.Tol) ends.Add(v);
            if (!plane.Straight || plane.Vertices.Count != 4 || ends.Count != 2) throw SheetSection.Refuse(what + ": a flat side isn't a plain rectangle");
            RequireBelow(plane.Vertices, ends, frame, thickness, what);
            return new OutlinePiece { A = ends[0], B = ends[1] };
        }

        private static OutlinePiece Arc(SheetCylinder c, SheetOutline frame, double thickness, string what)
        {
            if (!SheetSection.Parallel(Geo.Normalize(c.Axis), frame.Into)) throw SheetSection.Refuse(what + ": a round side isn't square to the sheet");
            if (!c.Square) throw SheetSection.Refuse(what + ": a round side has an uneven border");
            var ends = new List<double[]>();
            foreach (double[] v in c.Vertices) if (Math.Abs(frame.Depth(v)) < SheetSection.Tol) ends.Add(v);
            double[] center = SheetSection.Plus(c.Point, frame.Into, -frame.Depth(c.Point));
            // A whole circle: one rim on each skin, and the seam's corners or none.
            if (c.Rims.Count == 2 && Math.Abs(Math.Abs(frame.Depth(c.Rims[0]) - frame.Depth(c.Rims[1])) - thickness) < SheetSection.Tol) return new OutlinePiece { Center = center, Radius = c.Radius };
            if (ends.Count != 2 || c.Vertices.Count != 4) throw SheetSection.Refuse(what + ": a round side isn't a plain strip of a cylinder");
            RequireBelow(c.Vertices, ends, frame, thickness, what);
            return new OutlinePiece { A = ends[0], B = ends[1], Center = center, Radius = c.Radius,
                Inside = SheetSection.Plus(c.Inside, frame.Into, -frame.Depth(c.Inside)) };
        }

        private static void RequireBelow(IList<double[]> vertices, IList<double[]> ends, SheetOutline frame, double thickness, string what)
        {
            foreach (double[] end in ends)
            {
                bool found = false;
                double[] below = SheetSection.Plus(end, frame.Into, thickness);
                foreach (double[] v in vertices) found |= SheetSection.Distance(v, below) < SheetSection.Tol;
                if (!found) throw SheetSection.Refuse(what + ": a side leans or stops short of the other skin");
            }
        }

        private double[] Flat(double[] p)
        {
            double[] d = SheetSection.Minus(p, Origin);
            return new[] { Geo.Dot(d, X), Geo.Dot(d, Y) };
        }

        private bool Overlap(IList<OutlinePiece> one, IList<OutlinePiece> two)
        {
            double[] a = Box(one), b = Box(two);
            return a[0] < b[2] && b[0] < a[2] && a[1] < b[3] && b[1] < a[3];
        }

        private double[] Box(IList<OutlinePiece> loop)
        {
            var box = new[] { Double.PositiveInfinity, Double.PositiveInfinity, Double.NegativeInfinity, Double.NegativeInfinity };
            foreach (OutlinePiece piece in loop)
            {
                double r = piece.Center == null ? 0 : piece.Radius;
                foreach (double[] p in piece.Center == null ? new[] { piece.A, piece.B } : new[] { piece.Center })
                {
                    double[] f = Flat(p);
                    box[0] = Math.Min(box[0], f[0] - r); box[1] = Math.Min(box[1], f[1] - r);
                    box[2] = Math.Max(box[2], f[0] + r); box[3] = Math.Max(box[3], f[1] + r);
                }
            }
            return box;
        }

        /// <summary>The outlines as a sketch of their own, and one region for each.</summary>
        public SketchBuilder Sketch(string id, string name, bool suppressed, out IList<Region> regions)
        {
            var sketch = new SketchBuilder(id, name, suppressed);
            sketch.Plane = ModelBuilder.Plane(new[] { Origin[0] / 10, Origin[1] / 10, Origin[2] / 10 }, X, Y);
            regions = new List<Region>();
            foreach (List<OutlinePiece> pieces in Loops)
            {
                var loop = new Loop(true);
                foreach (OutlinePiece piece in pieces)
                {
                    double[] c = piece.Center == null ? null : Flat(piece.Center);
                    double r = piece.Radius / 10;
                    if (piece.A == null) { loop.Curves.Add(sketch.AddCircle(c[0] / 10, c[1] / 10, r, false)); continue; }
                    double[] a = Flat(piece.A), b = Flat(piece.B);
                    if (c == null) { loop.Curves.Add(sketch.AddLine(a[0] / 10, a[1] / 10, b[0] / 10, b[1] / 10, false)); continue; }
                    // Counterclockwise from a to b, or the other way round when the point on the face isn't on that arc.
                    double[] m = Flat(piece.Inside);
                    double whole = Geo.CcwSweepRad(c[0], c[1], a[0], a[1], b[0], b[1]), part = Geo.CcwSweepRad(c[0], c[1], a[0], a[1], m[0], m[1]);
                    double[] from = part < whole ? a : b, to = part < whole ? b : a;
                    // Worked out from the very numbers AddArc gets: a half circle fits both ways round, and only this keeps its side.
                    double sweep = Geo.CcwSweepRad(c[0] / 10, c[1] / 10, from[0] / 10, from[1] / 10, to[0] / 10, to[1] / 10);
                    loop.Curves.Add(sketch.AddArc(c[0] / 10, c[1] / 10, from[0] / 10, from[1] / 10, to[0] / 10, to[1] / 10, r, sweep, false));
                }
                var region = new Region();
                region.Loops.Add(loop);
                regions.Add(region);
            }
            foreach (Region region in regions) region.SourceRegionCount = regions.Count;
            return sketch;
        }

        /// <summary>The cut of the outlines through the sheet. The sketch's x cross y points out of the sheet, so it goes down.</summary>
        public JObj Cut(string id, string name, bool suppressed, SketchBuilder sketch, IList<Region> regions, double thickness)
        {
            return ModelBuilder.Extrude(id, name, suppressed, sketch.Id, regions, "cut", ModelBuilder.DistanceExtent(thickness / 10, "negative"), 0);
        }
    }

    /// <summary>What a sheet-metal cut did, checked on its finished sides.</summary>
    public static class SheetCut
    {
        /// <summary>
        /// Whether every side of the cut runs straight along the sketch's normal, as an extruded cut's does.
        /// A floor square to the normal is allowed for a cut that stops inside the sheet.
        /// </summary>
        public static bool IsStraight(SheetFaces made, double[] normal, bool floor)
        {
            if (made.Others > 0 || made.Planes.Count + made.Cylinders.Count == 0) return false;
            foreach (SheetPlane plane in made.Planes)
            {
                double dot = Math.Abs(Geo.Dot(Geo.Normalize(plane.Normal), normal));
                if (dot > SheetSection.AngleTol && !(floor && Math.Abs(dot - 1) < SheetSection.AngleTol)) return false;
            }
            foreach (SheetCylinder c in made.Cylinders) if (!SheetSection.Parallel(Geo.Normalize(c.Axis), normal)) return false;
            return true;
        }

        /// <summary>
        /// Checks that the finished cut, laid flat, has every corner on the sketch's outline. Flat, a point s past a
        /// bend's end lies at start + a (R + K T) + s, and a point at angle b inside the bend at start + b (R + K T).
        /// </summary>
        /// <param name="flat">a point of the sketch's plane in millimeters of the sketch, to its distance from the outline</param>
        public static void RequireUnrolled(SheetFaces made, SheetFaces before, double[] origin, double[] normal, double thickness, double kFactor,
            Func<double[], double> flat, double tolerance)
        {
            if (made.Others > 0) throw SheetSection.Refuse("the cut has faces that are neither flat nor round, so its flat shape can't be checked");
            var corners = new List<double[]>();
            foreach (SheetPlane plane in made.Planes) corners.AddRange(plane.Vertices);
            foreach (SheetCylinder c in made.Cylinders) corners.AddRange(c.Vertices);
            if (corners.Count == 0) throw SheetSection.Refuse("the cut has no corners to check");
            var bends = new List<SheetSection.Pair>();
            var directions = new List<double[]>();
            foreach (SheetCylinder c in before.Cylinders)
            {
                double[] axis = Geo.Normalize(c.Axis);
                if (Math.Abs(Geo.Dot(axis, normal)) > SheetSection.AngleTol
                    || directions.Exists(delegate(double[] d) { return SheetSection.Parallel(d, axis); })) continue;
                directions.Add(axis);
                bends.AddRange(SheetSection.Bends(before, axis, thickness));
            }
            bool bent = false;
            // A corner can slide along the outline and still lie on it; the middle of the next side then doesn't.
            int count = corners.Count;
            foreach (SheetPlane plane in made.Planes) foreach (double[][] s in plane.Segments)
                corners.Add(new[] { (s[0][0] + s[1][0]) / 2, (s[0][1] + s[1][1]) / 2, (s[0][2] + s[1][2]) / 2 });
            for (int i = 0; i < corners.Count; i++)
            {
                double[] corner = corners[i];
                bool middle = i >= count;
                double depth = Geo.Dot(SheetSection.Minus(corner, origin), normal);
                double nearest = Double.PositiveInfinity;
                foreach (double[] p in Unroll(corner, origin, normal, bends, thickness, kFactor))
                    nearest = Math.Min(nearest, flat(p));
                bool level = Math.Abs(depth) < SheetSection.Tol || Math.Abs(depth + thickness) < SheetSection.Tol || Math.Abs(depth - thickness) < SheetSection.Tol;
                if (level) nearest = Math.Min(nearest, flat(SheetSection.Plus(corner, normal, -depth)));
                else if (!middle) bent = true;
                // The middle of a line through the thickness lies on no skin and says nothing.
                if (middle && Double.IsInfinity(nearest)) continue;
                if (nearest > tolerance)
                    throw SheetSection.Refuse("a corner of the cut lies " + (Double.IsInfinity(nearest) ? "beyond the bends next to the sketch's panel"
                        : SheetSection.Mm(nearest) + " off the sketch's outline when laid flat"));
            }
            if (!bent) throw SheetSection.Refuse("the cut reaches no bend, but its sides aren't straight");
        }

        // Where a point of a bend beside the sketch's panel, or of the wall after it, lies when the sheet is flat.
        private static IEnumerable<double[]> Unroll(double[] point, double[] origin, double[] normal, IList<SheetSection.Pair> bends, double thickness, double kFactor)
        {
            var found = new List<double[]>();
            foreach (SheetSection.Pair bend in bends)
                foreach (bool atStart in new[] { true, false })
                {
                    double[] start = bend.Inner(atStart), outer = bend.Outer(atStart);
                    double a = Geo.Dot(SheetSection.Minus(start, origin), normal), b = Geo.Dot(SheetSection.Minus(outer, origin), normal);
                    // This end joins the sketch's panel: one skin in the sketch's plane, the other a thickness off.
                    if (Math.Min(Math.Abs(a), Math.Abs(b)) > SheetSection.Tol || Math.Abs(Math.Abs(a - b) - thickness) > SheetSection.Tol) continue;
                    double neutral = bend.Radius + kFactor * thickness;
                    double[] into = bend.Into(atStart), from = SheetSection.Minus(point, bend.Center);
                    double along = Geo.Dot(from, bend.Axis);
                    double[] radial = SheetSection.Plus(from, bend.Axis, -along);
                    double r = SheetSection.Length(radial);
                    double? s = null;
                    if (Math.Abs(r - bend.Radius) < SheetSection.Tol || Math.Abs(r - bend.Radius - thickness) < SheetSection.Tol)
                    {
                        double[] e = Geo.Normalize(radial);
                        double angle = Math.Atan2(Geo.Dot(e, into), Geo.Dot(e, bend.Radial(atStart)));
                        if (angle < -1e-9) angle += 2 * Math.PI;
                        if (angle <= bend.Angle + 1e-6) s = angle * neutral;
                    }
                    if (!s.HasValue)
                    {
                        double[] end = bend.Radial(!atStart), way = Geo.Negate(bend.Into(!atStart));
                        double height = Geo.Dot(radial, end), beyond = Geo.Dot(radial, way);
                        if (beyond >= -SheetSection.Tol && (Math.Abs(height - bend.Radius) < SheetSection.Tol || Math.Abs(height - bend.Radius - thickness) < SheetSection.Tol))
                            s = bend.Angle * neutral + beyond;
                    }
                    if (!s.HasValue) continue;
                    double[] line = SheetSection.Plus(start, bend.Axis, along);
                    line = SheetSection.Plus(line, into, s.Value);
                    found.Add(SheetSection.Plus(line, normal, -Geo.Dot(SheetSection.Minus(line, origin), normal)));
                }
            return found;
        }

        /// <summary>The distance from a point to a profile's outline. The outline's arcs are given as short chords.</summary>
        public static double ToOutline(double x, double y, IEnumerable<Region> regions)
        {
            double best = Double.PositiveInfinity;
            foreach (Region region in regions) foreach (Loop loop in region.Loops) foreach (double[] s in loop.Boundary)
            {
                double dx = s[2] - s[0], dy = s[3] - s[1], size = dx * dx + dy * dy;
                double t = size == 0 ? 0 : Math.Max(0, Math.Min(1, ((x - s[0]) * dx + (y - s[1]) * dy) / size));
                double ex = x - s[0] - t * dx, ey = y - s[1] - t * dy;
                best = Math.Min(best, Math.Sqrt(ex * ex + ey * ey));
            }
            return best;
        }
    }
}
