using System;

namespace Dutchman.Export
{
    /// <summary>Plain geometry helpers. No Inventor objects in here.</summary>
    public static class Geo
    {
        public const double Tol = 1e-9;

        public static double Dot(double[] a, double[] b) { return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]; }

        public static double[] Cross(double[] a, double[] b)
        {
            return new double[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        }

        public static double[] Normalize(double[] v)
        {
            double n = Math.Sqrt(Dot(v, v));
            if (n < Tol) return new double[] { v[0], v[1], v[2] };
            return new double[] { v[0] / n, v[1] / n, v[2] / n };
        }

        /// <summary>Whether a plane's own normal points against the normal its sketch axes give (x cross y).</summary>
        public static bool NormalFlipped(double[] planeNormal, double[] sketchNormal) { return Dot(planeNormal, sketchNormal) < 0; }

        public static double[] Negate(double[] v) { return new double[] { -v[0], -v[1], -v[2] }; }

        public static bool Close(double[] a, double[] b, double tol)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (Math.Abs(a[i] - b[i]) > tol) return false;
            }
            return true;
        }

        /// <summary>Counter-clockwise sweep in radians from start to end around center, in (0, 2 pi].</summary>
        public static double CcwSweepRad(double cx, double cy, double sx, double sy, double ex, double ey)
        {
            double a0 = Math.Atan2(sy - cy, sx - cx);
            double a1 = Math.Atan2(ey - cy, ex - cx);
            double sweep = a1 - a0;
            while (sweep < 0) sweep += 2 * Math.PI;
            while (sweep >= 2 * Math.PI) sweep -= 2 * Math.PI;
            if (sweep < 1e-12) sweep = 2 * Math.PI;
            return sweep;
        }

        /// <summary>
        /// Decide which of an arc's two end points the neutral model calls "start". The model runs counter-clockwise
        /// from start to end, seen along the sketch axes. Inventor reports the sweep it means (always positive);
        /// when going counter-clockwise from its start point gives a different sweep, its arc runs the other way and
        /// the end points swap roles.
        /// </summary>
        public static bool ArcEndsSwapped(double cx, double cy, double sx, double sy, double ex, double ey, double inventorSweepRad)
        {
            double ccw = CcwSweepRad(cx, cy, sx, sy, ex, ey);
            double ccwFromEnd = CcwSweepRad(cx, cy, ex, ey, sx, sy);
            return Math.Abs(ccwFromEnd - inventorSweepRad) < Math.Abs(ccw - inventorSweepRad);
        }

        private static readonly double[][] StandardX = { new double[] { 1, 0, 0 }, new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 } };
        private static readonly double[][] StandardY = { new double[] { 0, 1, 0 }, new double[] { 0, 0, -1 }, new double[] { 0, 0, 1 } };
        private static readonly double[][] StandardN = { new double[] { 0, 0, 1 }, new double[] { 0, 1, 0 }, new double[] { 1, 0, 0 } };
        private static readonly string[] StandardName = { "XY", "XZ", "YZ" };

        /// <summary>
        /// Name the origin plane a sketch plane is, in SolidCraft's convention, and its offset along the normal.
        /// Returns null when the plane is not an origin plane (or is only parallel to one).
        /// </summary>
        public static string ClassifyPlane(double[] originMm, double[] xDir, double[] yDir, out double offsetMm)
        {
            offsetMm = 0.0;
            double[] x = Normalize(xDir);
            double[] y = Normalize(yDir);
            for (int i = 0; i < 3; i++)
            {
                if (!Close(x, StandardX[i], 1e-6) || !Close(y, StandardY[i], 1e-6)) continue;
                double off = Dot(originMm, StandardN[i]);
                double[] inPlane = new double[3];
                for (int k = 0; k < 3; k++) inPlane[k] = originMm[k] - off * StandardN[i][k];
                if (Math.Abs(inPlane[0]) < 1e-6 && Math.Abs(inPlane[1]) < 1e-6 && Math.Abs(inPlane[2]) < 1e-6)
                {
                    offsetMm = Units.Clean(off);
                    return StandardName[i];
                }
            }
            return null;
        }
    }
}
