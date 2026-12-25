using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>
    /// The drawn curves of one sketch as equations, in millimeters. It answers two questions about a constraint
    /// or dimension: does it hold where the curves are drawn, and does it hold anything that isn't held already?
    /// SolidCraft joins ends drawn at the same place, so they are one point here too, and an end at the
    /// sketch's origin is held there.
    /// </summary>
    public sealed class SketchSystem
    {
        /// <summary>How far a relation may be off (mm, or radians) and still hold. SolidCraft uses the same.</summary>
        public const double Holds = 1e-6;
        // A row of which less than this share is left is a combination of the rows before it.
        private const double Dependent = 1e-6;
        // The step of the difference quotients. Lengths are in mm.
        private const double Step = 1e-4;
        // The check takes about rows x rows x coordinates. Past this many it is left to SolidCraft.
        private const int MostCoordinates = 1200;

        public sealed class Shape
        {
            public string Id, Kind; // "line", "arc", "circle", or "spline"
            public int A = -1, B = -1, C = -1, R = -1; // start, end, center, and radius
            public bool Round { get { return Kind == "arc" || Kind == "circle"; } }

            public int[] Coordinates()
            {
                List<int> all = new List<int>();
                foreach (int p in new[] { A, B, C })
                    if (p >= 0) { all.Add(p); all.Add(p + 1); }
                if (R >= 0) all.Add(R);
                return all.ToArray();
            }
        }

        private readonly List<double> _values = new List<double>();
        private readonly HashSet<int> _held = new HashSet<int>();
        private readonly Dictionary<string, Shape> _shapes = new Dictionary<string, Shape>();
        private readonly List<int> _points = new List<int>();
        private readonly List<double[]> _rows = new List<double[]>();
        private double[] _x;

        public SketchSystem(SketchBuilder sketch)
        {
            int origin = PointAt(0, 0);
            _held.Add(origin); _held.Add(origin + 1);
            foreach (JObj curve in sketch.Curves()) Add(curve);
            foreach (double[] point in sketch.FreePoints()) PointAt(point[0], point[1]);
            _x = _values.ToArray();
            foreach (Shape shape in _shapes.Values)
            {
                if (shape.Kind != "arc") continue;
                Shape arc = shape;
                foreach (int end in new[] { arc.A, arc.B })
                {
                    int e = end;
                    Write(new Func<double[], double>[] { x => Distance(x, e, arc.C) - x[arc.R] }, arc.Coordinates());
                }
            }
        }

        private void Add(JObj curve)
        {
            Shape shape = new Shape { Id = (string)curve.Get("id") };
            if (curve.Has("degree"))
            {
                JArr poles = (JArr)curve.Get("points");
                shape.Kind = "spline";
                shape.A = PointAt((JArr)poles[0]);
                shape.B = PointAt((JArr)poles[poles.Count - 1]);
            }
            else if (curve.Has("radius_mm"))
            {
                bool arc = curve.Has("sweep_deg");
                shape.Kind = arc ? "arc" : "circle";
                shape.C = PointAt((JArr)curve.Get("center"));
                if (arc)
                {
                    shape.A = PointAt((JArr)curve.Get("start"));
                    shape.B = PointAt((JArr)curve.Get("end"));
                }
                shape.R = _values.Count;
                _values.Add((double)curve.Get("radius_mm"));
            }
            else
            {
                shape.Kind = "line";
                shape.A = PointAt((JArr)curve.Get("start"));
                shape.B = PointAt((JArr)curve.Get("end"));
            }
            _shapes[shape.Id] = shape;
            if (!Equals(curve.Get("projected"), true)) return;
            foreach (int c in shape.Coordinates()) _held.Add(c);
        }

        private int PointAt(JArr at) { return PointAt((double)at[0], (double)at[1]); }

        private int PointAt(double x, double y)
        {
            int found = Find(x, y);
            if (found >= 0) return found;
            int index = _values.Count;
            _values.Add(x);
            _values.Add(y);
            _points.Add(index);
            return index;
        }

        /// <summary>The point drawn here, or -1.</summary>
        public int Find(double x, double y)
        {
            foreach (int p in _points)
                if (Math.Abs(_values[p] - x) < Holds && Math.Abs(_values[p + 1] - y) < Holds) return p;
            return -1;
        }

        public Shape ShapeOf(string id)
        {
            Shape shape;
            return id != null && _shapes.TryGetValue(id, out shape) ? shape : null;
        }

        /// <summary>Keep a drawn point where it is, as a projected one is.</summary>
        public void Hold(int point) { _held.Add(point); _held.Add(point + 1); }

        public double X(int point) { return _x[point]; }
        public double Y(int point) { return _x[point + 1]; }
        public double Value(Func<double[], double> measure) { return measure(_x); }

        /// <summary>The largest amount by which the equations miss where the curves are drawn.</summary>
        public double Miss(Func<double[], double>[] equations)
        {
            double worst = 0;
            foreach (Func<double[], double> equation in equations)
            {
                double miss = Math.Abs(equation(_x));
                if (Double.IsNaN(miss)) return Double.PositiveInfinity;
                worst = Math.Max(worst, miss);
            }
            return worst;
        }

        /// <summary>Take the equations in. False when what is held already implies every one of them.</summary>
        public bool Write(Func<double[], double>[] equations, int[] coordinates)
        {
            if (_x.Length > MostCoordinates) return true;
            bool adds = false;
            foreach (Func<double[], double> equation in equations)
            {
                double[] row = new double[_x.Length];
                double[] moved = (double[])_x.Clone();
                foreach (int c in new HashSet<int>(coordinates))
                {
                    if (_held.Contains(c)) continue;
                    moved[c] = _x[c] + Step;
                    double more = equation(moved);
                    moved[c] = _x[c] - Step;
                    double less = equation(moved);
                    moved[c] = _x[c];
                    row[c] = (more - less) / (2 * Step);
                }
                double whole = Length(row);
                if (!(whole > 1e-9)) continue;
                // Twice, so that rounding in the first pass doesn't look like something new.
                for (int pass = 0; pass < 2; pass++)
                    foreach (double[] known in _rows)
                    {
                        double share = 0;
                        for (int i = 0; i < row.Length; i++) share += known[i] * row[i];
                        for (int i = 0; i < row.Length; i++) row[i] -= share * known[i];
                    }
                double left = Length(row);
                if (left <= Dependent * whole) continue;
                for (int i = 0; i < row.Length; i++) row[i] /= left;
                _rows.Add(row);
                adds = true;
            }
            return adds;
        }

        private static double Length(double[] row)
        {
            double sum = 0;
            foreach (double v in row) sum += v * v;
            return Math.Sqrt(sum);
        }

        // ---- measures ----

        public static double Distance(double[] x, int p, int q)
        {
            double dx = x[q] - x[p], dy = x[q + 1] - x[p + 1];
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>How far point p is to the left of the line from a to b.</summary>
        public static double Side(double[] x, int a, int b, int p)
        {
            double ux = x[b] - x[a], uy = x[b + 1] - x[a + 1];
            return (ux * (x[p + 1] - x[a + 1]) - uy * (x[p] - x[a])) / Math.Sqrt(ux * ux + uy * uy);
        }

        /// <summary>The sine (cross) or cosine (dot) of the angle from one line to another.</summary>
        public static double Turn(double[] x, Shape one, Shape two, bool cross)
        {
            double ux = x[one.B] - x[one.A], uy = x[one.B + 1] - x[one.A + 1];
            double vx = x[two.B] - x[two.A], vy = x[two.B + 1] - x[two.A + 1];
            double size = Math.Sqrt((ux * ux + uy * uy) * (vx * vx + vy * vy));
            return (cross ? ux * vy - uy * vx : ux * vx + uy * vy) / size;
        }
    }
}
