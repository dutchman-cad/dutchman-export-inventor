using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>
    /// A loft's center line. SolidCraft carries the sections along it, square to it, as Inventor says it does.
    /// It wants one chain without corners that meets each section's plane, in the order of the sections.
    /// See docs/inventor-loft-mapping.md.
    /// </summary>
    public static class LoftCenterline
    {
        private sealed class Piece
        {
            public double[] Start, End, Leaves, Arrives; // in the sketch, mm; directions along the piece
            public List<double[]> Chords;
        }

        private static InvalidOperationException Refuse(string why)
        {
            return new InvalidOperationException("LoftFeature: the center line " + why);
        }

        public static JObj Check(SketchBuilder sketch, IList<string> curves, IList<LoftSectionRead> sections)
        {
            List<Piece> chain = Join(sketch, curves);
            LoftFrame frame = new LoftFrame(sketch.Plane);
            List<double[]> points = new List<double[]>();
            foreach (Piece piece in chain)
                foreach (double[] chord in piece.Chords)
                {
                    if (points.Count == 0) points.Add(frame.World(new[] { chord[0], chord[1] }));
                    points.Add(frame.World(new[] { chord[2], chord[3] }));
                }
            double[] places = new double[sections.Count];
            for (int i = 0; i < places.Length; i++) places[i] = Meets(points, sections[i], i + 1);
            for (int i = 2; i < places.Length; i++)
                if ((places[i] - places[i - 1]) * (places[1] - places[0]) <= 0)
                    throw Refuse("doesn't meet the sections in their order");
            if (places[0] == places[1]) throw Refuse("meets two sections at one place");
            return LoftWallCompatibility.Rail(sketch.Id, curves);
        }

        // Where the chain meets a section's plane, counted in chords. Of several places SolidCraft takes the one nearest
        // the centroid of the section's area. Any point inside the outline's circle around its middle could be that
        // centroid, so a second place has to be farther off by more than the width of that circle.
        private static double Meets(List<double[]> points, LoftSectionRead section, int number)
        {
            LoftFrame plane = new LoftFrame(section.Sketch.Plane);
            double reach;
            double[] middle = Middle(section, plane, out reach);
            double[] heights = new double[points.Count];
            for (int i = 0; i < heights.Length; i++)
            {
                plane.Local(points[i], out heights[i]);
                double size = Math.Sqrt(Geo.Dot(points[i], points[i]));
                if (Math.Abs(heights[i]) <= 1e-9 * (1 + size)) heights[i] = 0;
            }
            double best = -1, nearest = Double.MaxValue, next = Double.MaxValue;
            double[] way = null;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                double a = heights[i], b = heights[i + 1];
                bool last = i + 2 == points.Count;
                if (a == 0 && b == 0) throw Refuse("runs in the plane of section " + number);
                if (!(a == 0 || a * b < 0 || last && b == 0)) continue;
                double t = a / (a - b);
                double[] step = LoftFrame.Minus(points[i + 1], points[i]);
                double[] at = new[] { points[i][0] + t * step[0], points[i][1] + t * step[1], points[i][2] + t * step[2] };
                double distance = LoftFrame.Distance(at, middle);
                if (distance < nearest) { next = nearest; nearest = distance; best = i + t; way = step; }
                else if (distance < next) next = distance;
            }
            if (best < 0) throw Refuse("doesn't reach the plane of section " + number);
            if (next < Double.MaxValue && next - nearest <= 2 * reach)
                throw Refuse("meets the plane of section " + number + " at two places near it");
            // The chords turn by up to 0.006 rad on an arc, so this can't be tighter.
            double[] lean = Geo.Cross(Geo.Normalize(way), plane.Normal);
            if (Math.Sqrt(Geo.Dot(lean, lean)) > 0.007)
                throw Refuse("isn't square to section " + number + "; how Inventor turns such a section isn't documented");
            return best;
        }

        // The middle of the section's outline by length, and how far from it the outline reaches, in mm.
        private static double[] Middle(LoftSectionRead section, LoftFrame plane, out double reach)
        {
            double x = 0, y = 0, length = 0;
            foreach (Region region in section.Regions)
                foreach (Loop loop in region.Loops)
                    foreach (double[] b in loop.Boundary)
                    {
                        double l = LoftFrame.Distance(new[] { b[0], b[1] }, new[] { b[2], b[3] });
                        x += l * (b[0] + b[2]) / 2;
                        y += l * (b[1] + b[3]) / 2;
                        length += l;
                    }
            if (!(length > 0)) throw new InvalidOperationException("LoftFeature: a section without an outline");
            x /= length;
            y /= length;
            reach = 0;
            foreach (Region region in section.Regions)
                foreach (Loop loop in region.Loops)
                    foreach (double[] b in loop.Boundary)
                        reach = Math.Max(reach, Units.CmToMmFactor * Math.Max(LoftFrame.Distance(new[] { b[0], b[1] }, new[] { x, y }),
                            LoftFrame.Distance(new[] { b[2], b[3] }, new[] { x, y })));
            return plane.World(new[] { Units.CmToMmFactor * x, Units.CmToMmFactor * y });
        }

        private static List<Piece> Join(SketchBuilder sketch, IList<string> curves)
        {
            if (curves.Count == 0) throw Refuse("is empty");
            List<Piece> chain = new List<Piece>();
            foreach (string id in curves) chain.Add(Read(sketch, id));
            for (int i = 0; i < chain.Count; i++)
            {
                if (i == 0)
                {
                    if (chain.Count > 1 && !Near(chain[0].End, chain[1].Start) && !Near(chain[0].End, chain[1].End)) Turn(chain[0]);
                    continue;
                }
                double[] at = chain[i - 1].End;
                if (!Near(chain[i].Start, at)) Turn(chain[i]);
                if (!Near(chain[i].Start, at)) throw Refuse("isn't one chain of curves in order");
                double[] a = chain[i - 1].Arrives, b = chain[i].Leaves;
                if (Math.Abs(a[0] * b[1] - a[1] * b[0]) > 1e-6 || a[0] * b[0] + a[1] * b[1] < 0) throw Refuse("has a corner");
            }
            if (Near(chain[0].Start, chain[chain.Count - 1].End)) throw Refuse("is closed");
            return chain;
        }

        private static bool Near(double[] a, double[] b) { return LoftFrame.Distance(a, b) <= 1e-6; }

        private static double[] Unit(double x, double y)
        {
            double length = Math.Sqrt(x * x + y * y);
            if (!(length > 0)) throw Refuse("has a curve without a direction");
            return new[] { x / length, y / length };
        }

        private static void Turn(Piece piece)
        {
            double[] swap = piece.Start; piece.Start = piece.End; piece.End = swap;
            swap = piece.Leaves;
            piece.Leaves = new[] { -piece.Arrives[0], -piece.Arrives[1] };
            piece.Arrives = new[] { -swap[0], -swap[1] };
            List<double[]> back = new List<double[]>();
            for (int i = piece.Chords.Count - 1; i >= 0; i--)
            {
                double[] c = piece.Chords[i];
                back.Add(new[] { c[2], c[3], c[0], c[1] });
            }
            piece.Chords = back;
        }

        private static Piece Read(SketchBuilder sketch, string id)
        {
            JObj curve = sketch.Curve(id);
            if (curve == null) throw Refuse("uses a curve that isn't exported");
            if (Equals(curve.Get("construction"), true)) throw Refuse("uses a construction curve");
            Loop chords = new Loop(true);
            if (curve.Has("knots"))
            {
                JArr points = (JArr)curve.Get("points");
                double[] poles = new double[2 * points.Count];
                for (int i = 0; i < points.Count; i++)
                {
                    double[] pole = LoftFrame.Numbers(points[i]);
                    poles[2 * i] = pole[0]; poles[2 * i + 1] = pole[1];
                }
                int n = poles.Length;
                ModelBuilder.AddNurbsBoundary(chords, new NurbsData { Degree = Convert.ToInt32(curve.Get("degree")), Poles = poles,
                    Knots = LoftFrame.Numbers(curve.Get("knots")),
                    Weights = curve.Has("weights") ? LoftFrame.Numbers(curve.Get("weights")) : new double[0] }, 0);
                return new Piece { Start = new[] { poles[0], poles[1] }, End = new[] { poles[n - 2], poles[n - 1] },
                    Leaves = Unit(poles[2] - poles[0], poles[3] - poles[1]),
                    Arrives = Unit(poles[n - 2] - poles[n - 4], poles[n - 1] - poles[n - 3]), Chords = chords.Boundary };
            }
            if (!curve.Has("start")) throw Refuse("is closed");
            double[] s = LoftFrame.Numbers(curve.Get("start")), e = LoftFrame.Numbers(curve.Get("end"));
            if (!curve.Has("center"))
            {
                double[] along = Unit(e[0] - s[0], e[1] - s[1]);
                return new Piece { Start = s, End = e, Leaves = along, Arrives = along,
                    Chords = new List<double[]> { new[] { s[0], s[1], e[0], e[1] } } };
            }
            double[] c = LoftFrame.Numbers(curve.Get("center"));
            ModelBuilder.AddArcBoundary(chords, c[0], c[1], (double)curve.Get("radius_mm"),
                Math.Atan2(s[1] - c[1], s[0] - c[0]), (double)curve.Get("sweep_deg") * Math.PI / 180);
            // The model's arcs run counter-clockwise from their start.
            return new Piece { Start = s, End = e, Leaves = Unit(c[1] - s[1], s[0] - c[0]), Arrives = Unit(c[1] - e[1], e[0] - c[0]),
                Chords = chords.Boundary };
        }
    }
}
