using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Dutchman.Export
{
    public static class StoredShapeCompatibility
    {
        /// <summary>One stored step holding every solid of the part, one entry with one listed body each.</summary>
        public static JObj Combine(string id, string name, IList<JObj> snapshots)
        {
            if (snapshots.Count == 0) throw new InvalidOperationException(name + ": no stored solid");
            JArr entries = new JArr();
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            foreach (JObj snapshot in snapshots)
                foreach (JObj entry in (JArr)snapshot.Get("step_bodies"))
                {
                    if (!names.Add((string)entry.Get("name")))
                        throw new InvalidOperationException(name + ": two stored solids are named " + entry.Get("name"));
                    entries.Add(entry);
                }
            return new JObj().Add("id", id).Add("name", name).Add("suppressed", false)
                .Add("kind", "base_step").Add("step_bodies", entries);
        }

        /// <summary>The pieces a body was split into must hold as much as the body did.</summary>
        public static void CheckPieces(string name, double bodyVolume, IList<double> pieces)
        {
            double sum = 0;
            foreach (double piece in pieces) sum += piece;
            if (!(Math.Abs(sum - bodyVolume) <= 1e-4 * Math.Abs(bodyVolume)))
                throw new InvalidOperationException(name + ": the lumps of a stored solid don't add up to it");
        }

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
