using System;

namespace Dutchman.Export
{
    public static class HemCompatibility
    {
        // Off until a bounding-box comparison with Inventor's own body confirms where the hem lands.
        public static readonly bool SinglePlacementVerified = false;

        public static void RequireVerifiedPlacement(string name)
        {
            if (!SinglePlacementVerified)
                throw new InvalidOperationException("hem " + name + ": single placement not supported yet: attachment datum and fold side are unverified");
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
