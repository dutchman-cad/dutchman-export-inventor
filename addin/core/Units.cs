using System;

namespace Dutchman.Export
{
    /// <summary>Inventor stores lengths in centimeters and angles in radians. The neutral model wants millimeters and degrees.</summary>
    public static class Units
    {
        public const double CmToMmFactor = 10.0;
        public const double Cm2ToMm2Factor = 100.0;
        public const double Cm3ToMm3Factor = 1000.0;

        /// <summary>Round away floating point noise such as 1.0000000000000002.</summary>
        public static double Clean(double v)
        {
            double r = Math.Round(v, 9);
            return r == 0.0 ? 0.0 : r;
        }

        /// <summary>
        /// A number that Inventor may give as text, read the same way whatever number format Windows uses. Text with a
        /// comma is refused: "1,5" could be 1.5 or 15.
        /// </summary>
        public static double Number(object value)
        {
            string text = value as string;
            return text != null
                ? double.Parse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture)
                : Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        public static double CmToMm(double cm) { return Clean(cm * CmToMmFactor); }
        public static double Cm2ToMm2(double cm2) { return Clean(cm2 * Cm2ToMm2Factor); }
        public static double Cm3ToMm3(double cm3) { return Clean(cm3 * Cm3ToMm3Factor); }
        public static double RadToDeg(double rad) { return Clean(rad * 180.0 / Math.PI); }

        public static JArr Point2Mm(double xCm, double yCm)
        {
            return new JArr(CmToMm(xCm), CmToMm(yCm));
        }

        public static JArr Point3Mm(double xCm, double yCm, double zCm)
        {
            return new JArr(CmToMm(xCm), CmToMm(yCm), CmToMm(zCm));
        }

        /// <summary>A direction: no unit, only cleaned.</summary>
        public static JArr Vector3(double x, double y, double z)
        {
            return new JArr(Clean(x), Clean(y), Clean(z));
        }
    }
}
