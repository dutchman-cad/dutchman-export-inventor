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
                if (value == null) continue;
                try {
                    bool empty = value is bool ? !(bool)value
                        : value is double ? (double)value == 0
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

        public static string CosmeticLoss(string name, string designation, string why)
        {
            return "Info: " + name + ": ThreadFeature: cosmetic thread " + designation
                + " adds no solid geometry and is not replayed (" + why + "); the designation is recorded here as a loss";
        }

        public static void RefuseModeled(string name, bool modeled)
        {
            if (modeled)
                throw new InvalidOperationException(name + ": ThreadFeature.Modeled: modeled thread profile, handedness, and limits are not mapped exactly");
        }

        /// <summary>
        /// The step that labels a cylinder with its cosmetic thread. It never changes the cylinder: SolidCraft sets a
        /// face to its thread's size only for a modeled thread.
        /// </summary>
        public static JObj Label(string id, string name, bool suppressed, string standard, string designation,
            string tolerance, bool rightHanded, double[] pointCm, ThreadRun run)
        {
            if (string.IsNullOrEmpty(standard) || string.IsNullOrEmpty(designation) || string.IsNullOrEmpty(tolerance))
                throw new InvalidOperationException("ThreadInfo.ThreadType, ThreadDesignation, and Class are required");
            JObj parameters = new JObj().Add("standard", standard).Add("designation", designation).Add("class", tolerance)
                .Add("hand", rightHanded ? "right" : "left").Add("modeled", false)
                .Add("faces", new JArr(new JObj().Add("point", FinitePoint(pointCm, "ThreadedFace"))));
            if (!run.Full)
                parameters.Add("length", Units.CmToMm(run.Length)).Add("offset", Units.CmToMm(run.Offset))
                    .Add("from", FinitePoint(run.From, "StartEdge"));
            return new JObj().Add("id", id).Add("name", name).Add("kind", "thread").Add("suppressed", suppressed)
                .Add("parameters", parameters);
        }

        private static JArr FinitePoint(double[] point, string member)
        {
            if (point == null || point.Length != 3) throw new InvalidOperationException("ThreadFeature." + member + ": a point is required");
            foreach (double v in point)
                if (double.IsNaN(v) || double.IsInfinity(v))
                    throw new InvalidOperationException("ThreadFeature." + member + ": non-finite point");
            return Units.Point3Mm(point[0], point[1], point[2]);
        }
    }
}
