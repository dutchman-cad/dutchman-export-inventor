using System;

namespace Dutchman.Export
{
    public static class HemCompatibility
    {
        public static void RequireSingle(long type)
        {
            if (type == 75265) return;
            string name = type == 75268 ? "double" : type == 75266 ? "teardrop" : type == 75267 ? "rolled" : type.ToString();
            throw new InvalidOperationException("hem " + name + " not supported yet: SolidCraft's hem is single only");
        }

        public static void RequireFullEdge(string width)
        {
            if (width == "kEdgeWidthExtent" || width == "20751") return;
            throw new InvalidOperationException("hem width " + width + " not supported: full edge (kEdgeWidthExtent) required");
        }

        public static JObj Dimensions(double lengthCm, double gapCm, bool flip)
        {
            double length = Units.CmToMm(lengthCm), gap = Units.CmToMm(gapCm);
            if (Double.IsNaN(length) || Double.IsInfinity(length) || length <= 0
                || Double.IsNaN(gap) || Double.IsInfinity(gap) || gap < 0)
                throw new InvalidOperationException("hem length or gap is invalid");
            // Both lengths include the outer bend face; both gaps are face-to-face.
            return new JObj().Add("length", length).Add("gap", gap).Add("flip", flip);
        }
    }
}
