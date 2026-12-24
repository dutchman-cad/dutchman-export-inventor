using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>
    /// Where a hole starts that isn't placed on sketch points, and which way it goes. Inventor states the plane and
    /// the distances, but not on which side of an edge or a plane the hole is: its faces show that. Lengths in cm.
    /// </summary>
    public sealed class HolePlacement
    {
        public double[] Start;
        public double[] Direction;

        /// <summary>By distances from two straight edges. Each edge is a point on it and its direction.</summary>
        public static HolePlacement Linear(double[] planePoint, double[] planeNormal, IList<double[][]> edges,
            IList<double> distances, IList<HoleFace> faces)
        {
            if (edges.Count != 2 || distances.Count != 2)
                throw new InvalidOperationException("linear hole placement: two reference edges and their distances are required");
            double[] normal = Direct(planeNormal, "linear hole placement: plane normal");
            double[] found = null;
            foreach (HoleFace face in faces)
            {
                if (face.Cone || Math.Abs(Math.Abs(Geo.Dot(Geo.Normalize(face.Axis), normal)) - 1) > 1e-9) continue;
                double[] center = OnPlane(face.Point, planePoint, normal);
                bool fits = true;
                for (int i = 0; i < 2; i++)
                {
                    double[] along = Direct(edges[i][1], "linear hole placement: reference edge " + (i + 1));
                    // An edge can lie off the plane, below a chamfer for example: only its distance in the plane counts.
                    double[] side = Geo.Cross(normal, along);
                    double length = Math.Sqrt(Geo.Dot(side, side));
                    if (length < 1e-6)
                        throw new InvalidOperationException("linear hole placement: reference edge " + (i + 1) + " is square to the plane");
                    double apart = Math.Abs(HoleShape.Along(center, edges[i][0], side)) / length;
                    if (Math.Abs(apart - Math.Abs(distances[i])) > HoleShape.Tol) fits = false;
                }
                if (!fits) continue;
                if (found != null && !Geo.Close(found, center, HoleShape.Tol))
                    throw new InvalidOperationException("linear hole placement: two places have the stated distances from the edges");
                found = center;
            }
            if (found == null)
                throw new InvalidOperationException("linear hole placement: no cylinder of the hole has the stated distances from both edges");
            return Into(found, normal, faces, "linear hole placement");
        }

        /// <summary>At the center of a round edge or face, on the placement plane.</summary>
        public static HolePlacement Concentric(double[] planePoint, double[] planeNormal, double[] center, IList<HoleFace> faces)
        {
            double[] normal = Direct(planeNormal, "concentric hole placement: plane normal");
            return Into(OnPlane(center, planePoint, normal), normal, faces, "concentric hole placement");
        }

        /// <summary>On a work point, along an axis, an edge, or a plane's normal.</summary>
        public static HolePlacement OnPoint(double[] point, double[] along, IList<HoleFace> faces)
        {
            return Into(point, Direct(along, "hole on a point: direction"), faces, "hole on a point");
        }

        /// <summary>The faces show on which side of its start the hole lies.</summary>
        private static HolePlacement Into(double[] start, double[] along, IList<HoleFace> faces, string what)
        {
            HoleShape shape = HoleShape.At(start, along, faces);
            if (!shape.Measured)
                throw new InvalidOperationException(what + ": no cylinder of the hole is on its axis, so its direction can't be read");
            if (Double.IsNaN(shape.Start) || Double.IsNaN(shape.End))
                throw new InvalidOperationException(what + ": the round edges of the hole are cut, so its direction can't be read");
            double lo = Lowest(start, along, faces), hi = Highest(start, along, faces);
            if (lo >= -HoleShape.Tol) return new HolePlacement { Start = start, Direction = along };
            if (hi <= HoleShape.Tol) return new HolePlacement { Start = start, Direction = Geo.Negate(along) };
            throw new InvalidOperationException(what + ": the hole lies on both sides of its start, so its direction can't be read");
        }

        private static double Lowest(double[] start, double[] along, IList<HoleFace> faces)
        {
            return -Highest(start, Geo.Negate(along), faces);
        }

        private static double Highest(double[] start, double[] along, IList<HoleFace> faces)
        {
            double highest = Double.NegativeInfinity;
            foreach (HoleFace face in faces)
            {
                if (HoleShape.Off(face.Point, start, along) > HoleShape.Tol
                    || Math.Abs(Math.Abs(Geo.Dot(Geo.Normalize(face.Axis), along)) - 1) > 1e-9) continue;
                foreach (double[] rim in face.Rims) highest = Math.Max(highest, HoleShape.Along(rim, start, along));
            }
            return highest;
        }

        private static double[] OnPlane(double[] point, double[] planePoint, double[] normal)
        {
            return HoleShape.Move(point, normal, -HoleShape.Along(point, planePoint, normal));
        }

        private static double[] Direct(double[] vector, string what)
        {
            double[] unit = Geo.Normalize(vector);
            if (!(Math.Abs(Geo.Dot(unit, unit) - 1) < 1e-9)) throw new InvalidOperationException(what + " has no direction");
            return unit;
        }
    }
}
