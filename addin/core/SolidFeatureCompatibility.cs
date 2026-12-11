using System;

namespace Dutchman.Export
{
    // Inventor 2016 ShellDefinition uses a count and an indexed FaceSetItem,
    // rather than a ThicknessFaceSets collection. Keep dispatch testable without COM.
    public static class SolidFeatureCompatibility
    {
        public static int ShellFaceSetCount(object definition)
        {
            int count = Convert.ToInt32(EdgeCompatibility.Property(definition, "FaceSetCount"));
            if (count < 0) throw new InvalidOperationException("Shell: negative FaceSetCount");
            return count;
        }

        public static object ShellInputFaces(object definition)
        {
            object faces = EdgeCompatibility.Property(definition, "InputFaces");
            if (faces == null) throw new InvalidOperationException("Shell: InputFaces is null");
            return faces;
        }
    }
}
