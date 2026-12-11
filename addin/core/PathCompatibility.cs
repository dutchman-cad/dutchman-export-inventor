using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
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

        public static void SweepOptions(string type, double twist, double taper)
        {
            if (type != "kPathSweepType")
                throw new InvalidOperationException("SweepFeature: SweepType " + type + ": GuideRail/GuideSurface has no verified exact mapping");
            if (Double.IsNaN(twist) || Double.IsInfinity(twist) || Math.Abs(twist) > 1e-12)
                throw new InvalidOperationException("SweepFeature: TwistAngle has no verified exact mapping");
            if (Double.IsNaN(taper) || Double.IsInfinity(taper) || Math.Abs(taper) > 1e-12)
                throw new InvalidOperationException("SweepFeature: TaperAngle has no verified exact mapping");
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
