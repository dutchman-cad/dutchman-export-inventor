using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>One round face that a hole left in the finished part. Lengths in cm, angles in radians.</summary>
    public sealed class HoleFace
    {
        /// <summary>A cone (a drill point or a countersink) instead of a cylinder.</summary>
        public bool Cone;
        /// <summary>The cylinder's radius. A cone has its rims' radii instead.</summary>
        public double Radius;
        /// <summary>A cone's angle between its axis and its side.</summary>
        public double HalfAngle;
        public double[] Point;
        public double[] Axis;
        /// <summary>The round edges of the face: center x, y, z, and radius.</summary>
        public readonly List<double[]> Rims = new List<double[]>();
        /// <summary>Whether another edge bounds the face too, so its rims don't tell where it ends.</summary>
        public bool OtherEdges;

        /// <summary>Adds a round edge. One that isn't round the axis is another edge, and two arcs of one circle are one rim.</summary>
        public void AddRim(double[] center, double radius)
        {
            if (HoleShape.Off(center, Point, Geo.Normalize(Axis)) > HoleShape.Tol) { OtherEdges = true; return; }
            foreach (double[] rim in Rims)
                if (Math.Abs(rim[3] - radius) <= HoleShape.Tol && Geo.Close(new[] { rim[0], rim[1], rim[2] }, center, HoleShape.Tol)) return;
            Rims.Add(new[] { center[0], center[1], center[2], radius });
        }
    }

    /// <summary>
    /// What one hole cut, measured along its axis from the point Inventor starts it at. Inventor's options say what
    /// was asked for; this says what the body has. A value that the faces don't show is NaN.
    /// </summary>
    public sealed class HoleShape
    {
        /// <summary>Lengths that differ by less are the same (cm).</summary>
        public const double Tol = 1e-5;

        /// <summary>The radius of the narrowest cylinder: the drilled hole itself.</summary>
        public double Radius = Double.NaN;
        /// <summary>Where the hole's first face begins and its narrowest cylinder ends.</summary>
        public double Start = Double.NaN, End = Double.NaN;
        /// <summary>The widest radius where the hole's first face begins.</summary>
        public double StartRadius = Double.NaN;
        /// <summary>The included angle of the drill point (radians), or NaN when no point is left in the body.</summary>
        public double TipAngle = Double.NaN;

        public bool Measured { get { return !Double.IsNaN(Radius); } }

        public static HoleShape At(double[] start, double[] direction, IEnumerable<HoleFace> faces)
        {
            HoleShape shape = new HoleShape();
            double[] along = Geo.Normalize(direction);
            List<HoleFace> own = new List<HoleFace>();
            foreach (HoleFace face in faces) if (OnAxis(face, start, along)) own.Add(face);
            foreach (HoleFace face in own)
                if (!face.Cone && !(face.Radius >= shape.Radius)) shape.Radius = face.Radius;
            if (!shape.Measured) return shape;

            double first = Double.PositiveInfinity, last = Double.NegativeInfinity;
            bool startKnown = true, endKnown = true;
            foreach (HoleFace face in own)
            {
                bool bore = !face.Cone && Math.Abs(face.Radius - shape.Radius) <= Tol;
                // A drill point has one rim, where the cylinder ends, so it hides neither end.
                if (!IsPoint(face, shape.Radius) && (face.OtherEdges || face.Rims.Count < 2))
                {
                    startKnown = false;
                    if (bore) endKnown = false;
                }
                foreach (double[] rim in face.Rims)
                {
                    double t = Along(rim, start, along);
                    first = Math.Min(first, t);
                    if (bore) last = Math.Max(last, t);
                }
            }
            if (startKnown && first < Double.PositiveInfinity)
            {
                shape.Start = first;
                shape.StartRadius = 0;
                foreach (HoleFace face in own)
                    foreach (double[] rim in face.Rims)
                        if (Math.Abs(Along(rim, start, along) - first) <= Tol) shape.StartRadius = Math.Max(shape.StartRadius, rim[3]);
            }
            if (!endKnown || last == Double.NegativeInfinity) return shape;
            shape.End = last;
            foreach (HoleFace face in own)
                if (IsPoint(face, shape.Radius) && Math.Abs(Along(face.Rims[0], start, along) - last) <= Tol)
                    shape.TipAngle = 2 * face.HalfAngle;
            return shape;
        }

        public bool HasTip { get { return !Double.IsNaN(TipAngle); } }

        /// <summary>How far the drill point goes on past the end of the cylinder.</summary>
        public double TipHeight { get { return HasTip ? Radius / Math.Tan(TipAngle / 2) : 0; } }

        /// <summary>Whether the whole hole lies behind its start, so it was drilled the other way.</summary>
        public bool Behind { get { return !Double.IsNaN(Start) && !Double.IsNaN(End) && Math.Max(Start, End) <= Tol; } }

        private static bool IsPoint(HoleFace face, double radius)
        {
            return face.Cone && !face.OtherEdges && face.Rims.Count == 1 && Math.Abs(face.Rims[0][3] - radius) <= Tol
                && face.HalfAngle > 0 && face.HalfAngle < Math.PI / 2;
        }

        private static bool OnAxis(HoleFace face, double[] start, double[] along)
        {
            if (Math.Abs(Math.Abs(Geo.Dot(Geo.Normalize(face.Axis), along)) - 1) > 1e-9) return false;
            return Off(face.Point, start, along) <= Tol;
        }

        public static double Along(double[] point, double[] start, double[] along)
        {
            return Geo.Dot(new[] { point[0] - start[0], point[1] - start[1], point[2] - start[2] }, along);
        }

        /// <summary>How far a point is from the line through start.</summary>
        public static double Off(double[] point, double[] start, double[] along)
        {
            double t = Along(point, start, along);
            double[] rest = { point[0] - start[0] - t * along[0], point[1] - start[1] - t * along[1], point[2] - start[2] - t * along[2] };
            return Math.Sqrt(Geo.Dot(rest, rest));
        }

        public static double[] Move(double[] point, double[] along, double by)
        {
            return new[] { point[0] + along[0] * by, point[1] + along[1] * by, point[2] + along[2] * by };
        }

        /// <summary>
        /// The one value that every hole of a feature shows. NaN when no hole shows it. Two different values are
        /// refused: the feature is then not the same hole at every point.
        /// </summary>
        public static double Agreed(IEnumerable<HoleShape> shapes, Func<HoleShape, double> value, string what)
        {
            double agreed = Double.NaN;
            foreach (HoleShape shape in shapes)
            {
                double one = value(shape);
                if (Double.IsNaN(one)) continue;
                if (!Double.IsNaN(agreed) && Math.Abs(one - agreed) > Tol)
                    throw new InvalidOperationException("HoleFeature: its holes differ in " + what);
                agreed = one;
            }
            return agreed;
        }
    }
}
