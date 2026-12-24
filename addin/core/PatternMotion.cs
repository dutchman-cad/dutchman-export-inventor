using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>Where one copy stands: a turn or a reflection, then a move. Millimeters.</summary>
    public sealed class Motion
    {
        private readonly double[] _r; // rows of the 3 x 3 matrix
        private readonly double[] _t;

        private Motion(double[] r, double[] t) { _r = r; _t = t; }

        public static readonly Motion Identity = new Motion(new double[] { 1, 0, 0, 0, 1, 0, 0, 0, 1 }, new double[3]);

        public static double[] Unit(double[] v, string what)
        {
            if (v == null || v.Length != 3) throw new InvalidOperationException(what + ": expected three coordinates");
            double n = Math.Sqrt(Geo.Dot(v, v));
            if (!(n > 1e-9) || double.IsInfinity(n)) throw new InvalidOperationException(what + ": has no direction");
            return new[] { v[0] / n, v[1] / n, v[2] / n };
        }

        public static double Distance(double[] a, double[] b)
        {
            double[] d = { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
            return Math.Sqrt(Geo.Dot(d, d));
        }

        public static Motion Move(double[] by)
        {
            foreach (double v in by)
                if (double.IsNaN(v) || double.IsInfinity(v)) throw new InvalidOperationException("pattern_geometry: a copy has no finite position");
            return new Motion(Identity._r, new[] { by[0], by[1], by[2] });
        }

        /// <summary>A right-handed turn about an axis, in radians.</summary>
        public static Motion Turn(double[] origin, double[] axis, double angle)
        {
            double[] k = Unit(axis, "pattern_axis");
            double c = Math.Cos(angle), s = Math.Sin(angle), v = 1 - c;
            return About(origin, new[] {
                c + k[0] * k[0] * v, k[0] * k[1] * v - k[2] * s, k[0] * k[2] * v + k[1] * s,
                k[1] * k[0] * v + k[2] * s, c + k[1] * k[1] * v, k[1] * k[2] * v - k[0] * s,
                k[2] * k[0] * v - k[1] * s, k[2] * k[1] * v + k[0] * s, c + k[2] * k[2] * v });
        }

        public static Motion Reflect(double[] origin, double[] normal)
        {
            double[] n = Unit(normal, "Mirror_plane");
            return About(origin, new[] {
                1 - 2 * n[0] * n[0], -2 * n[0] * n[1], -2 * n[0] * n[2],
                -2 * n[1] * n[0], 1 - 2 * n[1] * n[1], -2 * n[1] * n[2],
                -2 * n[2] * n[0], -2 * n[2] * n[1], 1 - 2 * n[2] * n[2] });
        }

        private static Motion About(double[] o, double[] r)
        {
            double[] p = Times(r, o);
            return new Motion(r, new[] { o[0] - p[0], o[1] - p[1], o[2] - p[2] });
        }

        private static double[] Times(double[] r, double[] p)
        {
            return new[] { r[0] * p[0] + r[1] * p[1] + r[2] * p[2], r[3] * p[0] + r[4] * p[1] + r[5] * p[2],
                r[6] * p[0] + r[7] * p[1] + r[8] * p[2] };
        }

        public double[] Point(double[] p)
        {
            double[] q = Times(_r, p);
            return new[] { q[0] + _t[0], q[1] + _t[1], q[2] + _t[2] };
        }

        /// <summary>This motion done after another one.</summary>
        public Motion After(Motion first)
        {
            double[] r = new double[9];
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    r[3 * i + j] = _r[3 * i] * first._r[j] + _r[3 * i + 1] * first._r[3 + j] + _r[3 * i + 2] * first._r[6 + j];
            return new Motion(r, Point(first._t));
        }

        public bool SameAs(Motion other, double tolerance)
        {
            for (int i = 0; i < 9; i++) if (Math.Abs(_r[i] - other._r[i]) > 1e-8) return false;
            return Distance(_t, other._t) <= tolerance;
        }

        /// <summary>
        /// SolidCraft's pattern parameters for one copy that stands here: a row of two for a move, a ring of two
        /// for a turn. A copy that turns and also moves along the axis of its turn has neither.
        /// </summary>
        public JObj SingleCopy(out bool circular)
        {
            double[] v = { _r[7] - _r[5], _r[2] - _r[6], _r[3] - _r[1] }; // the axis, 2 sin(angle) long
            double sine = Math.Sqrt(Geo.Dot(v, v)), cosine = _r[0] + _r[4] + _r[8] - 1;
            double angle = Math.Atan2(sine, cosine);
            circular = angle > 1e-9;
            if (!circular)
            {
                double length = Math.Sqrt(Geo.Dot(_t, _t));
                if (!(length > 1e-6)) throw new InvalidOperationException("pattern_geometry: a copy stands on the original");
                return new JObj().Add("dir1", Units.Vector3(_t[0] / length, _t[1] / length, _t[2] / length))
                    .Add("count1", 2).Add("distance1", "count_spacing").Add("spacing1", Units.Clean(length));
            }
            double[] k;
            if (sine > 1e-6) k = new[] { v[0] / sine, v[1] / sine, v[2] / sine };
            else
            {
                // Half a turn: the matrix is 2 k k' - 1, so its columns run along the axis.
                int i = _r[0] >= _r[4] && _r[0] >= _r[8] ? 0 : _r[4] >= _r[8] ? 1 : 2;
                double[] column = { _r[i], _r[3 + i], _r[6 + i] };
                column[i] += 1;
                k = Unit(column, "pattern_axis");
            }
            double slide = Geo.Dot(k, _t);
            if (Math.Abs(slide) > 1e-6)
                throw new InvalidOperationException("pattern_orientation: a copy turns and also moves along the axis of its turn, which SolidCraft's patterns can't do");
            double[] square = Geo.Cross(k, _t);
            double cot = Math.Cos(angle / 2) / Math.Sin(angle / 2);
            double[] center = new double[3];
            for (int a = 0; a < 3; a++) center[a] = (_t[a] + cot * square[a]) / 2;
            if (!Turn(center, k, angle).SameAs(this, 1e-6))
                throw new InvalidOperationException("pattern_orientation: the axis a copy turns about can't be found exactly");
            return new JObj().Add("axis", new JObj()
                    .Add("origin", new JArr(Units.Clean(center[0]), Units.Clean(center[1]), Units.Clean(center[2])))
                    .Add("dir", Units.Vector3(k[0], k[1], k[2])))
                .Add("count", 2).Add("angle", Units.RadToDeg(angle)).Add("reversed", false);
        }
    }

    /// <summary>One curve, measured by its true arc length in millimeters.</summary>
    public sealed class CurvePiece
    {
        private readonly Func<double, double[]> _at;
        public readonly double Length;

        private CurvePiece(double length, Func<double, double[]> at)
        {
            if (!(length > 1e-6) || double.IsInfinity(length)) throw new InvalidOperationException("pattern_path: a curve of the path has no length");
            Length = length;
            _at = at;
        }

        /// <summary>The point this far along the curve, which must be on it.</summary>
        public double[] At(double along) { return _at(Math.Max(0, Math.Min(Length, along))); }

        public CurvePiece Reversed()
        {
            CurvePiece forward = this;
            return new CurvePiece(Length, delegate(double s) { return forward.At(forward.Length - s); });
        }

        public static CurvePiece Line(double[] a, double[] b)
        {
            double length = Motion.Distance(a, b);
            return new CurvePiece(length, delegate(double s) {
                double f = s / length;
                return new[] { a[0] + f * (b[0] - a[0]), a[1] + f * (b[1] - a[1]), a[2] + f * (b[2] - a[2]) };
            });
        }

        /// <summary>An arc from its start, right-handed about the normal. The sweep is in radians.</summary>
        public static CurvePiece Arc(double[] center, double[] start, double[] normal, double sweep)
        {
            double radius = Motion.Distance(center, start);
            if (!(sweep > 0) || sweep > 2 * Math.PI + 1e-9) throw new InvalidOperationException("pattern_path: an arc has no valid sweep");
            double[] k = Motion.Unit(normal, "pattern_path");
            double[] spoke = { start[0] - center[0], start[1] - center[1], start[2] - center[2] };
            if (Math.Abs(Geo.Dot(spoke, k)) > 1e-6) throw new InvalidOperationException("pattern_path: an arc isn't square to its normal");
            return new CurvePiece(radius * sweep, delegate(double s) { return Motion.Turn(center, k, s / radius).Point(start); });
        }

        /// <summary>
        /// Any other curve, from its points at given parameters. Each short span's length comes from its chord and
        /// its two half chords (Richardson), so the error falls with the fourth power of the span.
        /// </summary>
        public static CurvePiece Measured(Func<double[], double[][]> points, double lo, double hi)
        {
            const int spans = 1024;
            if (!(hi > lo) || double.IsInfinity(hi - lo)) throw new InvalidOperationException("pattern_path: a curve has no parameter range");
            double[] at = new double[2 * spans + 1];
            for (int i = 0; i < at.Length; i++) at[i] = lo + (hi - lo) * i / (2 * spans);
            double[][] p = Points(points, at);
            double[] sum = new double[spans + 1];
            for (int i = 0; i < spans; i++) sum[i + 1] = sum[i] + Span(p[2 * i], p[2 * i + 1], p[2 * i + 2]);
            double total = sum[spans];
            return new CurvePiece(total, delegate(double s) {
                int i = Array.BinarySearch(sum, s);
                if (i >= 0) return p[2 * i];
                i = Math.Max(0, Math.Min(spans - 1, ~i - 1));
                double from = at[2 * i], width = at[2 * i + 2] - from, part = s - sum[i], speed = (sum[i + 1] - sum[i]) / width;
                double t = from + part / speed;
                double[][] q = null;
                for (int round = 0; round < 12; round++)
                {
                    q = Points(points, new[] { (from + t) / 2, t });
                    double off = Span(p[2 * i], q[0], q[1]) - part;
                    if (Math.Abs(off) < 1e-10) break;
                    t = Math.Max(from, Math.Min(from + width, t - off / speed));
                }
                return q[1];
            });
        }

        /// <summary>
        /// The center of gravity of a curve. It moves with the curve and doesn't depend on which way the curve
        /// runs or, for a closed one, where it starts. Same units as the points.
        /// </summary>
        public static double[] Middle(Func<double[], double[][]> points, double lo, double hi)
        {
            const int spans = 512;
            if (!(hi > lo) || double.IsInfinity(hi - lo)) throw new InvalidOperationException("a curve has no parameter range");
            double[] at = new double[2 * spans + 1];
            for (int i = 0; i < at.Length; i++) at[i] = lo + (hi - lo) * i / (2 * spans);
            double[][] p = Points(points, at);
            double[] sum = new double[3];
            double total = 0;
            for (int i = 0; i < spans; i++)
            {
                double length = Span(p[2 * i], p[2 * i + 1], p[2 * i + 2]);
                for (int a = 0; a < 3; a++) sum[a] += length * (p[2 * i][a] + 4 * p[2 * i + 1][a] + p[2 * i + 2][a]) / 6;
                total += length;
            }
            if (!(total > 0)) throw new InvalidOperationException("a curve has no length");
            return new[] { sum[0] / total, sum[1] / total, sum[2] / total };
        }

        private static double Span(double[] a, double[] middle, double[] b)
        {
            double chord = Motion.Distance(a, b), halves = Motion.Distance(a, middle) + Motion.Distance(middle, b);
            return halves + (halves - chord) / 3;
        }

        private static double[][] Points(Func<double[], double[][]> read, double[] at)
        {
            double[][] p = read(at);
            if (p == null || p.Length != at.Length) throw new InvalidOperationException("pattern_path: the points of a curve could not be read");
            foreach (double[] q in p)
            {
                if (q == null || q.Length != 3) throw new InvalidOperationException("pattern_path: a point of a curve has no three coordinates");
                foreach (double v in q)
                    if (double.IsNaN(v) || double.IsInfinity(v)) throw new InvalidOperationException("pattern_path: a point of a curve is not finite");
            }
            return p;
        }
    }

    /// <summary>A chain of curves, end to end.</summary>
    public sealed class CurvePath
    {
        private const double Gap = 1e-3;
        private readonly List<CurvePiece> _pieces = new List<CurvePiece>();
        public readonly double Length;
        public readonly bool Closed;

        /// <summary>The curves in the path's order; one that runs the other way is turned around.</summary>
        public CurvePath(IList<CurvePiece> pieces)
        {
            if (pieces.Count == 0) throw new InvalidOperationException("pattern_path: the path is empty");
            CurvePiece first = pieces[0];
            if (pieces.Count > 1)
            {
                double[] end = first.At(first.Length), start = first.At(0);
                CurvePiece next = pieces[1];
                double[] a = next.At(0), b = next.At(next.Length);
                if (Motion.Distance(end, a) > Gap && Motion.Distance(end, b) > Gap
                    && (Motion.Distance(start, a) <= Gap || Motion.Distance(start, b) <= Gap)) first = first.Reversed();
            }
            _pieces.Add(first);
            for (int i = 1; i < pieces.Count; i++)
            {
                CurvePiece last = _pieces[i - 1], piece = pieces[i];
                double[] end = last.At(last.Length);
                if (Motion.Distance(end, piece.At(0)) > Gap)
                {
                    if (Motion.Distance(end, piece.At(piece.Length)) > Gap)
                        throw new InvalidOperationException("pattern_path: curve " + (i + 1) + " of the path doesn't meet the one before it");
                    piece = piece.Reversed();
                }
                _pieces.Add(piece);
            }
            foreach (CurvePiece piece in _pieces) Length += piece.Length;
            CurvePiece final = _pieces[_pieces.Count - 1];
            Closed = Motion.Distance(first.At(0), final.At(final.Length)) <= Gap;
        }

        private CurvePiece Find(double along, out double local)
        {
            if (Closed) { along %= Length; if (along < 0) along += Length; }
            else if (!(along >= -1e-6 && along <= Length + 1e-6))
                throw new InvalidOperationException("pattern_path_length: a copy would stand past the end of the path, which is "
                    + Units.Clean(Math.Round(Length, 3)).ToString(System.Globalization.CultureInfo.InvariantCulture) + " mm long");
            foreach (CurvePiece piece in _pieces)
            {
                if (along <= piece.Length + 1e-9) { local = Math.Max(0, Math.Min(piece.Length, along)); return piece; }
                along -= piece.Length;
            }
            CurvePiece last = _pieces[_pieces.Count - 1];
            local = last.Length;
            return last;
        }

        public double[] Point(double along)
        {
            double local;
            CurvePiece piece = Find(along, out local);
            return piece.At(local);
        }

        /// <summary>The unit direction of travel, from points on the same curve only, so never across a corner.</summary>
        public double[] Tangent(double along)
        {
            double at;
            CurvePiece piece = Find(along, out at);
            double h = Math.Min(1e-2, piece.Length * 1e-3);
            double[] d = new double[3];
            if (at >= h && at <= piece.Length - h)
            {
                double[] a = piece.At(at - h), b = piece.At(at + h);
                for (int i = 0; i < 3; i++) d[i] = b[i] - a[i];
            }
            else
            {
                double way = at < h ? h : -h;
                double[] a = piece.At(at), b = piece.At(at + way), c = piece.At(at + 2 * way);
                for (int i = 0; i < 3; i++) d[i] = (-3 * a[i] + 4 * b[i] - c[i]) * Math.Sign(way);
            }
            double n = Math.Sqrt(Geo.Dot(d, d));
            if (!(n > 0)) throw new InvalidOperationException("pattern_path: the path has no direction at a copy");
            return new[] { d[0] / n, d[1] / n, d[2] / n };
        }

        /// <summary>The normal of the plane the path lies in; null for a straight path.</summary>
        public double[] Normal()
        {
            double[][] t = new double[65][];
            for (int i = 0; i < t.Length; i++) t[i] = Tangent(Length * i / (t.Length - 1));
            double[] best = null;
            double size = 1e-6;
            foreach (double[] u in t)
            {
                double[] n = Geo.Cross(t[0], u);
                double s = Math.Sqrt(Geo.Dot(n, n));
                if (s > size) { size = s; best = new[] { n[0] / s, n[1] / s, n[2] / s }; }
            }
            if (best == null) return null;
            foreach (double[] u in t)
                if (Math.Abs(Geo.Dot(best, u)) > 1e-5)
                    throw new InvalidOperationException("pattern_orientation: copies that turn with a path need a path in one plane");
            return best;
        }

        /// <summary>How far along the path its point nearest to <paramref name="p"/> is.</summary>
        public double Nearest(double[] p)
        {
            const int steps = 256;
            int best = 0;
            double least = double.PositiveInfinity;
            for (int i = 0; i <= steps; i++)
            {
                double d = Motion.Distance(p, Point(Length * i / steps));
                if (d < least) { least = d; best = i; }
            }
            double lo = Length * Math.Max(0, best - 1) / steps, hi = Length * Math.Min(steps, best + 1) / steps;
            for (int i = 0; i < 80; i++)
            {
                double a = lo + (hi - lo) / 3, b = hi - (hi - lo) / 3;
                if (Motion.Distance(p, Point(a)) <= Motion.Distance(p, Point(b))) hi = b; else lo = a;
            }
            return (lo + hi) / 2;
        }
    }
}
