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

        public static void SweepOptions(string type, double twist, double taper)
        {
            if (type != "kPathSweepType")
                throw new InvalidOperationException("SweepFeature: SweepType " + type + ": GuideRail/GuideSurface has no verified exact mapping");
            if (Double.IsNaN(twist) || Double.IsInfinity(twist) || Math.Abs(twist) > 1e-12)
                throw new InvalidOperationException("SweepFeature: TwistAngle has no verified exact mapping");
            if (Double.IsNaN(taper) || Double.IsInfinity(taper) || Math.Abs(taper) > 1e-12)
                throw new InvalidOperationException("SweepFeature: TaperAngle has no verified exact mapping");
        }

        public static JObj RevolveAngles(JObj item, double first, double second, bool symmetric)
        {
            if (!(first > 0) || !(second >= 0) || Double.IsInfinity(first) ||
                Double.IsInfinity(second) || (symmetric ? first : first + second) > 2 * Math.PI + 1e-9)
                throw new InvalidOperationException("RevolveFeature: Angle/AngleTwo must be finite and span at most 360 degrees");
            if (symmetric && second != 0)
                throw new InvalidOperationException("RevolveFeature: symmetric Direction with ExtentTwo is not mapped");
            if (second > 0) item.Add("angle2_deg", Units.RadToDeg(second));
            if (symmetric) item.Add("symmetric", true);
            return item;
        }
    }
}
