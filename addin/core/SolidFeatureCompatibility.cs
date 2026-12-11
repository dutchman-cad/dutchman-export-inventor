using System;

namespace Dutchman.Export
{
    // Inventor 2016 ShellDefinition uses a count and an indexed FaceSetItem,
    // rather than a ThicknessFaceSets collection. Keep dispatch testable without COM.
    public static class SolidFeatureCompatibility
    {
        // Definition-first dispatch is intentional: older releases expose inputs on
        // the feature itself. Missing values never acquire modeling defaults.
        public static object RequiredInput(object feature, string member)
        {
            try { return EdgeCompatibility.FeatureInput(feature, member); }
            catch (Exception ex) { throw new InvalidOperationException(
                feature.GetType().Name + ": required input " + member + ": " + ex.Message); }
        }

        public static JObj Combine(string id, string name, bool suppressed, string target,
            System.Collections.Generic.IList<string> tools, string operation, bool keepTools)
        {
            if (String.IsNullOrEmpty(target) || tools == null || tools.Count == 0)
                throw new InvalidOperationException("CombineFeature: target and tool bodies are required");
            if (operation != "join" && operation != "cut" && operation != "intersect")
                throw new InvalidOperationException("CombineFeature: unsupported operation " + operation);
            var seen = new System.Collections.Generic.HashSet<string>();
            var values = new JArr();
            foreach (string tool in tools)
            {
                if (String.IsNullOrEmpty(tool) || tool == target || !seen.Add(tool))
                    throw new InvalidOperationException("CombineFeature: ambiguous target/tool body identities");
                values.Add(tool);
            }
            return new JObj().Add("id", id).Add("name", name).Add("suppressed", suppressed)
                .Add("kind", "combine").Add("target", target).Add("tools", values)
                .Add("operation", operation).Add("keep_tools", keepTools);
        }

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
