using System;

namespace Dutchman.Export
{
    public static class FlangeCompatibility
    {
        // Partial widths need an oriented input edge and a proven extent datum before
        // they can become sheet.flange setbacks. Never drop an explicit override.
        public static void RequireFullEdgeWidth(string kind, bool hasOverride)
        {
            if (kind != "kEdgeWidthExtent" || hasOverride)
                throw new InvalidOperationException("flange width extent " + kind +
                    (hasOverride ? " (per-edge override)" : "") + " has no exact mapping");
        }

        public static bool UsesStyle(object value)
        {
            string text = value as string;
            return text != null && (String.Equals(text.Trim(), "Default", StringComparison.OrdinalIgnoreCase)
                || text.Trim() == "kDefault" || text.Trim() == "kDefaultBendReliefWidth" || text.Trim() == "kDefaultBendReliefDepth");
        }

        // The callbacks keep COM access and Inventor's expression evaluator at the boundary.
        public static JObj ResolveRelief(string shape, Func<string, object> bend,
            Func<string, object> style, Func<object, double> centimeters)
        {
            bool inherited = shape == "kDefaultBendReliefShape" || shape == "27907";
            if (inherited) shape = Convert.ToString(style("BendReliefShape"), System.Globalization.CultureInfo.InvariantCulture);
            if (shape == "kDefaultBendReliefShape" || shape == "27907")
                throw new InvalidOperationException("flange style BendReliefShape is still default");
            if (shape == "kTearReliefShape" || shape == "kTearBendReliefShape")
                return ModelBuilder.FlangeRelief(shape, 0, 0);
            object width = inherited ? style("BendReliefWidth") : bend("BendReliefWidth");
            object depth = inherited ? style("BendReliefDepth") : bend("BendReliefDepth");
            if (UsesStyle(width)) width = style("BendReliefWidth");
            if (UsesStyle(depth)) depth = style("BendReliefDepth");
            if (UsesStyle(width) || UsesStyle(depth))
                throw new InvalidOperationException("flange style relief dimensions are still default");
            return ModelBuilder.FlangeRelief(shape, centimeters(width), centimeters(depth));
        }

        public static void RequireDefaultCorner(string shape)
        {
            if (shape != "kDefaultCornerReliefShape")
                throw new InvalidOperationException("flange corner relief " + shape + " has no exact mapping");
        }

        // DistanceHeightExtent.FlangeDirection is a PartFeatureExtentDirectionEnum.
        // Only the two one-sided values map onto sheet.flange flip.
        public static bool FlipFromDirection(long direction)
        {
            if (direction == 20993) return false; // kPositiveExtentDirection
            if (direction == 20994) return true;  // kNegativeExtentDirection
            if (direction == 20995)
                throw new InvalidOperationException("flange direction kSymmetricExtentDirection has no sheet.flange equivalent");
            throw new InvalidOperationException("flange direction has no exact mapping: " + direction);
        }
    }
}
