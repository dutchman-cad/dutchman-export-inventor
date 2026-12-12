using System;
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

        // Validates and returns the data unchanged.
        public static NurbsData Data(int degree, double[] poles, double[] knots, double[] weights, bool periodic)
        {
            try
            {
                if (periodic) throw new InvalidOperationException("periodic NURBS");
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
                for (int i = 0; i <= degree; i++)
                    if (knots[i] != knots[0] || knots[knots.Length-1-i] != knots[knots.Length-1])
                        throw new InvalidOperationException("unclamped NURBS");
                for (int i = 0; i < n; i++)
                {
                    Finite(poles[2*i]); Finite(poles[2*i+1]);
                    if (weights.Length > 0)
                    {
                        Finite(weights[i]);
                        if (!(weights[i] > 0)) throw new InvalidOperationException("nonpositive NURBS weight");
                    }
                }
                return new NurbsData { Degree = degree, Poles = poles, Knots = knots, Weights = weights };
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException("NURBS not supported yet: degree " + degree +
                    ", weights " + (weights.Length == 0 ? "absent" : "present (" + weights.Length + ")") +
                    ": " + ex.Message);
            }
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
                if (Convert.ToBoolean(P(entity, "Construction")))
                    throw new InvalidOperationException("construction NURBS has no shared schema representation");
                object geometry = P(entity, "Geometry");
                return ReadGeometry(geometry, kind);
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
