using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>What a section is compared by, in cm: its corners, and its full circles as {center x, y, z, radius}.</summary>
    public sealed class SectionMarks
    {
        public readonly List<double[]> Points = new List<double[]>();
        public readonly List<double[]> Circles = new List<double[]>();
        public int Count { get { return Points.Count + Circles.Count; } }
    }

    /// <summary>One curve of a path in model space, in cm. Center and Normal are null for a line; a full circle has Start = End.</summary>
    public sealed class PathCurve
    {
        public double[] Start, End, Center, Normal;
        public double Sweep, Radius;
        public bool Straight { get { return Center == null; } }
    }

    /// <summary>A straight sweep: the profile's marks, its plane's normal, and the path, all in cm.</summary>
    public sealed class StraightSweep
    {
        public SectionMarks Profile, Result;
        public double[] Normal, From, To;
    }

    public static class PathCompatibility
    {
        // Inventor releases expose members on the feature or its Definition.
        // Missing inputs are never interpreted as default settings.
        public static object Read(object feature, string kind, params string[] names)
        {
            var tried = new List<string>();
            foreach (string name in names)
                foreach (string path in new[] { name, "Definition." + name })
                {
                    try
                    {
                        object value = feature;
                        foreach (string member in path.Split('.')) value = EdgeCompatibility.Property(value, member);
                        if (value == null) throw new InvalidOperationException("null");
                        return value;
                    }
                    catch (Exception) { tried.Add(path); }
                }
            throw new InvalidOperationException(kind + ": could not read " + String.Join(", ", tried.ToArray()));
        }

        // A line or circular arc is planar even when its parent 3D sketch is not.
        // Keep each curve in its own exact frame and join them with shared path entries.
        public static string SpatialCurve(SketchBuilder sketch, double[] start, double[] end,
            double[] center, double[] normal, double sweep)
        {
            double[] origin = center ?? start;
            double[] delta = new[] { end[0]-start[0], end[1]-start[1], end[2]-start[2] };
            double[] radial = new[] { start[0]-origin[0], start[1]-origin[1], start[2]-origin[2] };
            double length = Math.Sqrt(Geo.Dot(delta, delta));
            if (!(length > 0) || Double.IsInfinity(length))
                throw new InvalidOperationException("SweepFeature: degenerate 3D path curve");
            double[] direction = center == null ? delta : radial;
            double magnitude = Math.Sqrt(Geo.Dot(direction, direction));
            if (!(magnitude > 0) || Double.IsInfinity(magnitude))
                throw new InvalidOperationException("SweepFeature: invalid 3D curve radius or direction");
            double[] x = new[] { direction[0]/magnitude, direction[1]/magnitude, direction[2]/magnitude };
            if (center != null && (normal == null || Math.Abs(Geo.Dot(normal, normal)-1) > 1e-10))
                throw new InvalidOperationException("SweepFeature: invalid 3D arc normal");
            double[] n = center == null
                ? Geo.Normalize(Geo.Cross(x, Math.Abs(x[2]) < 0.9 ? new[] { 0.0, 0.0, 1.0 } : new[] { 0.0, 1.0, 0.0 }))
                : Geo.Normalize(normal);
            double[] y = Geo.Cross(n, x);
            sketch.Plane = ModelBuilder.Plane(origin, x, y);
            if (center == null) return sketch.AddLine(0, 0, length, 0, false);
            if (!(sweep > 0 && sweep < 2*Math.PI) || Math.Abs(Geo.Dot(x, n)) > 1e-10)
                throw new InvalidOperationException("SweepFeature: invalid 3D circular arc frame or sweep");
            double radius = Math.Sqrt(Geo.Dot(radial, radial));
            double[] finish = new[] { end[0]-origin[0], end[1]-origin[1], end[2]-origin[2] };
            double ex = Geo.Dot(finish, x), ey = Geo.Dot(finish, y);
            if (Math.Abs(Geo.Dot(finish, n)) > 1e-8 ||
                Math.Abs(ex-radius*Math.Cos(sweep)) > 1e-8 || Math.Abs(ey-radius*Math.Sin(sweep)) > 1e-8)
                throw new InvalidOperationException("SweepFeature: 3D circular arc endpoints disagree with sweep");
            return sketch.AddArc(0, 0, radius, 0, ex, ey, radius, sweep, false);
        }

        /// <summary>Add a line, arc, or full circle in model space to a sketch of its own; returns the curve's id.</summary>
        public static string AddCurve(SketchBuilder sketch, PathCurve curve)
        {
            if (curve.Center != null && Math.Abs(curve.Sweep - 2 * Math.PI) < 1e-9)
                return SpatialCircle(sketch, curve.Center, curve.Normal, curve.Radius);
            return SpatialCurve(sketch, curve.Start, curve.End, curve.Center, curve.Normal, curve.Sweep);
        }

        // A full circle as a path, such as a round edge. It has no ends, so its own frame starts anywhere.
        private static string SpatialCircle(SketchBuilder sketch, double[] center, double[] normal, double radius)
        {
            if (!(radius > 0) || Double.IsInfinity(radius) || Math.Abs(Geo.Dot(normal, normal) - 1) > 1e-10)
                throw new InvalidOperationException("SweepFeature: invalid circular path edge");
            double[] x = Geo.Normalize(Geo.Cross(Math.Abs(normal[2]) < 0.9 ? new[] { 0.0, 0.0, 1.0 } : new[] { 0.0, 1.0, 0.0 }, normal));
            sketch.Plane = ModelBuilder.Plane(center, x, Geo.Cross(normal, x));
            return sketch.AddCircle(0, 0, radius, false);
        }

        public static JObj Sweep(string id, string name, bool suppressed, string sketch,
            IList<Region> regions, JArr path, string orientation, string operation)
        {
            if (path.Count == 0) throw new InvalidOperationException("SweepFeature: empty path");
            if (orientation != "perpendicular" && orientation != "parallel")
                throw new InvalidOperationException("SweepFeature: unsupported orientation");
            return new JObj().Add("id", id).Add("name", name).Add("kind", "sweep").Add("suppressed", suppressed)
                .Add("sketch", sketch).Add("profiles", ModelBuilder.Profiles(regions))
                .Add("source_region_count", regions.Count == 0 ? 0 : Math.Max(regions.Count, regions[0].SourceRegionCount))
                .Add("path", path).Add("orientation", orientation).Add("operation", operation);
        }

        /// <summary>What a sweep follows: "path", "rail" (a path and a guide rail), or "surface" (a path and a guide surface).</summary>
        public static string SweepMode(string type)
        {
            if (type == "kPathSweepType") return "path";
            if (type == "kPathAndGuideRailSweepType") return "rail";
            if (type == "kPathAndGuideSurfaceSweepType") return "surface";
            throw new InvalidOperationException("SweepFeature: SweepType " + type + " has no verified exact mapping");
        }

        /// <summary>True when the angle turns or leans anything. An angle that isn't a number is refused by name.</summary>
        public static bool HasAngle(string member, double radians)
        {
            if (Double.IsNaN(radians) || Double.IsInfinity(radians))
                throw new InvalidOperationException("SweepFeature: " + member + " is not a finite angle");
            return Math.Abs(radians) > 1e-12;
        }

        private const double MarkTolerance = 1e-5; // cm

        private static double Along(double[] point, double[] origin, double[] direction)
        {
            return Geo.Dot(Less(point, origin), direction);
        }

        private static double[] Less(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }

        private static double[] Plus(double[] a, double[] b, double factor)
        {
            return new[] { a[0] + factor * b[0], a[1] + factor * b[1], a[2] + factor * b[2] };
        }

        private static double Size(double[] v) { return Math.Sqrt(Geo.Dot(v, v)); }

        // The result of a straight sweep can be compared only when the profile stands square on the path's start.
        private static double[] Direction(StraightSweep sweep, string what)
        {
            double[] d = Less(sweep.To, sweep.From);
            double length = Size(d);
            if (!(length > MarkTolerance) || Double.IsInfinity(length))
                throw new InvalidOperationException("SweepFeature: " + what + ": the path has no length");
            d = new[] { d[0] / length, d[1] / length, d[2] / length };
            if (Math.Abs(Math.Abs(Geo.Dot(Geo.Normalize(sweep.Normal), d)) - 1) > 1e-9)
                throw new InvalidOperationException("SweepFeature: " + what + " is only measured on a profile square to its path");
            if (sweep.Profile.Count == 0)
                throw new InvalidOperationException("SweepFeature: " + what + ": the profile has no corner or circle to measure by");
            foreach (List<double[]> marks in new[] { sweep.Profile.Points, sweep.Profile.Circles })
                foreach (double[] mark in marks)
                    if (Math.Abs(Along(mark, sweep.From, d)) > MarkTolerance)
                        throw new InvalidOperationException("SweepFeature: " + what + " is only measured on a path that starts in the profile's plane");
            return d;
        }

        private static bool Holds(List<double[]> seen, double[] wanted)
        {
            foreach (double[] one in seen) if (Geo.Close(one, wanted, MarkTolerance)) return true;
            return false;
        }

        // Whether the measured result has every mark of the profile where the move puts it.
        private static bool Fits(StraightSweep sweep, Func<double[], double[]> move, double radiusFactor)
        {
            foreach (double[] point in sweep.Profile.Points)
                if (!Holds(sweep.Result.Points, move(point))) return false;
            foreach (double[] circle in sweep.Profile.Circles)
            {
                double[] center = move(circle);
                if (!Holds(sweep.Result.Circles, new[] { center[0], center[1], center[2], circle[3] * radiusFactor })) return false;
            }
            return true;
        }

        /// <summary>
        /// The twist in degrees, right-handed along the path as SolidCraft counts it. Which way Inventor's positive
        /// angle turns is not taken for granted: the far end of the finished sweep has to show it.
        /// </summary>
        public static double TwistDegrees(StraightSweep sweep, double twist)
        {
            double degrees = Units.RadToDeg(Math.Abs(twist));
            if (degrees > 1440) throw new InvalidOperationException("SweepFeature: TwistAngle: SolidCraft takes up to four turns");
            double[] d = Direction(sweep, "TwistAngle");
            bool turns = sweep.Profile.Points.Count > 0;
            foreach (double[] circle in sweep.Profile.Circles)
                if (Size(Less(circle, sweep.From)) > MarkTolerance) turns = true;
            if (!turns) return 0; // circles around the path itself: the twist changes nothing
            bool right = Fits(sweep, Turned(sweep, d, Math.Abs(twist)), 1), left = Fits(sweep, Turned(sweep, d, -Math.Abs(twist)), 1);
            if (right && left)
                throw new InvalidOperationException("SweepFeature: TwistAngle: the finished end looks the same turned either way, so the sense can't be told");
            if (!right && !left)
                throw new InvalidOperationException("SweepFeature: TwistAngle: the finished end is not the profile turned by this angle about the path");
            return right ? degrees : -degrees;
        }

        private static Func<double[], double[]> Turned(StraightSweep sweep, double[] d, double angle)
        {
            double cos = Math.Cos(angle), sin = Math.Sin(angle);
            return delegate(double[] p) {
                double[] arm = Less(p, sweep.From), across = Geo.Cross(d, arm);
                return new[] { sweep.To[0] + cos * arm[0] + sin * across[0], sweep.To[1] + cos * arm[1] + sin * across[1],
                    sweep.To[2] + cos * arm[2] + sin * across[2] };
            };
        }

        /// <summary>
        /// The end scale that gives a tapered sweep. SolidCraft has no taper on a sweep, but a circle around a
        /// straight path becomes the same cone either way. The finished end has to show which way the taper goes.
        /// </summary>
        public static double TaperEndScale(StraightSweep sweep, double taper)
        {
            Direction(sweep, "TaperAngle");
            if (sweep.Profile.Points.Count > 0 || sweep.Profile.Circles.Count != 1
                || Size(Less(sweep.Profile.Circles[0], sweep.From)) > MarkTolerance)
                throw new InvalidOperationException("SweepFeature: TaperAngle is only mapped for one circle around a straight path; SolidCraft's sweep has an end scale, no taper");
            double radius = sweep.Profile.Circles[0][3];
            double change = Size(Less(sweep.To, sweep.From)) * Math.Tan(Math.Abs(taper));
            foreach (double end in new[] { radius + change, radius - change })
                if (end > MarkTolerance && end / radius >= 0.01 && end / radius <= 100
                    && Holds(sweep.Result.Circles, new[] { sweep.To[0], sweep.To[1], sweep.To[2], end }))
                    return end / radius;
            throw new InvalidOperationException("SweepFeature: TaperAngle: the finished end is not a circle of the size this angle gives");
        }

        /// <summary>
        /// How a straight guide rail beside a straight path sizes the profile: "scale" (evenly) or "stretch" (only
        /// toward the rail), told from the finished end. Any other result, such as an unscaled profile, is refused.
        /// </summary>
        public static string RailFit(StraightSweep sweep, double[] railStart, double[] railEnd)
        {
            double[] d = Direction(sweep, "guide rail");
            if (Math.Abs(Along(railStart, sweep.From, d)) > MarkTolerance)
            {
                double[] swap = railStart; railStart = railEnd; railEnd = swap;
            }
            double[] arm = Less(railStart, sweep.From), end = Less(railEnd, sweep.To);
            if (Math.Abs(Geo.Dot(arm, d)) > MarkTolerance || Math.Abs(Geo.Dot(end, d)) > MarkTolerance)
                throw new InvalidOperationException("SweepFeature: the guide rail doesn't run from the profile's plane to the path's end");
            double from = Size(arm), to = Size(end);
            if (!(from > MarkTolerance) || !(to > MarkTolerance))
                throw new InvalidOperationException("SweepFeature: the guide rail touches the path");
            double[] u = new[] { arm[0] / from, arm[1] / from, arm[2] / from };
            if (Size(Less(end, new[] { u[0] * to, u[1] * to, u[2] * to })) > MarkTolerance)
                throw new InvalidOperationException("SweepFeature: the guide rail turns about the path; only one in a plane with it is mapped");
            if (sweep.Profile.Circles.Count == 0 && sweep.Profile.Points.Count < 2)
                throw new InvalidOperationException("SweepFeature: guide rail: the profile has too few corners to measure by");
            double k = to / from;
            bool scale = Fits(sweep, delegate(double[] p) { return Plus(sweep.To, Less(p, sweep.From), k); }, k);
            if (Math.Abs(k - 1) <= 1e-9 && scale) return "scale"; // a rail beside the path sizes nothing
            bool stretch = sweep.Profile.Circles.Count == 0 && Fits(sweep, delegate(double[] p) {
                double[] a = Less(p, sweep.From);
                return Plus(Plus(sweep.To, a, 1), u, (k - 1) * Geo.Dot(a, u));
            }, 1);
            if (scale && stretch)
                throw new InvalidOperationException("SweepFeature: guide rail: the finished end fits an even and a one-way scaling");
            if (scale) return "scale";
            if (stretch) return "stretch";
            throw new InvalidOperationException("SweepFeature: guide rail: the finished end is neither the profile scaled evenly nor only toward the rail (ProfileScaling)");
        }

        /// <summary>Give a sweep its rail, one line of a sketch. SolidCraft then takes no orientation, twist, or end scale.</summary>
        public static JObj Railed(JObj sweep, string sketch, string curve, string fit)
        {
            return sweep.Add("rails", new JArr(new JObj().Add("sketch", sketch).Add("curves", new JArr(curve)))).Add("rail_fit", fit);
        }

        /// <summary>
        /// A flat guide surface with the whole path in one plane beside it keeps the profile upright on that plane,
        /// which is what a sweep square to a flat path does anyway. Every other guide surface is refused.
        /// </summary>
        public static void FlatGuide(double[] point, double[] normal, IList<PathCurve> path)
        {
            double[] n = Geo.Normalize(normal);
            if (Math.Abs(Geo.Dot(n, n) - 1) > 1e-9 || path.Count == 0)
                throw new InvalidOperationException("SweepFeature: GuideSurface: its plane could not be read");
            double height = Along(path[0].Start, point, n);
            foreach (PathCurve curve in path)
            {
                bool level = Math.Abs(Along(curve.Start, point, n) - height) <= MarkTolerance
                    && Math.Abs(Along(curve.End, point, n) - height) <= MarkTolerance;
                if (curve.Normal != null) level &= Math.Abs(Math.Abs(Geo.Dot(Geo.Normalize(curve.Normal), n)) - 1) <= 1e-9;
                if (!level) throw new InvalidOperationException("SweepFeature: GuideSurface: the path doesn't stay at one height over the flat guide face");
            }
        }

        public static double RevolveAngle(double angle, string direction)
        {
            if (!(angle > 0) || Double.IsInfinity(angle))
                throw new InvalidOperationException("RevolveFeature: invalid angle");
            if (direction == "kNegativeExtentDirection") return -angle;
            if (direction == "kPositiveExtentDirection" || direction == "kSymmetricExtentDirection") return angle;
            throw new InvalidOperationException("RevolveFeature: unknown direction " + direction);
        }

        public static JObj RevolveAngles(JObj item, double first, double second, bool symmetric)
        {
            bool negative = first < 0;
            double span = Math.Abs(first) + Math.Abs(second);
            if (first < 0 && !symmetric) { first = -first; second = -second; }
            if (!(first > 0) || !(second >= 0) || Double.IsInfinity(first) ||
                Double.IsInfinity(second) || (symmetric ? first : span) > 2 * Math.PI + 1e-9)
                throw new InvalidOperationException("RevolveFeature: Angle/AngleTwo must be finite and span at most 360 degrees");
            if (symmetric && second != 0)
                throw new InvalidOperationException("RevolveFeature: symmetric Direction with ExtentTwo is not mapped");
            if (second > 0) item.Add("angle2_deg", Units.RadToDeg(negative ? -second : second));
            if (symmetric) item.Add("symmetric", true);
            return item;
        }
    }
}
