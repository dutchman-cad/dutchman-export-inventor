using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    // Late-bound because older Inventor interop assemblies expose different members.
    public static class HoleCompatibility
    {
        public static object Read(object source, params string[] names)
        {
            var failures = new List<string>();
            foreach (string name in names)
            {
                try
                {
                    object value = EdgeCompatibility.Property(source, name);
                    if (value != null) return value;
                    failures.Add(name + ": null");
                }
                catch (Exception ex) { failures.Add(name + ": " + ex.Message); }
            }
            throw new InvalidOperationException("HoleFeature: " + string.Join("; ", failures));
        }

        /// <summary>What gives the tip angle of a hole: a parameter or a number. Null for a flat bottom.</summary>
        public static object TipAngle(object feature)
        {
            return (bool)Read(feature, "FlatBottom", "FlatBottomed") ? null
                : Read(feature, "BottomTipAngle", "DrillPointAngle", "TipAngle");
        }

        public static double TipAngleDegrees(object feature, string holeType)
        {
            object flat = Read(feature, "FlatBottom", "FlatBottomed");
            if (!(flat is bool)) throw new InvalidOperationException("HoleFeature.FlatBottom/FlatBottomed: expected boolean");
            if ((bool)flat) return 180;
            object angle = Read(feature, "BottomTipAngle", "DrillPointAngle", "TipAngle");
            if (!(angle is double)) angle = Read(angle, "Value");
            double radians = Convert.ToDouble(angle, System.Globalization.CultureInfo.InvariantCulture);
            double degrees = Units.RadToDeg(radians);
            if (double.IsNaN(degrees) || double.IsInfinity(degrees) || degrees <= 0 || degrees >= 180)
                throw new InvalidOperationException("HoleFeature.BottomTipAngle/DrillPointAngle/TipAngle: invalid included angle");
            // The shared command supports conical bottoms only for the drilled variant.
            if (holeType != "simple")
                throw new InvalidOperationException("HoleFeature " + holeType + ": conical bottom is not represented by the shared hole command");
            return degrees;
        }
    }
}
