using System;
using System.Collections.Generic;
using System.Reflection;

namespace Dutchman.Export
{
    // No fitting or sampling: only analytic conics and the API's own B-spline data.
    /// <summary>Raw B-spline data in Inventor's units (cm): poles are x,y pairs; weights empty when non-rational.</summary>
    public sealed class NurbsData
    {
        public int Degree;
        public double[] Poles, Knots, Weights;
    }

    public static class SketchCurveCompatibility
    {
        private static object P(object o, string n) { return EdgeCompatibility.Property(o, n); }
        private static double D(object o, string n) { return Convert.ToDouble(P(o, n)); }
        private static void Finite(double x)
        {
            if (Double.IsNaN(x) || Double.IsInfinity(x)) throw new InvalidOperationException("non-finite NURBS data");
        }

        public static JObj Nurbs(int degree, double[] poles, double[] knots, double[] weights, bool periodic)
        {
            return ToJson(Data(degree, poles, knots, weights, periodic));
        }

        /// <summary>
        /// Checks the data and returns it as SolidCraft takes it: the same curve, clamped at both ends, without
        /// weights that are all equal. Data that is like this already comes back unchanged.
        /// </summary>
        public static NurbsData Data(int degree, double[] poles, double[] knots, double[] weights, bool periodic)
        {
            try
            {
                if (degree < 1 || degree > 9)
                    throw new InvalidOperationException("NURBS degree outside schema range 1-9");
                int n = poles.Length / 2;
                if (poles.Length != 2*n || n <= degree || knots.Length != n+degree+1 ||
                    (weights.Length != 0 && weights.Length != n))
                    throw new InvalidOperationException("invalid NURBS array lengths");
                for (int i = 0; i < knots.Length; i++)
                {
                    Finite(knots[i]);
                    if (i > 0 && knots[i] < knots[i-1]) throw new InvalidOperationException("unordered NURBS knots");
                }
                if (!(knots[degree] < knots[n])) throw new InvalidOperationException("empty NURBS domain");
                for (int i = 0; i < n; i++)
                {
                    Finite(poles[2*i]); Finite(poles[2*i+1]);
                    if (weights.Length > 0)
                    {
                        Finite(weights[i]);
                        if (!(weights[i] > 0)) throw new InvalidOperationException("nonpositive NURBS weight");
                    }
                }
                bool weighted = false;
                foreach (double w in weights) if (w != weights[0]) weighted = true;
                if (weighted && degree != 2)
                    throw new InvalidOperationException("SolidCraft draws unequal weights exactly at degree 2 only");
                NurbsData curve = Clamped(new NurbsData { Degree = degree, Poles = poles, Knots = knots,
                    Weights = weighted ? weights : new double[0] });
                n = curve.Poles.Length / 2;
                if (periodic && !Closed(curve.Poles))
                    throw new InvalidOperationException("periodic NURBS whose ends don't meet");
                if (n > 500) throw new InvalidOperationException("more than 500 control points");
                for (int i = degree + 1, run = 0; i < n; i++)
                {
                    run = curve.Knots[i] == curve.Knots[i-1] ? run + 1 : 1;
                    if (run > degree || curve.Knots[i] == curve.Knots[0] || curve.Knots[i] == curve.Knots[n])
                        throw new InvalidOperationException("an inner knot repeated more than the degree");
                }
                return curve;
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException("NURBS not supported yet: degree " + degree +
                    ", weights " + (weights.Length == 0 ? "absent" : "present (" + weights.Length + ")") +
                    ": " + ex.Message);
            }
        }

        // A curve that is closed in Inventor may miss by its own rounding only (cm).
        private static bool Closed(double[] poles)
        {
            double dx = poles[poles.Length-2] - poles[0], dy = poles[poles.Length-1] - poles[1];
            return Math.Sqrt(dx*dx + dy*dy) <= 1e-7;
        }

        /// <summary>
        /// The same curve with its end knots repeated degree + 1 times. A closed curve can come with knots before its
        /// start and past its end instead. Inserting the end knots changes the control points but not the curve.
        /// </summary>
        private static NurbsData Clamped(NurbsData curve)
        {
            bool start = true, end = true;
            for (int i = 0; i <= curve.Degree; i++)
            {
                if (curve.Knots[i] != curve.Knots[0]) start = false;
                if (curve.Knots[curve.Knots.Length-1-i] != curve.Knots[curve.Knots.Length-1]) end = false;
            }
            if (!start) curve = ClampedStart(curve);
            return end ? curve : Turned(ClampedStart(Turned(curve)));
        }

        // The curve run from its end to its start, with its knots negated so that they rise again.
        private static NurbsData Turned(NurbsData curve)
        {
            int n = curve.Poles.Length / 2;
            double[] poles = new double[2*n], knots = new double[curve.Knots.Length], weights = new double[curve.Weights.Length];
            for (int i = 0; i < n; i++) { poles[2*i] = curve.Poles[2*(n-1-i)]; poles[2*i+1] = curve.Poles[2*(n-1-i)+1]; }
            for (int i = 0; i < knots.Length; i++) knots[i] = 0 - curve.Knots[knots.Length-1-i];
            for (int i = 0; i < weights.Length; i++) weights[i] = curve.Weights[weights.Length-1-i];
            return new NurbsData { Degree = curve.Degree, Poles = poles, Knots = knots, Weights = weights };
        }

        private static NurbsData ClampedStart(NurbsData curve)
        {
            int p = curve.Degree;
            bool weighted = curve.Weights.Length > 0;
            // Poles as (x w, y w, w), in which a knot can be inserted exactly.
            List<double[]> points = new List<double[]>();
            for (int i = 0; i < curve.Poles.Length / 2; i++)
            {
                double w = weighted ? curve.Weights[i] : 1;
                points.Add(new double[] { curve.Poles[2*i]*w, curve.Poles[2*i+1]*w, w });
            }
            List<double> knots = new List<double>(curve.Knots);
            double u = knots[p];
            int last = p, times = 0;
            while (knots[last+1] == u) last++;
            foreach (double knot in knots) if (knot == u) times++;
            for (; times < p; times++, last++)
            {
                List<double[]> next = new List<double[]>();
                for (int i = 0; i <= points.Count; i++)
                {
                    if (i <= last - p) next.Add(points[i]);
                    else if (i > last) next.Add(points[i-1]);
                    else
                    {
                        double share = (u - knots[i]) / (knots[i+p] - knots[i]);
                        double[] a = points[i-1], b = points[i], mixed = new double[3];
                        for (int c = 0; c < 3; c++) mixed[c] = share == 0 ? a[c] : (1-share)*a[c] + share*b[c];
                        next.Add(mixed);
                    }
                }
                points = next;
                knots.Insert(last+1, u);
            }
            // The control point last - p is on the curve at u. What comes before it only shaped the part cut off.
            points.RemoveRange(0, last - p);
            knots.RemoveRange(0, last + 1);
            for (int i = 0; i <= p; i++) knots.Insert(0, u);
            double[] poles = new double[2*points.Count], weights = new double[weighted ? points.Count : 0];
            for (int i = 0; i < points.Count; i++)
            {
                double w = points[i][2];
                poles[2*i] = weighted ? points[i][0]/w : points[i][0];
                poles[2*i+1] = weighted ? points[i][1]/w : points[i][1];
                if (weighted) weights[i] = w;
            }
            return new NurbsData { Degree = p, Poles = poles, Knots = knots.ToArray(), Weights = weights };
        }

        public static JObj ToJson(NurbsData d)
        {
            JArr points = new JArr(), ks = new JArr(), ws = new JArr();
            foreach (double k in d.Knots) ks.Add(k);
            for (int i = 0; i < d.Poles.Length/2; i++)
            {
                points.Add(Units.Point2Mm(d.Poles[2*i], d.Poles[2*i+1]));
                if (d.Weights.Length > 0) ws.Add(d.Weights[i]);
            }
            int degree = d.Degree;
            double[] weights = d.Weights;
            JObj result = new JObj().Add("points", points).Add("degree", degree).Add("knots", ks);
            if (weights.Length > 0) result.Add("weights", ws);
            return result;
        }

        public static JObj Read(object entity, string kind)
        {
            try
            {
                bool construction = Convert.ToBoolean(P(entity, "Construction"));
                JObj curve = ReadGeometry(P(entity, "Geometry"), kind);
                if (construction) curve.Add("construction", true);
                return curve;
            }
            catch (Exception ex) { throw new InvalidOperationException(kind + ": exact geometry unavailable: " + ex.Message); }
        }

        public static JObj ReadGeometry(object geometry, string kind)
        {
            return ToJson(ReadData(geometry, kind));
        }

        public static NurbsData ReadData(object geometry, string kind)
        {
            if (kind == "SketchEllipse" || kind == "SketchEllipticalArc")
            {
                bool full = kind == "SketchEllipse";
                object center = P(geometry, "Center");
                object axis = P(geometry, full ? "MajorAxisVector" : "MajorAxis");
                double ax = D(axis, "X"), ay = D(axis, "Y");
                double major = full ? Math.Sqrt(ax*ax+ay*ay) : D(geometry, "MajorRadius");
                return EllipseData(D(center, "X"), D(center, "Y"), ax, ay,
                    major, full ? major*D(geometry, "MinorMajorRatio") : D(geometry, "MinorRadius"),
                    full ? 0 : D(geometry, "StartAngle"), full ? 2*Math.PI : D(geometry, "SweepAngle"));
            }
            object[] info = { 0, 0, 0, false, false, false };
            geometry.GetType().InvokeMember("GetBSplineInfo", BindingFlags.InvokeMethod, null, geometry, info);
            object[] data = { new double[0], new double[0], new double[0] };
            geometry.GetType().InvokeMember("GetBSplineData", BindingFlags.InvokeMethod, null, geometry, data);
            if (((double[])data[0]).Length != 2*Convert.ToInt32(info[1]) ||
                ((double[])data[1]).Length != Convert.ToInt32(info[2]))
                throw new InvalidOperationException("BSplineCurve2d info/data counts differ");
            bool rational = Convert.ToBoolean(info[3]);
            if (rational != (((double[])data[2]).Length > 0))
                throw new InvalidOperationException("NURBS not supported yet: degree " + (Convert.ToInt32(info[0])-1) +
                    ", weights " + (((double[])data[2]).Length == 0 ? "absent" : "present") +
                    ": BSplineCurve2d rational flag and weights disagree");
            return Data(Convert.ToInt32(info[0])-1, (double[])data[0], (double[])data[1],
                Convert.ToBoolean(info[3]) ? (double[])data[2] : new double[0], Convert.ToBoolean(info[4]));
        }

        public static NurbsData ReadProfileData(object geometry, int curveType)
        {
            switch (curveType)
            {
                case 5254: return ReadData(geometry, "SketchEllipse");
                case 5255: return ReadData(geometry, "SketchEllipticalArc");
                case 5256: return ReadData(geometry, "SketchSpline");
                default: throw new InvalidOperationException("ProfileEntity.CurveType: " + curveType);
            }
        }


        public static JObj ReadProfile(object geometry, int curveType, bool opposed)
        {
            string kind;
            switch (curveType)
            {
                case 5254: kind = "SketchEllipse"; break;
                case 5255: kind = "SketchEllipticalArc"; break;
                case 5256: kind = "SketchSpline"; break;
                case 5249: throw new InvalidOperationException("ProfileEntity.CurveType: kUnknownCurve2d");
                case 5257: throw new InvalidOperationException("ProfileEntity.CurveType: kPolylineCurve2d");
                default: throw new InvalidOperationException("ProfileEntity.CurveType: " + curveType);
            }
            JObj result = ReadGeometry(geometry, kind);
            if (opposed)
            {
                ((JArr)result.Get("points")).Reverse();
                JArr weights = result.Get("weights") as JArr;
                if (weights != null) weights.Reverse();
                JArr knots = (JArr)result.Get("knots");
                double sum = (double)knots[0] + (double)knots[knots.Count-1];
                knots.Reverse();
                for (int i = 0; i < knots.Count; i++) knots[i] = sum - (double)knots[i];
            }
            return result;
        }

        public static JObj Ellipse(double cx, double cy, double ax, double ay,
            double major, double minor, double start, double sweep)
        {
            return ToJson(EllipseData(cx, cy, ax, ay, major, minor, start, sweep));
        }

        public static NurbsData EllipseData(double cx, double cy, double ax, double ay,
            double major, double minor, double start, double sweep)
        {
            Finite(start); Finite(sweep); Finite(major); Finite(minor);
            double length = Math.Sqrt(ax*ax+ay*ay);
            if (!(length > 0) || !(major > 0) || !(minor > 0) || minor > major ||
                sweep == 0 || Math.Abs(sweep) > 2*Math.PI)
                throw new InvalidOperationException("invalid ellipse axes or sweep");
            ax /= length; ay /= length;
            int pieces = (int)Math.Ceiling(Math.Abs(sweep)/(Math.PI/2));
            double[] poles = new double[2*(2*pieces+1)], weights = new double[2*pieces+1];
            double[] knots = new double[2*pieces+4];
            for (int i = 0; i <= 2*pieces; i++)
            {
                double angle = start+sweep*i/(2*pieces);
                double w = i%2 == 0 ? 1 : Math.Cos(sweep/(2*pieces));
                double x = major*Math.Cos(angle)/w, y = minor*Math.Sin(angle)/w;
                poles[2*i] = cx+ax*x-ay*y; poles[2*i+1] = cy+ay*x+ax*y; weights[i] = w;
            }
            int k = 3;
            for (int i = 1; i < pieces; i++) { knots[k++] = (double)i/pieces; knots[k++] = (double)i/pieces; }
            while (k < knots.Length) knots[k++] = 1;
            return Data(2, poles, knots, weights, false);
        }
    }
}
