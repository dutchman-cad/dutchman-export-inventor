using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    // AABB separation is sufficient, never necessary: touching bounds fail closed.
    public static class PatternCompatibility
    {
        /// <summary>
        /// Whether the copies have to be shown to be the same as the original. With "adjust", each copy ends on
        /// the geometry around it, so it can have another shape.
        /// </summary>
        public static bool MayDiffer(string compute)
        {
            if (compute == "kAdjustToModelCompute") return true;
            if (compute != "kOptimizedCompute" && compute != "kIdenticalCompute")
                throw new InvalidOperationException("pattern_compute_type: " + compute);
            return false;
        }

        public static void Separate(double[] min, double[] max, JObj p, bool circular)
        {
            for (int a = 0; a < 3; a++)
                if (!Finite(min[a]) || !Finite(max[a]) || min[a] > max[a])
                    throw new InvalidOperationException("pattern_geometry: invalid seed bounds");
            int n = Convert.ToInt32(p.Get(circular ? "count" : "count1"));
            int m = circular || p.Get("count2") == null ? 1 : Convert.ToInt32(p.Get("count2"));
            if (n < 1 || m < 1 || (long)n * m > 1000)
                throw new InvalidOperationException("pattern_geometry: separation proof limited to 1000 occurrences");
            var boxes = new List<double[]>();
            for (int j = 0; j < m; j++) for (int i = 0; i < n; i++)
            {
                double[] b = { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity,
                    double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
                for (int corner = 0; corner < 8; corner++)
                {
                    double[] v = new double[3];
                    for (int a = 0; a < 3; a++) v[a] = (corner & (1 << a)) == 0 ? min[a] : max[a];
                    if (circular)
                    {
                        JObj axis = (JObj)p.Get("axis");
                        JArr o = (JArr)axis.Get("origin"), d = (JArr)axis.Get("dir");
                        double angle = Convert.ToDouble(p.Get("angle"));
                        double t = i * angle / (angle == 360 ? n : n - 1) * Math.PI / 180;
                        if (Convert.ToBoolean(p.Get("reversed"))) t = -t;
                        double[] u = new double[3], w = new double[3];
                        double dot = 0;
                        for (int a = 0; a < 3; a++) { u[a] = Convert.ToDouble(d[a]); w[a] = v[a] - Convert.ToDouble(o[a]); dot += u[a] * w[a]; }
                        for (int a = 0; a < 3; a++)
                            v[a] = Convert.ToDouble(o[a]) + w[a] * Math.Cos(t) +
                                (u[(a+1)%3]*w[(a+2)%3]-u[(a+2)%3]*w[(a+1)%3])*Math.Sin(t) + u[a]*dot*(1-Math.Cos(t));
                    }
                    else
                    {
                        Translate(v, p, "1", i, n);
                        if (m > 1) Translate(v, p, "2", j, m);
                    }
                    for (int a = 0; a < 3; a++)
                    {
                        if (!Finite(v[a])) throw new InvalidOperationException("pattern_geometry: nonfinite placement");
                        b[a] = Math.Min(b[a], v[a]); b[a+3] = Math.Max(b[a+3], v[a]);
                    }
                }
                foreach (double[] other in boxes)
                {
                    bool separate = false;
                    for (int a = 0; a < 3; a++)
                        separate |= b[a+3] + 1e-6 < other[a] || other[a+3] + 1e-6 < b[a];
                    if (!separate) throw new InvalidOperationException("pattern_geometry_overlap: occurrence bounds touch or overlap");
                }
                boxes.Add(b);
            }
        }

        private static bool Finite(double x) { return !double.IsNaN(x) && !double.IsInfinity(x); }
        private static void Translate(double[] v, JObj p, string suffix, int index, int count)
        {
            bool extent = (string)p.Get("distance" + suffix) == "count_extent";
            double step = Convert.ToDouble(p.Get((extent ? "extent" : "spacing") + suffix));
            if (extent && count > 1) step /= count - 1;
            JArr d = (JArr)p.Get("dir" + suffix);
            for (int a = 0; a < 3; a++) v[a] += index * step * Convert.ToDouble(d[a]);
        }
    }
}
