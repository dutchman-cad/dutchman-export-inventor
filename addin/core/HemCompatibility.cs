using System;

namespace Dutchman.Export
{
    public static class HemCompatibility
    {
        // Optional source observations: failures are isolated per member, including
        // Parameter.Value, so an unavailable COM property cannot lose other values.
        public static void AddSourceParameters(JObj parameters, object definition)
        {
            string kind = null;
            try
            {
                object value = EdgeCompatibility.Property(definition, "HemType");
                switch (Convert.ToString(value))
                {
                    case "75265": case "kSingleHem": kind = "single"; break;
                    case "75268": case "kDoubleHem": kind = "double"; break;
                    case "75266": case "kTeardropHem": kind = "teardrop"; break;
                    case "75267": case "kRolledHem": kind = "rolled"; break;
                }
                if (kind != null) parameters.Add("hem_type", kind);
            }
            catch (Exception) { }
            try
            {
                object side = EdgeCompatibility.Property(definition, "IsOnEdgeSide");
                if (side is bool) parameters.Add("edge_side", (bool)side ? "edge" : "opposite");
            }
            catch (Exception) { }
            try
            {
                object follows = EdgeCompatibility.Property(definition, "UseDefaultBendRadius");
                if (follows is bool) parameters.Add("use_sheet_bend_radius", follows);
            }
            catch (Exception) { }
            AddDimension(parameters, definition, "BendRadius", "bend_radius", false);
            object shape = null;
            try { shape = EdgeCompatibility.Property(definition, "HemTypeDefinition"); }
            catch (Exception) { }
            if (kind == "teardrop" || kind == "rolled")
            {
                AddDimension(parameters, shape, "Radius", "radius", false);
                AddDimension(parameters, shape, "Angle", "angle", true);
            }
        }

        private static void AddDimension(JObj parameters, object source, string member, string key, bool angle)
        {
            try
            {
                object parameter = EdgeCompatibility.Property(source, member);
                object raw = EdgeCompatibility.Property(parameter, "Value");
                if (raw == null) return;
                double value = Convert.ToDouble(raw);
                if (Double.IsNaN(value) || Double.IsInfinity(value)) return;
                parameters.Add(key, angle ? Units.RadToDeg(value) : Units.CmToMm(value));
            }
            catch (Exception) { }
        }

        // Verified for the guarded upright flange path below against four Inventor STEP bodies.
        public static readonly bool SinglePlacementVerified = true;

        public static void RequireVerifiedPlacement(string name)
        {
            if (!SinglePlacementVerified)
                throw new InvalidOperationException("hem " + name + ": single placement not supported yet: attachment datum and fold side are unverified");
        }

        // Mutate only after every guard passes: refused hems must leave earlier rows intact.
        public static void CorrectUprightFlange(JObj row, JObj hem, double thicknessMm, bool suppressed)
        {
            JObj flange = row == null ? null : row.Get("parameters") as JObj;
            JArr edges = hem.Get("edges") as JArr;
            JArr baseEdges = flange == null ? null : flange.Get("edges") as JArr;
            string reason = "hem single upright flange placement not supported yet: ";
            if (suppressed || row == null || !object.Equals(row.Get("kind"), "sheet_flange")
                || object.Equals(row.Get("suppressed"), true) || flange == null
                || !object.Equals(flange.Get("position"), "inside")
                || !object.Equals(flange.Get("height_from"), "outer")
                || !object.Equals(flange.Get("flip"), false)
                || !object.Equals(flange.Get("angle"), 90.0)
                || edges == null || edges.Count != 1 || baseEdges == null || baseEdges.Count != 1)
                throw new InvalidOperationException(reason + "requires an adjacent active outer-height inside 90 degree flange with one edge");
            JArr point = edges[0] as JArr, origin = baseEdges[0] as JArr;
            double height = Convert.ToDouble(flange.Get("height"));
            double radius = thicknessMm + Convert.ToDouble(hem.Get("gap")) / 2;
            if (point == null || origin == null || point.Count != 3 || origin.Count != 3
                || height <= radius || thicknessMm <= 0
                || Math.Abs(Convert.ToDouble(point[0]) - Convert.ToDouble(origin[0])) > 1e-6
                || Math.Abs(Convert.ToDouble(point[1]) - Convert.ToDouble(origin[1])) > 1e-6
                || Math.Abs(Convert.ToDouble(point[2]) - height) > 1e-6
                || Math.Abs(Convert.ToDouble(origin[2]) - thicknessMm) > 1e-6)
                throw new InvalidOperationException(reason + "attachment must be the upright flange top above the horizontal base");
            flange.Add("height", height - radius);
            point[2] = height - radius;
            hem.Add("length", Convert.ToDouble(hem.Get("length")) + radius);
        }

        public static void RequireSingle(long type)
        {
            if (type == 75265) return;
            string name = TypeName(type);
            throw new InvalidOperationException("hem " + name + " not supported yet: SolidCraft's hem is single only");
        }

        private static string TypeName(object type)
        {
            string value = type.ToString();
            switch (value)
            {
                case "75265": case "kSingleHem": return "single (kSingleHem, 75265)";
                case "75266": case "kTeardropHem": return "teardrop (kTeardropHem, 75266)";
                case "75267": case "kRolledHem": return "rolled (kRolledHem, 75267)";
                case "75268": case "kDoubleHem": return "double (kDoubleHem, 75268)";
                default: return value;
            }
        }

        public static void RequireFullEdge(string width)
        {
            if (width == "kEdgeWidthExtent" || width == "20751") return;
            throw new InvalidOperationException("hem width " + width + " not supported: full edge (kEdgeWidthExtent) required");
        }

        public static JObj Dimensions(double lengthCm, double gapCm, double thicknessCm, bool flip)
        {
            double length = Units.CmToMm(lengthCm), gap = Units.CmToMm(gapCm), thickness = Units.CmToMm(thicknessCm);
            if (Double.IsNaN(length) || Double.IsInfinity(length) || length <= 0
                || Double.IsNaN(gap) || Double.IsInfinity(gap) || gap < 0
                || Double.IsNaN(thickness) || Double.IsInfinity(thickness) || thickness <= 0)
                throw new InvalidOperationException("hem length, gap, or thickness is invalid");
            // Inventor's single-hem Length runs past SolidCraft's by the outer bend radius
            // (thickness + gap/2); both gaps are face-to-face.
            double leg = length - thickness - gap / 2;
            if (leg <= 0)
                throw new InvalidOperationException("hem length is shorter than its bend (thickness + gap/2), not supported yet");
            return new JObj().Add("length", leg).Add("gap", gap).Add("flip", flip);
        }
        // Keep the source enum spelling in the diagnostic, including future kinds.
        // Never infer a single fold from length and gap: the source kind is essential.
        public static string Refusal(string name, object feature)
        {
            object kind;
            string member = "HemFeature.Definition";
            try
            {
                object definition = EdgeCompatibility.Property(feature, "Definition");
                if (definition == null) throw new InvalidOperationException("null definition");
                member = "HemDefinition.HemType";
                kind = EdgeCompatibility.Property(definition, "HemType");
                if (kind == null || string.IsNullOrWhiteSpace(kind.ToString()))
                    throw new InvalidOperationException("missing hem type");
            }
            catch (Exception ex)
            {
                return name + ": hem type unavailable (" + member + "): " + ex.Message
                    + "; exact hem translation refused";
            }
            return name + ": HemFeature hem type " + TypeName(kind) + " not supported yet"
                + ": no exact mapping to SolidCraft sheet.hem(edges, length, gap, flip); "
                + "additional folds, teardrop sections, and rolled sections are not represented";
        }
    }
}
