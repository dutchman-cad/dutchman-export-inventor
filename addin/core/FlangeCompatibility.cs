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

        // Endpoints and reach use Inventor database units (cm). Disjoint expanded
        // boxes prove that neither bends, walls nor end reliefs can meet. Deliberately
        // conservative: proximity is a refusal, not evidence of equivalent miters.
        public static void RequireIndependentEdges(System.Collections.Generic.IList<double[]> ends,
            double angle, double reach, bool allowMeeting = false)
        {
            if (ends.Count <= 2) return;
            if (Math.Abs(angle - Math.PI / 2) > 1e-10)
                throw new InvalidOperationException("flange multiple edges require a shared 90 degree angle");
            if (Double.IsNaN(reach) || Double.IsInfinity(reach) || reach <= 0)
                throw new InvalidOperationException("flange multiple edges have invalid clearance");
            for (int i = 0; i < ends.Count; i += 2)
                for (int j = i + 2; j < ends.Count; j += 2)
                {
                    if (allowMeeting && Meet(ends[i], ends[i + 1], ends[j], ends[j + 1])) continue;
                    bool separate = false;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        double loA = Math.Min(ends[i][axis], ends[i + 1][axis]);
                        double hiA = Math.Max(ends[i][axis], ends[i + 1][axis]);
                        double loB = Math.Min(ends[j][axis], ends[j + 1][axis]);
                        double hiB = Math.Max(ends[j][axis], ends[j + 1][axis]);
                        if (loB - hiA > 2 * reach || loA - hiB > 2 * reach)
                            separate = true;
                    }
                    if (!separate)
                        throw new InvalidOperationException("flange multiple edges: adjacent or interacting corners require exact miter, gap, overlap, and corner relief mapping");
                }
        }

        private static bool Same(double[] a, double[] b)
        {
            for (int axis = 0; axis < 3; axis++)
                if (Math.Abs(a[axis] - b[axis]) > 1e-8) return false;
            return true;
        }

        public static bool Meet(double[] a, double[] b, double[] c, double[] d)
        {
            return Same(a, c) || Same(a, d) || Same(b, c) || Same(b, d);
        }

        public static JObj ResolveCorner(Func<string, object> read, Func<object, double> centimeters)
        {
            string source;
            try { source = Convert.ToString(read("CornerOptions.CornerReliefShape"),
                System.Globalization.CultureInfo.InvariantCulture); }
            catch (Exception) { source = "unreadable CornerReliefShape"; }
            if (String.IsNullOrEmpty(source)) source = "unreadable CornerReliefShape";
            string shape = source == "28417" ? "kRoundCornerReliefShape"
                : source == "28418" ? "kSquareCornerReliefShape"
                : source == "28419" ? "kTearCornerReliefShape" : source;
            string miter;
            try { miter = Convert.ToString(read("ApplyAutoMitering"),
                System.Globalization.CultureInfo.InvariantCulture); }
            catch (Exception) { miter = "unreadable"; }
            // Synthetic replay proves syntax only. No Inventor volume variant table
            // currently verifies any meeting-edge corner geometry.
            throw new InvalidOperationException("flange CornerReliefShape " + shape +
                " (" + source + "), ApplyAutoMitering=" + miter + ": not verified yet");
        }

        public static string CornerSeamRefusal(Func<string, object> read)
        {
            string kind;
            try
            {
                kind = Convert.ToString(read("Definition.SeamType"),
                    System.Globalization.CultureInfo.InvariantCulture);
                if (String.IsNullOrEmpty(kind)) kind = "unreadable SeamType";
            }
            catch (Exception) { kind = "unreadable SeamType"; }
            return "CornerSeamFeature " + kind + ": not verified yet";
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
                throw new InvalidOperationException("flange corner relief " + shape + ": not verified yet");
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
