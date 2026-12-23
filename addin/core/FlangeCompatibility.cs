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

        /// <summary>
        /// The BendPositionEnum name of an edge flange. 2024: FlangeDefinition_BendPosition.htm.
        /// The 2025 and 2026 references have neither the member nor the enum. FlangeDefinition_FlangePlacementType.htm is
        /// new there: an inward, outward, or both DirectionEnum value. Nothing says which bend position each one is, so
        /// it is named here and never translated.
        /// </summary>
        public static string BendPosition(Type type, object definition)
        {
            if (InteropMember.Has(type, "BendPosition")) return InteropMember.Read(type, definition, "BendPosition").ToString();
            string why = InteropMember.Missing(type, "BendPosition").Message;
            if (InteropMember.Has(type, "FlangePlacementType"))
            {
                string placement;
                try { placement = Convert.ToString(InteropMember.Read(type, definition, "FlangePlacementType"),
                    System.Globalization.CultureInfo.InvariantCulture); }
                catch (Exception) { placement = "unreadable"; }
                why += "; FlangePlacementType is " + placement + ", and the reference doesn't say which bend position that is";
            }
            throw new MissingInteropMemberException(why);
        }

        public static bool PartialWidth(string kind)
        {
            if (kind == "kEdgeWidthExtent") return false;
            if (kind == "kOffsetWidthExtent" || kind == "kWidthOffsetWidthExtent"
                || kind == "kFromToWidthExtent") return true;
            throw new InvalidOperationException("flange width extent " + kind + ": not supported yet");
        }

        // Each measured cylinder contributes its axial minimum and maximum in cm.
        // Require both bend skins to agree; never infer a span from definition offsets.
        public static double[] MeasuredSetbacks(double length,
            System.Collections.Generic.IList<double[]> spans, bool? forward)
        {
            if (Double.IsNaN(length) || Double.IsInfinity(length) || length <= 0 || spans.Count != 2)
                throw new InvalidOperationException("flange partial width bend cylinder pair: not supported yet");
            double lo = spans[0][0], hi = spans[0][1];
            foreach (double[] span in spans)
                if (Double.IsNaN(span[0]) || Double.IsNaN(span[1])
                    || Double.IsInfinity(span[0]) || Double.IsInfinity(span[1])
                    || Math.Abs(span[0] - lo) > 1e-7 || Math.Abs(span[1] - hi) > 1e-7)
                    throw new InvalidOperationException("flange partial width inconsistent bend spans: not supported yet");
            if (lo < -1e-7 || hi > length + 1e-7 || hi - lo <= 1e-7)
                throw new InvalidOperationException("flange partial width outside attachment edge: not supported yet");
            double start = Math.Max(0, lo), end = Math.Max(0, length - hi);
            if (Math.Abs(start - end) > 1e-7 && !forward.HasValue)
                throw new InvalidOperationException("flange unequal setbacks without proven base thickness growth side: not supported yet");
            return forward == false ? new[] { end * 10, start * 10 } : new[] { start * 10, end * 10 };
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

        // A feature that leaves a relief setting to the part's sheet-metal style says so by the enum
        // member (BendReliefShapeEnum 27907, CornerReliefShapeEnum 28422) or, for a size, by text.
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/BendReliefShapeEnum.htm
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/CornerReliefShapeEnum.htm
        private static bool SaysDefault(object value)
        {
            string text = value as string;
            return UsesStyle(value) || text == "kDefaultBendReliefShape" || text == "27907"
                || text == "kDefaultCornerReliefShape" || text == "28422";
        }

        // An observation for a refused flange, never used to rebuild it: writes key + "_resolved" only
        // when the feature says "default" and the active style has a value of its own.
        // The style member has the feature member's name:
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/SheetMetalStyle.htm
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/SheetMetalComponentDefinition_ActiveSheetMetalStyle.htm
        // shapeName is null for a size. The feature's sizes are Variants, and the pages don't say what
        // they hold; a Parameter or a number already is the evaluated value, so only text that says
        // "default" is resolved:
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/BendOptions_BendReliefWidth.htm
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/CornerOptions_CornerReliefSize.htm
        public static void ReadStyleDefault(SourceValues values, string key, object definition, string path,
            Func<object> sheet, Func<object, string> shapeName, Func<string, string, object> evaluate)
        {
            object own;
            try
            {
                own = definition;
                foreach (string part in path.Split('.')) own = EdgeCompatibility.Property(own, part);
                if (own != null && shapeName != null) own = shapeName(own);
            }
            catch (Exception) { return; } // Not known to be a default; the field itself names the failure.
            if (!SaysDefault(own)) return;
            string member = path.Substring(path.LastIndexOf('.') + 1);
            values.Read(key + "_resolved", delegate {
                try
                {
                    object style = EdgeCompatibility.Property(sheet(), "ActiveSheetMetalStyle");
                    if (style == null) throw new InvalidOperationException("ActiveSheetMetalStyle is null");
                    object value = EdgeCompatibility.Property(style, member);
                    if (value == null) throw new InvalidOperationException("the active sheet-metal style's " + member + " is null");
                    if (shapeName != null) value = shapeName(value);
                    if (SaysDefault(value))
                        throw new InvalidOperationException("the active sheet-metal style's " + member + " is itself a default");
                    return shapeName != null ? value : StyleLength(value, evaluate);
                }
                catch (System.Reflection.TargetInvocationException ex)
                {
                    // The wrapper only says that a call failed.
                    throw new InvalidOperationException(ex.InnerException == null ? ex.Message : ex.InnerException.Message);
                }
            });
        }

        // A style keeps its sizes as expressions, not values:
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/SheetMetalStyle_BendReliefWidth.htm
        // The result is in database units (cm). The unit passed in counts only for numbers without one,
        // and no page says which unit the style means then, so such an expression is not guessed:
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/Parameters_GetValueFromExpression.htm
        private static object StyleLength(object value, Func<string, string, object> evaluate)
        {
            string expression = value as string;
            if (String.IsNullOrWhiteSpace(expression))
                throw new InvalidOperationException("the active sheet-metal style's size is not an expression");
            return ExpressionLengthMm("the active sheet-metal style's size", expression, evaluate);
        }

        /// <summary>The length an expression gives in mm. One that gives a number without a unit is refused.</summary>
        public static double ExpressionLengthMm(string what, string expression, Func<string, string, object> evaluate)
        {
            double cm = Convert.ToDouble(evaluate(expression, "cm"), System.Globalization.CultureInfo.InvariantCulture);
            double mm = Convert.ToDouble(evaluate(expression, "mm"), System.Globalization.CultureInfo.InvariantCulture);
            if (Double.IsNaN(cm) || Double.IsInfinity(cm) || Double.IsNaN(mm) || Double.IsInfinity(mm))
                throw new InvalidOperationException(what + " \"" + expression + "\" is not a finite length");
            if (Math.Abs(cm - mm) > 1e-9)
                throw new InvalidOperationException(what + " \"" + expression + "\" doesn't state its unit");
            return Units.CmToMm(cm);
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
