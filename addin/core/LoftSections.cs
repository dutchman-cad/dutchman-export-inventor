using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>What stands on the other side of an edge of a planar face.</summary>
    public sealed class LoftWall
    {
        /// <summary>A plane's normal or a cylinder's axis; null for any other surface.</summary>
        public double[] Direction;
        public bool Flat;
    }

    /// <summary>One edge around a planar face, in Inventor's units (cm, radians). A full circle has no ends, a line no center.</summary>
    public sealed class LoftEdge
    {
        public double[] Start, End, Center, Normal;
        public double Radius, Sweep;
        public LoftWall Wall;
    }

    /// <summary>A planar face as it was read, with every edge around it.</summary>
    public sealed class LoftFace
    {
        public double[] Point, Normal;
        public List<LoftEdge> Edges = new List<LoftEdge>();
    }

    /// <summary>One section of a loft, ready to be written: a region of a sketch, or a point.</summary>
    public sealed class LoftSectionRead
    {
        /// <summary>The point of a point section, in cm; null for any other section.</summary>
        public double[] PointCm;
        public SketchBuilder Sketch;
        public IList<Region> Regions;
        /// <summary>The sketch curves around the section.</summary>
        public List<string> Curves = new List<string>();
        /// <summary>How many edges Inventor counts around the section.</summary>
        public int Edges;
        public JObj Item;

        public bool IsPoint { get { return PointCm != null; } }

        public int Loops
        {
            get
            {
                int loops = 0;
                if (Regions != null) foreach (Region region in Regions) loops += region.Loops.Count;
                return loops;
            }
        }
    }

    /// <summary>A sketch plane as the model has it, in millimeters.</summary>
    public sealed class LoftFrame
    {
        public readonly double[] Origin, X, Y, Normal;

        public LoftFrame(JObj plane)
        {
            Origin = Numbers(plane.Get("origin"));
            X = Geo.Normalize(Numbers(plane.Get("x_dir")));
            Y = Geo.Normalize(Numbers(plane.Get("y_dir")));
            Normal = Geo.Normalize(Geo.Cross(X, Y));
        }

        public static double[] Numbers(object list)
        {
            JArr values = (JArr)list;
            double[] result = new double[values.Count];
            for (int i = 0; i < result.Length; i++)
                result[i] = Convert.ToDouble(values[i], System.Globalization.CultureInfo.InvariantCulture);
            return result;
        }

        public static double[] Mm(double[] cm)
        {
            return new[] { cm[0] * Units.CmToMmFactor, cm[1] * Units.CmToMmFactor, cm[2] * Units.CmToMmFactor };
        }

        public static double[] Minus(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }

        public static double Distance(double[] a, double[] b)
        {
            double sum = 0;
            for (int i = 0; i < a.Length; i++) sum += (a[i] - b[i]) * (a[i] - b[i]);
            return Math.Sqrt(sum);
        }

        /// <summary>A model point in the sketch's axes, and how far it is from the plane.</summary>
        public double[] Local(double[] mm, out double height)
        {
            double[] from = Minus(mm, Origin);
            height = Geo.Dot(from, Normal);
            return new[] { Geo.Dot(from, X), Geo.Dot(from, Y) };
        }

        public double[] World(double[] local)
        {
            double[] result = new double[3];
            for (int i = 0; i < 3; i++) result[i] = Origin[i] + local[0] * X[i] + local[1] * Y[i];
            return result;
        }

        public double[] Direction(double x, double y)
        {
            return Geo.Normalize(new[] { x * X[0] + y * Y[0], x * X[1] + y * Y[1], x * X[2] + y * Y[2] });
        }
    }

    /// <summary>
    /// Turns loft sections that aren't sketch profiles into sketches: a planar face into its outline, a point into
    /// a sketch point. Nothing is approximated; what isn't a line, an arc, or a circle is refused.
    /// See docs/inventor-loft-mapping.md.
    /// </summary>
    public static class LoftSections
    {
        // Inventor's own vertices agree far more closely than this. In cm.
        private const double Together = 1e-6;
        private const double Parallel = 1e-6;

        private static InvalidOperationException Refuse(string what, string why)
        {
            return new InvalidOperationException("LoftFeature: " + what + " " + why);
        }

        private static bool Near(double[] a, double[] b) { return LoftFrame.Distance(a, b) <= Together; }

        private static bool Along(double[] a, double[] b)
        {
            double[] cross = Geo.Cross(Geo.Normalize(a), Geo.Normalize(b));
            return Math.Sqrt(Geo.Dot(cross, cross)) <= Parallel;
        }

        /// <summary>Two axes in a plane. A plane square to a model axis gets axes along the other two.</summary>
        public static void Axes(double[] normal, out double[] x, out double[] y)
        {
            double[] n = Geo.Normalize(normal);
            double[][] axes = { new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 }, new double[] { 0, 0, 1 } };
            double[] pick = Math.Abs(n[0]) < 0.9 ? axes[0] : axes[1];
            double along = Geo.Dot(pick, n);
            x = Geo.Normalize(new[] { pick[0] - along * n[0], pick[1] - along * n[1], pick[2] - along * n[2] });
            y = Geo.Cross(n, x);
        }

        /// <summary>Draw a planar face's outline in an empty sketch. A face with a hole in it is refused.</summary>
        public static LoftSectionRead Outline(LoftFace face, SketchBuilder sketch, string what)
        {
            Loop loop = new Loop(true);
            Draw(face, delegate { return Chain(face, what); }, sketch, loop, what);
            Region region = new Region();
            region.Loops.Add(loop);
            List<Region> regions = new List<Region> { region };
            return new LoftSectionRead {
                Sketch = sketch, Regions = regions, Curves = new List<string>(loop.Curves), Edges = face.Edges.Count,
                Item = LoftWallCompatibility.Section(sketch.Id, ModelBuilder.Profiles(regions))
            };
        }

        // Puts the sketch in the face's plane and draws the edges into it and into the loop.
        private static void Draw(LoftFace face, Func<IList<LoftEdge>> edges, SketchBuilder sketch, Loop loop, string what)
        {
            if (face.Edges.Count == 0) throw Refuse(what, "is a face without edges");
            WorkGeometryCompatibility.Vector(face.Point, false);
            WorkGeometryCompatibility.Vector(face.Normal, true);
            double[] normal = Geo.Normalize(face.Normal), x, y;
            Axes(normal, out x, out y);
            double[] origin = face.Point;
            sketch.Plane = ModelBuilder.Plane(origin, x, y);

            Func<double[], double[]> local = delegate(double[] point) {
                WorkGeometryCompatibility.Vector(point, false);
                double[] offset = LoftFrame.Minus(point, origin);
                if (Math.Abs(Geo.Dot(offset, normal)) > Together) throw Refuse(what, "is a face with an edge off its plane");
                return new[] { Geo.Dot(offset, x), Geo.Dot(offset, y) };
            };

            foreach (LoftEdge edge in edges())
            {
                if (edge.Center == null)
                {
                    double[] a = local(edge.Start), b = local(edge.End);
                    loop.Curves.Add(sketch.AddLine(a[0], a[1], b[0], b[1], false));
                    loop.Boundary.Add(new[] { a[0], a[1], b[0], b[1] });
                    continue;
                }
                if (!(edge.Radius > 0) || Double.IsInfinity(edge.Radius)) throw Refuse(what, "is a face with an arc without a radius");
                if (edge.Normal == null || !Along(edge.Normal, normal)) throw Refuse(what, "is a face with an arc off its plane");
                double[] c = local(edge.Center);
                if (edge.Start == null)
                {
                    loop.Curves.Add(sketch.AddCircle(c[0], c[1], edge.Radius, false));
                    ModelBuilder.AddArcBoundary(loop, c[0], c[1], edge.Radius, 0, 2 * Math.PI);
                    continue;
                }
                if (!(edge.Sweep > 0 && edge.Sweep < 2 * Math.PI)) throw Refuse(what, "is a face with an arc without a sweep");
                double[] s = local(edge.Start), e = local(edge.End);
                // An arc runs counter-clockwise around its own normal. Seen from the other side it runs from its end.
                if (Geo.Dot(edge.Normal, normal) < 0) { double[] swap = s; s = e; e = swap; }
                double sweep = Geo.CcwSweepRad(c[0], c[1], s[0], s[1], e[0], e[1]);
                if (Math.Abs(sweep - edge.Sweep) > 1e-5)
                    throw Refuse(what, "is a face with an arc whose ends and sweep disagree");
                loop.Curves.Add(sketch.AddArc(c[0], c[1], s[0], s[1], e[0], e[1], edge.Radius, sweep, false));
                ModelBuilder.AddArcBoundary(loop, c[0], c[1], edge.Radius, Math.Atan2(s[1] - c[1], s[0] - c[0]), sweep);
            }
        }

        // The edges in order around the face. Ends that meet are written as one point, so that the outline closes.
        private static List<LoftEdge> Chain(LoftFace face, string what)
        {
            List<LoftEdge> left = new List<LoftEdge>();
            foreach (LoftEdge edge in face.Edges)
            {
                if (edge.Start == null)
                {
                    if (edge.Center == null) throw Refuse(what, "is a face with an edge that isn't a line, an arc, or a circle");
                    if (face.Edges.Count > 1) throw Refuse(what, "is a face with more than one outline, such as a hole");
                    return new List<LoftEdge> { edge };
                }
                if (Near(edge.Start, edge.End)) throw Refuse(what, "is a face with an edge that ends where it starts");
                left.Add(new LoftEdge { Start = edge.Start, End = edge.End, Center = edge.Center, Normal = edge.Normal,
                    Radius = edge.Radius, Sweep = edge.Sweep });
            }
            List<LoftEdge> result = new List<LoftEdge> { left[0] };
            double[] first = left[0].Start, at = left[0].End;
            left.RemoveAt(0);
            while (left.Count > 0)
            {
                if (Near(at, first)) throw Refuse(what, "is a face with more than one outline, such as a hole");
                LoftEdge next = null;
                foreach (LoftEdge edge in left)
                    if (Near(edge.Start, at) || Near(edge.End, at)) { next = edge; break; }
                if (next == null) throw Refuse(what, "is a face whose edges don't join");
                left.Remove(next);
                bool forward = Near(next.Start, at);
                double[] far = forward ? next.End : next.Start;
                if (Near(far, first)) far = first;
                next.Start = forward ? at : far;
                next.End = forward ? far : at;
                at = far;
                result.Add(next);
            }
            if (!Near(at, first)) throw Refuse(what, "is a face whose edges don't close");
            return result;
        }

        /// <summary>
        /// The curves around a face, with those around its holes, as a record beside the timeline. A refused loft keeps
        /// this in its source values, so it holds faces that an exported loft can't start from, too.
        /// </summary>
        public static JObj FaceRecord(LoftFace face)
        {
            SketchBuilder sketch = new SketchBuilder("face", "face", false);
            Draw(face, delegate {
                foreach (LoftEdge edge in face.Edges)
                    if (edge.Start == null && edge.Center == null)
                        throw Refuse("a section", "is a face with an edge that isn't a line, an arc, or a circle");
                return face.Edges;
            }, sketch, new Loop(true), "a section");
            JObj built = sketch.Build(), record = new JObj();
            foreach (string field in new[] { "plane", "lines", "arcs", "circles" }) record.Add(field, built.Get(field));
            return new JObj().Add("face", record);
        }

        /// <summary>A name no sketch of the part has. SolidCraft finds a loft's sketch by its name.</summary>
        public static string FreeName(string wanted, ICollection<string> taken)
        {
            string name = wanted;
            for (int i = 2; taken.Contains(name); i++) name = wanted + " (" + i + ")";
            return name;
        }

        /// <summary>
        /// A sketch that holds only the point, on a plane parallel to the next section's. The point isn't at the
        /// sketch's origin, where SolidCraft has a point of its own.
        /// </summary>
        public static void PointSketch(LoftSectionRead point, LoftSectionRead neighbor, SketchBuilder sketch)
        {
            LoftFrame frame = new LoftFrame(neighbor.Sketch.Plane);
            double[] origin = new double[3];
            for (int i = 0; i < 3; i++) origin[i] = point.PointCm[i] - frame.X[i] - frame.Y[i];
            sketch.Plane = ModelBuilder.Plane(origin, frame.X, frame.Y);
            sketch.AddPoint(1, 1);
            PointItem(point, sketch, sketch.FreePoint(1, 1));
        }

        public static void PointItem(LoftSectionRead point, SketchBuilder sketch, string id)
        {
            if (id == null) throw new InvalidOperationException("LoftFeature: the point section has no sketch point");
            point.Sketch = sketch;
            point.Item = new JObj().Add("sketch", sketch.Id).Add("point", id);
        }

        /// <summary>Whether a planar face lies in a section's plane, whichever way it looks. In cm.</summary>
        public static bool Coplanar(LoftSectionRead section, double[] point, double[] normal)
        {
            LoftFrame frame = new LoftFrame(section.Sketch.Plane);
            double height;
            frame.Local(LoftFrame.Mm(point), out height);
            return Math.Abs(height) <= Together * Units.CmToMmFactor && Along(normal, frame.Normal);
        }

        /// <summary>Whether a face has exactly the section's outline.</summary>
        public static bool SameOutline(LoftFace face, LoftSectionRead section)
        {
            if (section.IsPoint || section.Loops != 1 || section.Regions[0].Loops[0].Trimmed
                || section.Curves.Count != face.Edges.Count) return false;
            LoftFrame frame = new LoftFrame(section.Sketch.Plane);
            List<LoftEdge> left = new List<LoftEdge>(face.Edges);
            foreach (string id in section.Curves)
            {
                JObj curve = section.Sketch.Curve(id);
                if (curve == null || curve.Has("knots")) return false;
                double[] center = curve.Has("center") ? frame.World(LoftFrame.Numbers(curve.Get("center"))) : null;
                double[] start = curve.Has("start") ? frame.World(LoftFrame.Numbers(curve.Get("start"))) : null;
                double[] end = curve.Has("end") ? frame.World(LoftFrame.Numbers(curve.Get("end"))) : null;
                double[] middle = null;
                double radius = center == null ? 0 : (double)curve.Get("radius_mm");
                if (center != null && start != null)
                    middle = Middle(start, center, frame.Normal, (double)curve.Get("sweep_deg") * Math.PI / 180);
                LoftEdge match = left.Find(delegate(LoftEdge edge) {
                    if ((edge.Center == null) != (center == null) || (edge.Start == null) != (start == null)) return false;
                    if (center != null && (!Touches(center, edge.Center) || Math.Abs(radius - Units.CmToMmFactor * edge.Radius) > 1e-5)) return false;
                    if (start == null) return true;
                    bool ends = Touches(start, edge.Start) && Touches(end, edge.End) || Touches(start, edge.End) && Touches(end, edge.Start);
                    return ends && (center == null
                        || edge.Normal != null && Touches(middle, Middle(edge.Start, edge.Center, edge.Normal, edge.Sweep)));
                });
                if (match == null) return false;
                left.Remove(match);
            }
            return left.Count == 0;
        }

        private static bool Touches(double[] mm, double[] cm) { return LoftFrame.Distance(mm, LoftFrame.Mm(cm)) <= 1e-5; }

        private static double[] Middle(double[] start, double[] center, double[] normal, double sweep)
        {
            double[] u = LoftFrame.Minus(start, center), v = Geo.Cross(Geo.Normalize(normal), u);
            double[] result = new double[3];
            for (int i = 0; i < 3; i++) result[i] = center[i] + Math.Cos(sweep / 2) * u[i] + Math.Sin(sweep / 2) * v[i];
            return result;
        }

        /// <summary>
        /// SolidCraft's g1 end leaves its section straight, square to the section's plane. That is tangent to the
        /// faces beside it only when each of them is square to the plane too.
        /// </summary>
        public static void RequireSquareWalls(LoftFace face, string what)
        {
            foreach (LoftEdge edge in face.Edges)
            {
                LoftWall wall = edge.Wall;
                if (wall == null) throw Refuse(what, "is tangent, but a face beside it could not be read");
                bool square = wall.Direction != null && (wall.Flat
                    ? Math.Abs(Geo.Dot(Geo.Normalize(wall.Direction), Geo.Normalize(face.Normal))) <= Parallel
                    : Along(wall.Direction, face.Normal));
                if (!square)
                    throw Refuse(what, "is tangent to a face that isn't square to the section's plane; SolidCraft's tangent end leaves the section square");
            }
        }

        /// <summary>
        /// The place of a map point as SolidCraft states it: a curve of the section, and the fraction of that curve's
        /// own parameter, along the way it is drawn. For a line that is the length, for an arc or a circle the angle;
        /// a circle starts on the sketch's x axis. Inventor's own fraction isn't used, because the reference doesn't
        /// say where it counts from.
        /// </summary>
        public static JObj Anchor(LoftSectionRead section, double[] pointCm)
        {
            const double tolerance = 1e-5; // mm
            WorkGeometryCompatibility.Vector(pointCm, false);
            double height;
            double[] p = new LoftFrame(section.Sketch.Plane).Local(LoftFrame.Mm(pointCm), out height);
            if (Math.Abs(height) > tolerance) throw new InvalidOperationException("the map point is off the section's plane");
            bool spline = false;
            foreach (string id in section.Curves)
            {
                JObj curve = section.Sketch.Curve(id);
                if (curve == null) continue;
                if (curve.Has("knots")) { spline = true; continue; }
                double[] s = curve.Has("start") ? LoftFrame.Numbers(curve.Get("start")) : null;
                double[] e = curve.Has("end") ? LoftFrame.Numbers(curve.Get("end")) : null;
                double at;
                if (s != null && LoftFrame.Distance(s, p) <= tolerance) at = 0;
                else if (e != null && LoftFrame.Distance(e, p) <= tolerance) at = 1;
                else if (!curve.Has("center"))
                {
                    double dx = e[0] - s[0], dy = e[1] - s[1], square = dx * dx + dy * dy;
                    if (!(square > 0)) continue;
                    at = ((p[0] - s[0]) * dx + (p[1] - s[1]) * dy) / square;
                    if (!(at > 0 && at < 1) || LoftFrame.Distance(p, new[] { s[0] + at * dx, s[1] + at * dy }) > tolerance) continue;
                }
                else
                {
                    double[] c = LoftFrame.Numbers(curve.Get("center"));
                    if (Math.Abs(LoftFrame.Distance(c, p) - (double)curve.Get("radius_mm")) > tolerance) continue;
                    double from = s == null ? c[0] + 1 : s[0], level = s == null ? c[1] : s[1];
                    double sweep = s == null ? 2 * Math.PI : (double)curve.Get("sweep_deg") * Math.PI / 180;
                    at = Geo.CcwSweepRad(c[0], c[1], from, level, p[0], p[1]) / sweep;
                    if (s == null && at >= 1) at = 0;
                    if (!(at >= 0 && at < 1)) continue;
                }
                return new JObj().Add("curve", id).Add("at", at);
            }
            throw new InvalidOperationException(spline
                ? "the map point is not on a line, an arc, or a circle of the section, and its place on a spline has no verified mapping"
                : "the map point is not on the section");
        }
    }
}
