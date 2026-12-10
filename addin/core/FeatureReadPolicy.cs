using System;

namespace Dutchman.Export
{
    /// <summary>Dispatch before accessing kind-specific COM properties.</summary>
    public static class FeatureReadPolicy
    {
        public static string ChamferDistanceProperty(string definitionType)
        {
            switch (definitionType)
            {
                case "kDistanceChamfer": return "Distance";
                case "kTwoDistancesChamfer":
                case "kDistanceAndAngleChamfer":
                    throw new InvalidOperationException("chamfer definition " + definitionType + " requires a reference face that is not mapped exactly");
                default:
                    throw new InvalidOperationException("unsupported chamfer definition " + definitionType);
            }
        }

        public static void RequireEdgeFillet(string type)
        {
            if (type != "kEdgeFillet")
                throw new InvalidOperationException("unsupported fillet type " + type);
        }

        public static void RequireConstantFillet(int variableSets, int setbacks)
        {
            if (variableSets != 0) throw new InvalidOperationException("variable-radius fillet edge sets are not supported");
            if (setbacks != 0) throw new InvalidOperationException("setback fillets are not supported");
        }
    }
}
