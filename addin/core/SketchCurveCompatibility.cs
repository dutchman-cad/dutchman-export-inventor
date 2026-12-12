using System;
using System.Reflection;

namespace Dutchman.Export
{
    // No fitting or sampling: only analytic conics and the API's own B-spline data.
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
            if (periodic) throw new InvalidOperationException("periodic NURBS");
            if (degree < 1 || degree > 9 || (weights.Length > 0 && degree != 2))
                throw new InvalidOperationException("unsupported rational-degree NURBS");
            int n = poles.Length / 2;
            if (poles.Length != 2*n || n <= degree || knots.Length != n+degree+1 ||
                (weights.Length != 0 && weights.Length != n))
                throw new InvalidOperationException("invalid NURBS array lengths");
            JArr points = new JArr(), ks = new JArr(), ws = new JArr();
            for (int i = 0; i < knots.Length; i++)
            {
                Finite(knots[i]);
                if (i > 0 && knots[i] < knots[i-1]) throw new InvalidOperationException("unordered NURBS knots");
                ks.Add(knots[i]);
            }
            if (!(knots[degree] < knots[n])) throw new InvalidOperationException("empty NURBS domain");
            for (int i = 0; i <= degree; i++)
                if (knots[i] != knots[0] || knots[knots.Length-1-i] != knots[knots.Length-1])
                    throw new InvalidOperationException("unclamped NURBS");
            for (int i = 0; i < n; i++)
            {
                Finite(poles[2*i]); Finite(poles[2*i+1]);
                points.Add(Units.Point2Mm(poles[2*i], poles[2*i+1]));
                if (weights.Length > 0)
                {
                    Finite(weights[i]);
                    if (!(weights[i] > 0)) throw new InvalidOperationException("nonpositive NURBS weight");
                    ws.Add(weights[i]);
                }
            }
            JObj result = new JObj().Add("points", points).Add("degree", degree).Add("knots", ks);
            if (weights.Length > 0) result.Add("weights", ws);
            return result;
        }

        public static JObj Read(object entity, string kind)
        {
            try
            {
                if (Convert.ToBoolean(P(entity, "Construction")))
                    throw new InvalidOperationException("construction NURBS has no shared schema representation");
                object geometry = P(entity, "Geometry");
                if (kind == "SketchEllipse" || kind == "SketchEllipticalArc")
                {
                    object center = P(geometry, "Center"), axis = P(geometry, "MajorAxisVector");
                    return Ellipse(D(center, "X"), D(center, "Y"), D(axis, "X"), D(axis, "Y"),
                        D(geometry, "MajorRadius"), D(geometry, "MinorRadius"),
                        kind == "SketchEllipse" ? 0 : D(geometry, "StartAngle"),
                        kind == "SketchEllipse" ? 2*Math.PI : D(geometry, "SweepAngle"));
                }
                object[] info = { 0, 0, 0, false, false, false };
                geometry.GetType().InvokeMember("GetBSplineInfo", BindingFlags.InvokeMethod, null, geometry, info);
                object[] data = { new double[0], new double[0], new double[0] };
                geometry.GetType().InvokeMember("GetBSplineData", BindingFlags.InvokeMethod, null, geometry, data);
                return Nurbs(Convert.ToInt32(info[0])-1, (double[])data[0], (double[])data[1],
                    Convert.ToBoolean(info[3]) ? (double[])data[2] : new double[0], Convert.ToBoolean(info[4]));
            }
            catch (Exception ex) { throw new InvalidOperationException(kind + ": exact geometry unavailable: " + ex.Message); }
        }

        public static JObj Ellipse(double cx, double cy, double ax, double ay,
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
            return Nurbs(2, poles, knots, weights, false);
        }
    }
}
