using System;

namespace Dutchman.Export
{
    public static class HemCompatibility
    {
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
            return name + ": HemFeature hem type " + kind
                + ": no exact mapping to SolidCraft sheet.hem(edges, length, gap, flip); "
                + "additional folds, teardrop sections, and rolled sections are not represented";
        }
    }
}
