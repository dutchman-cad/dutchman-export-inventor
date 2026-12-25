using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>
    /// The curves of a sketch in space, as SolidCraft can draw them exactly: lines, arcs, and cubic Bezier pieces.
    /// Coordinates are in centimeters and are written in millimeters.
    /// </summary>
    public static class Sketch3DCompatibility
    {
        // Two readings of the same point may differ by rounding only (cm).
        private const double Same = 1e-6;
        private const int MostPieces = 500;

        private static JObj Curve(string type, params double[][] points)
        {
            JArr at = new JArr();
            foreach (double[] p in points)
            {
                WorkGeometryCompatibility.Vector(p, false);
                at.Add(Units.Point3Mm(p[0], p[1], p[2]));
            }
            return new JObj().Add("type", type).Add("points_mm", at);
        }

        public static JObj Line(double[] start, double[] end)
        {
            if (Geo.Close(start, end, Same)) throw new InvalidOperationException("a line without length");
            return Curve("line", start, end);
        }

        /// <summary>
        /// An arc from its circle: the point at angle a is center + radius (cos a reference + sin a normal x
        /// reference). A full turn comes back as two arcs. <paramref name="ends"/>, when given, are the end points
        /// that Inventor states itself; an arc that misses them was read wrong and is refused.
        /// </summary>
        public static IList<JObj> Arc(double[] center, double[] normal, double[] reference, double radius, double start,
            double sweep, double[][] ends)
        {
            WorkGeometryCompatibility.Vector(center, false);
            WorkGeometryCompatibility.Vector(normal, true);
            WorkGeometryCompatibility.Vector(reference, true);
            if (!(radius > Same) || Double.IsInfinity(radius) || Double.IsNaN(start) || Double.IsInfinity(start)
                || !(Math.Abs(sweep) > 1e-9) || Math.Abs(sweep) > 2 * Math.PI + 1e-9)
                throw new InvalidOperationException("an arc without radius or opening");
            double[] x = Geo.Normalize(reference), z = Geo.Normalize(normal);
            if (Math.Abs(Geo.Dot(x, z)) > 1e-6) throw new InvalidOperationException("an arc whose reference direction isn't in its plane");
            double[] y = Geo.Cross(z, x);
            Func<double, double[]> at = delegate(double share)
            {
                double a = start + sweep * share, c = radius * Math.Cos(a), s = radius * Math.Sin(a);
                return new double[] { center[0] + c * x[0] + s * y[0], center[1] + c * x[1] + s * y[1], center[2] + c * x[2] + s * y[2] };
            };
            if (ends != null)
            {
                double[] a = at(0), b = at(1);
                if (!(Geo.Close(a, ends[0], Same) && Geo.Close(b, ends[1], Same)) && !(Geo.Close(a, ends[1], Same) && Geo.Close(b, ends[0], Same)))
                    throw new InvalidOperationException("an arc whose angles don't lead to its ends");
            }
            if (Math.Abs(sweep) < 2 * Math.PI - 1e-9) return new[] { Curve("arc", at(0), at(0.5), at(1)) };
            return new[] { Curve("arc", at(0), at(0.25), at(0.5)), Curve("arc", at(0.5), at(0.75), at(0)) };
        }

        /// <summary>A direction square to another, for a circle, which has no start of its own.</summary>
        public static double[] Across(double[] normal)
        {
            WorkGeometryCompatibility.Vector(normal, true);
            double[] z = Geo.Normalize(normal);
            double[] other = Math.Abs(z[0]) < 0.9 ? new double[] { 1, 0, 0 } : new double[] { 0, 1, 0 };
            return Geo.Normalize(Geo.Cross(z, other));
        }

        /// <summary>
        /// A spline as one piece for each span between its knots. Each piece has the control points that the
        /// spline's own polar form gives it, so nothing is fitted. A piece of a lower degree is raised to a cubic,
        /// which is the same curve.
        /// </summary>
        public static IList<JObj> Spline(int degree, double[] poles, double[] knots, double[] weights)
        {
            int n = poles.Length / 3;
            if (degree < 1 || poles.Length != 3 * n || n <= degree || knots.Length != n + degree + 1
                || (weights.Length != 0 && weights.Length != n))
                throw new InvalidOperationException("invalid spline data");
            if (degree > 3) throw new InvalidOperationException("a spline of degree " + degree + ", and SolidCraft's in space are cubic");
            foreach (double w in weights)
                if (w != weights[0]) throw new InvalidOperationException("a spline with unequal weights");
            for (int i = 0; i < knots.Length; i++)
                if (Double.IsNaN(knots[i]) || Double.IsInfinity(knots[i]) || (i > 0 && knots[i] < knots[i - 1]))
                    throw new InvalidOperationException("invalid spline knots");
            List<JObj> pieces = new List<JObj>();
            for (int span = degree; span < n; span++)
            {
                double a = knots[span], b = knots[span + 1];
                if (!(a < b)) continue;
                if (pieces.Count == MostPieces) throw new InvalidOperationException("a spline of more than " + MostPieces + " pieces");
                double[][] q = new double[degree + 1][];
                for (int i = 0; i <= degree; i++) q[i] = Polar(degree, poles, knots, span, a, b, i);
                if (degree == 1) pieces.Add(Line(q[0], q[1]));
                else if (degree == 2) pieces.Add(Curve("bezier", q[0], Between(q[0], q[1]), Between(q[2], q[1]), q[2]));
                else pieces.Add(Curve("bezier", q));
            }
            if (pieces.Count == 0) throw new InvalidOperationException("a spline without length");
            return pieces;
        }

        // Two thirds of the way from a to b.
        private static double[] Between(double[] a, double[] b)
        {
            return new double[] { (a[0] + 2 * b[0]) / 3, (a[1] + 2 * b[1]) / 3, (a[2] + 2 * b[2]) / 3 };
        }

        // The polar form of the span's polynomial, with b for `ends` of its arguments and a for the others.
        private static double[] Polar(int p, double[] poles, double[] knots, int span, double a, double b, int ends)
        {
            double[][] d = new double[p + 1][];
            for (int j = 0; j <= p; j++)
            {
                int pole = 3 * (j + span - p);
                d[j] = new double[] { poles[pole], poles[pole + 1], poles[pole + 2] };
            }
            for (int r = 1; r <= p; r++)
            {
                double u = r <= ends ? b : a;
                for (int j = p; j >= r; j--)
                {
                    double low = knots[j + span - p], share = (u - low) / (knots[j + 1 + span - r] - low);
                    for (int c = 0; c < 3; c++) d[j][c] = (1 - share) * d[j - 1][c] + share * d[j][c];
                }
            }
            return d[p];
        }

        /// <summary>The timeline item of a sketch in space.</summary>
        public static JObj Item(string id, string name, JArr curves)
        {
            return new JObj().Add("id", id).Add("name", name).Add("kind", "sketch_3d").Add("suppressed", false).Add("curves", curves);
        }

        /// <summary>The note on the curves of a sketch in space that don't come over, by reason. Null when all do.</summary>
        public static string LeftOut(string sketch, IList<string> reasons)
        {
            if (reasons.Count == 0) return null;
            List<string> each = new List<string>();
            foreach (string reason in reasons)
                if (!each.Contains(reason)) each.Add(reason);
            for (int i = 0; i < each.Count; i++)
            {
                int count = 0;
                foreach (string reason in reasons) if (reason == each[i]) count++;
                if (count > 1) each[i] = count + " times " + each[i];
            }
            return "Info: " + sketch + ": left out of this 3D sketch: " + String.Join("; ", each.ToArray());
        }
    }
}
