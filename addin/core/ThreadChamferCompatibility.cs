using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    public static class ThreadChamferCompatibility
    {
        public static object Read(string feature, object source, params string[] names)
        {
            var failures = new List<string>();
            foreach (string name in names)
            {
                try {
                    object value = EdgeCompatibility.Property(source, name);
                    if (value != null) return value;
                    failures.Add(name + ": null");
                }
                catch (Exception ex) { failures.Add(name + ": " + ex.Message); }
            }
            throw new InvalidOperationException(feature + ": " + string.Join("; ", failures));
        }

        public static void CheckSetback(string name, object definition)
        {
            foreach (string member in new[] { "Setback", "SetbackDistance", "CornerSetbacks" })
            {
                object value;
                try { value = EdgeCompatibility.Property(definition, member); }
                catch (Exception) { continue; }
                // A yes or no is the kind of corner: RoundPlan.FlatCorner decides about it.
                if (value == null || value is bool) continue;
                try {
                    bool empty = value is double ? (double)value == 0
                        : Convert.ToInt32(EdgeCompatibility.Property(value, "Count")) == 0;
                    if (empty) continue;
                }
                catch (Exception ex) {
                    throw new InvalidOperationException(name + ": Chamfer." + member + ": unreadable setback: " + ex.Message);
                }
                throw new InvalidOperationException(name + ": Chamfer." + member
                    + ": corner setbacks are not represented by the shared chamfer kind");
            }
        }

        public static string CosmeticLoss(string name, string designation)
        {
            return name + ": ThreadFeature: cosmetic thread " + designation
                + " adds no solid geometry and is not replayed; the designation is recorded here as a loss";
        }

        /// <summary>The thread's timeline item, or null for a cosmetic thread (a loss, not a failure).</summary>
        public static JObj Thread(string id, string name, bool suppressed, string designation,
            bool modeled, string body, double[] pointCm)
        {
            if (modeled)
                throw new InvalidOperationException(name + ": ThreadFeature.Modeled: modeled thread profile, handedness, and limits are not mapped exactly");
            if (string.IsNullOrWhiteSpace(designation) || string.IsNullOrWhiteSpace(body)
                || pointCm == null || pointCm.Length != 3)
                throw new InvalidOperationException(name + ": ThreadFeature: designation and unique cylindrical face required");
            foreach (double v in pointCm)
                if (double.IsNaN(v) || double.IsInfinity(v))
                    throw new InvalidOperationException(name + ": ThreadFeature.ThreadedFace: non-finite point");
            // A cosmetic thread adds no solid geometry (replaying it changed mass in P17e), so it
            // has no timeline item: the caller records CosmeticLoss as a named model warning.
            return null;
        }
    }
}
