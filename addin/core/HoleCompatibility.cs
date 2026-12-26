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

        // The export's depth runs from the entry face to where the full diameter ends.
        // Inventor means something else by two kinds of blind hole:
        // - a spotface hole's depth starts at the bottom of the spotface;
        // - an "Angle Y" drill point (Inventor 2025 and later) is part of the depth.
        // help.autodesk.com/cloudhelp/2026/ENU/Inventor-Help/files/GUID-94EB6947-0347-4888-870D-4BA22DB144D8.htm
        // help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/HoleDrillPointTypeEnum.htm
        public static void CheckBlindDepth(object feature, string inventorHoleType)
        {
            if (inventorHoleType == "kSpotFaceHole")
                throw new InvalidOperationException("a spotface hole with a depth: Inventor measures it from the bottom of the spotface");
            object point;
            try { point = EdgeCompatibility.Property(feature, "DrillPointType"); }
            catch (Exception ex)
            {
                if (Missing(ex)) return; // before Inventor 2025: no such choice
                throw new InvalidOperationException("HoleFeature.DrillPointType: " + ex.Message);
            }
            if (point == null) throw new InvalidOperationException("HoleFeature.DrillPointType: null");
            // The late-bound call gives the enum or its number.
            if (point.ToString() == "kAngledYDrillPointType" || point.ToString() == "126981")
                throw new InvalidOperationException("a hole whose drill point (Angle Y) is part of its depth");
        }

        private static bool Missing(Exception ex)
        {
            const int UnknownName = unchecked((int)0x80020006); // DISP_E_UNKNOWNNAME
            for (; ex != null; ex = ex.InnerException)
                if (ex is MissingMemberException || System.Runtime.InteropServices.Marshal.GetHRForException(ex) == UnknownName) return true;
            return false;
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
