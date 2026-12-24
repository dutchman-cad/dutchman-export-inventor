using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>
    /// Where a hole ends. A hole to a face, between two faces, or in two directions becomes a start and a depth, which
    /// the faces that the hole left have to confirm. Lengths in cm, angles in radians.
    /// </summary>
    public sealed class HoleEnds
    {
        public double Depth;
        /// <summary>The included angle of the drill point; pi is a flat bottom.</summary>
        public double TipAngle;

        /// <summary>How far each start is from a plane square to the hole. It has to be the same for every hole.</summary>
        public static double ToPlane(IList<double[]> starts, double[] direction, double[] point, double[] normal, string what)
        {
            double[] along = Geo.Normalize(direction), square = Geo.Normalize(normal);
            if (!(Math.Abs(Math.Abs(Geo.Dot(square, along)) - 1) <= 1e-9))
                throw new InvalidOperationException("HoleFeature: " + what + " is slanted to the hole; the shape of its end is not known");
            double depth = Double.NaN;
            foreach (double[] start in starts)
            {
                double one = HoleShape.Along(point, start, along);
                if (!Double.IsNaN(depth) && Math.Abs(one - depth) > HoleShape.Tol)
                    throw new InvalidOperationException("HoleFeature: " + what + " is not equally far from every hole");
                depth = one;
            }
            if (Double.IsNaN(depth) || Double.IsInfinity(depth))
                throw new InvalidOperationException("HoleFeature: the distance to " + what + " could not be read");
            return depth;
        }

        /// <summary>
        /// The end of a hole that Inventor describes by a face, checked on the body. A drill point can start at the
        /// face or end there: the body shows which.
        /// </summary>
        public static HoleEnds Confirm(double depth, IEnumerable<HoleShape> shapes, string what)
        {
            if (!(depth > HoleShape.Tol))
                throw new InvalidOperationException("HoleFeature: " + what + " lies at or behind the start of the hole");
            HoleEnds point = null;
            bool seen = false;
            foreach (HoleShape shape in shapes)
            {
                if (Double.IsNaN(shape.End)) continue;
                seen = true;
                if (shape.End > depth + HoleShape.Tol)
                    throw new InvalidOperationException("HoleFeature: the hole goes past " + what);
                if (!shape.HasTip) continue; // a flat bottom, or it came out of the body first
                HoleEnds one = new HoleEnds { TipAngle = shape.TipAngle };
                if (Math.Abs(shape.End - depth) <= HoleShape.Tol) one.Depth = depth;
                else if (Math.Abs(shape.End + shape.TipHeight - depth) <= HoleShape.Tol) one.Depth = shape.End;
                else throw new InvalidOperationException("HoleFeature: the hole ends before " + what);
                if (point != null && (Math.Abs(point.Depth - one.Depth) > HoleShape.Tol || Math.Abs(point.TipAngle - one.TipAngle) > 1e-6))
                    throw new InvalidOperationException("HoleFeature: its holes end differently at " + what);
                point = one;
            }
            if (!seen)
                throw new InvalidOperationException("HoleFeature: no cylinder of the hole shows where it ends at " + what);
            return point ?? new HoleEnds { Depth = depth, TipAngle = Math.PI };
        }

        /// <summary>
        /// The depth of a spotface hole from its start. Inventor's depth can start there or at the floor of the
        /// spotface; only a hole that shows its end tells which.
        /// </summary>
        public static double SpotFaceDepth(double depth, double head, IEnumerable<HoleShape> shapes)
        {
            bool seen = false, beyond = false, point = false;
            foreach (HoleShape shape in shapes)
            {
                if (Double.IsNaN(shape.End)) continue;
                seen = true;
                if (shape.End > depth + head + HoleShape.Tol)
                    throw new InvalidOperationException("HoleFeature: the spotface hole is deeper than its stated depths");
                if (shape.End > depth + HoleShape.Tol) beyond = true;
                else if (shape.HasTip)
                {
                    if (Math.Abs(shape.End - depth) > HoleShape.Tol)
                        throw new InvalidOperationException("HoleFeature: the spotface hole is shallower than its stated depth");
                    point = true;
                }
            }
            if (!seen)
                throw new InvalidOperationException("HoleFeature: SpotFaceDepth: no cylinder of the hole shows whether its depth starts at the face or at the spotface's floor");
            if (beyond && point) throw new InvalidOperationException("HoleFeature: its spotface holes end at different depths");
            return beyond || depth <= head + HoleShape.Tol ? depth + head : depth;
        }

        /// <summary>
        /// A length that reaches past a box from every start, whichever way: a through hole then doesn't depend on
        /// where the part begins.
        /// </summary>
        public static double Reach(IEnumerable<double[]> starts, double[] boxMin, double[] boxMax)
        {
            double reach = 0;
            foreach (double[] start in starts)
            {
                double square = 0;
                for (int i = 0; i < 3; i++)
                    square += Math.Pow(Math.Max(Math.Abs(boxMin[i] - start[i]), Math.Abs(boxMax[i] - start[i])), 2);
                reach = Math.Max(reach, Math.Sqrt(square));
            }
            if (!(reach > 0) || Double.IsInfinity(reach))
                throw new InvalidOperationException("HoleFeature: the size of the part could not be read for a through hole");
            return Math.Ceiling(reach + 1);
        }

        /// <summary>Whether depths have to be counted from the start itself, because the face there isn't known to be at it.</summary>
        public static bool FromPosition(IEnumerable<HoleShape> shapes)
        {
            foreach (HoleShape shape in shapes)
                if (Double.IsNaN(shape.Start) || Math.Abs(shape.Start) > HoleShape.Tol) return true;
            return false;
        }

        /// <summary>Whether a face is known to lie away from the start of a hole: the start is in the air, or extended.</summary>
        public static bool StartsApart(IEnumerable<HoleShape> shapes)
        {
            foreach (HoleShape shape in shapes)
                if (Math.Abs(shape.Start) > HoleShape.Tol) return true; // false for NaN
            return false;
        }

        /// <summary>
        /// Whether a countersink's cone doesn't begin at the start of the hole: SolidCraft puts it on the face the hole
        /// enters. A cone that a later step only cut shorter still has the right width where it begins.
        /// </summary>
        public static bool CountersinkApart(IEnumerable<HoleShape> shapes, double diameter, double angle)
        {
            foreach (HoleShape shape in shapes)
            {
                if (!(Math.Abs(shape.Start) > HoleShape.Tol)) continue; // at the start, or not known
                double cone = diameter / 2 - shape.Start * Math.Tan(angle / 2);
                bool shortened = shape.Start > 0
                    && Math.Abs(shape.StartRadius - Math.Max(cone, shape.Radius)) <= 10 * HoleShape.Tol;
                if (!shortened) return true;
            }
            return false;
        }

        /// <summary>
        /// Refuses a hole that starts inside the body: SolidCraft would cut the material before its start too.
        /// <paramref name="place"/> says "inside", "outside", or "on" for a point. Gives a warning when it can't say.
        /// </summary>
        public static string CheckStart(string name, IEnumerable<double[]> starts, double[] direction, Func<double[], string> place)
        {
            double[] back = Geo.Negate(Geo.Normalize(direction));
            foreach (double[] start in starts)
            {
                string where;
                try { where = place(HoleShape.Move(start, back, 1e-3)); }
                catch (Exception ex)
                {
                    return name + ": HoleFeature: whether it starts inside the body could not be read (" + ex.Message
                        + "); compare it with Inventor";
                }
                if (where == "inside")
                    throw new InvalidOperationException("HoleFeature: the body has material right before the start of the hole. It starts inside the body, or a later step closed it");
                if (where != "outside" && where != "on")
                    return name + ": HoleFeature: whether it starts inside the body is not known (" + where + "); compare it with Inventor";
            }
            return null;
        }
    }
}
