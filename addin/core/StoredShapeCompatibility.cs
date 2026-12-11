using System;
using System.Text.RegularExpressions;

namespace Dutchman.Export
{
    public static class StoredShapeCompatibility
    {
        // Only rename the STEP root solid, never entities or geometric data.
        public static JObj Snapshot(string id, string name, string bodyName, string step)
        {
            if (String.IsNullOrEmpty(bodyName)) throw new InvalidOperationException(name + ": stored body has no name");
            var root = new Regex(@"MANIFOLD_SOLID_BREP\s*\(\s*'(?:[^']|'')*'\s*,");
            if (step == null || root.Matches(step).Count != 1 ||
                !step.Contains("ISO-10303-21;") || !step.Contains("END-ISO-10303-21;"))
                throw new InvalidOperationException(name + ": stored STEP requires exactly one manifold solid");
            string text = root.Replace(step, m => "MANIFOLD_SOLID_BREP('" + bodyName.Replace("'", "''") + "',");
            return new JObj().Add("id", id).Add("name", name).Add("suppressed", false)
                .Add("kind", "base_step").Add("step_bodies", new JArr(new JObj()
                    .Add("name", bodyName).Add("step_text", text)));
        }
    }
}
