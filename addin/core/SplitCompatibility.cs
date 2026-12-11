using System;

namespace Dutchman.Export
{
    public static class SplitCompatibility
    {
        public static object Tool(object feature)
        {
            return PathCompatibility.Read(feature, "SplitFeature tool",
                "SplitTool", "SplitToolEntity", "SplittingTool");
        }

        public static object Body(object feature)
        {
            return PathCompatibility.Read(feature, "SplitFeature input body",
                "SurfaceBody", "InputBody", "Body");
        }

        public static bool IsBodySplit(object feature)
        {
            object value = PathCompatibility.Read(feature, "SplitFeature mode",
                "SplitBody", "IsSplitBody", "SplitType");
            // A trim discards one side; the current split node retains both.
            // Do not coerce enum integers into booleans (or treat a trim as split).
            if (value is bool) return (bool)value;
            string mode = Convert.ToString(value);
            if (mode == "kSplitBody" || mode == "kSplitBodyType") return true;
            if (mode == "kSplitFaces" || mode == "kSplitFacesType") return false;
            throw new InvalidOperationException("SplitFeature: SplitType/SplitBody/IsSplitBody value " + mode +
                " has no verified exact mapping (trim/unknown)");
        }
    }
}
