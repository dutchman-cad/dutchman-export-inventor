using System;
using System.Collections.Generic;
using Inventor;

namespace Dutchman.Export.Inv
{
    // Reads a planar face that a loft starts or ends on. The decisions are in LoftSections.
    // Same members as FoldBendReader and the 3D sweep path: Face.Geometry, Face.Edges, Edge.Geometry, Edge.Faces,
    // LineSegment, Arc3d, Plane, and Cylinder. New here, and assumed: a full round edge gives a Circle with
    // Center, Normal, and Radius.
    internal static class LoftFaceReader
    {
        internal static LoftFace Read(Face face)
        {
            Plane plane = face.Geometry as Plane;
            if (plane == null) throw new InvalidOperationException("the face is not flat");
            LoftFace result = new LoftFace { Point = At(plane.RootPoint), Normal = Along(plane.Normal) };
            Edges edges = face.Edges;
            for (int i = 1; i <= edges.Count; i++)
            {
                Edge edge = edges[i];
                LoftEdge read = Curve(edge.Geometry);
                // A wall is only needed for a tangent end, which names what is missing.
                try { read.Wall = Wall(face, edge); }
                catch (Exception) { read.Wall = null; }
                result.Edges.Add(read);
            }
            return result;
        }

        private static LoftEdge Curve(object geometry)
        {
            LineSegment line = geometry as LineSegment;
            if (line != null) return new LoftEdge { Start = At(line.StartPoint), End = At(line.EndPoint) };
            Arc3d arc = geometry as Arc3d;
            if (arc != null)
                return new LoftEdge { Start = At(arc.StartPoint), End = At(arc.EndPoint), Center = At(arc.Center),
                    Normal = Along(arc.Normal), Radius = arc.Radius, Sweep = arc.SweepAngle };
            Circle circle = geometry as Circle;
            if (circle != null)
                return new LoftEdge { Center = At(circle.Center), Normal = Along(circle.Normal), Radius = circle.Radius };
            throw new InvalidOperationException("the face has an edge that isn't a line, an arc, or a circle");
        }

        private static LoftWall Wall(Face face, Edge edge)
        {
            Faces sides = edge.Faces;
            Face other = null;
            bool own = false;
            for (int k = 1; k <= sides.Count; k++)
            {
                Face side = sides[k];
                if (side.Equals(face)) { own = true; continue; }
                if (other != null) return null;
                other = side;
            }
            // Without this, the face could pass for its own neighbor.
            if (!own || other == null) return null;
            object geometry = other.Geometry;
            Plane plane = geometry as Plane;
            if (plane != null) return new LoftWall { Flat = true, Direction = Along(plane.Normal) };
            Cylinder cylinder = geometry as Cylinder;
            return new LoftWall { Direction = cylinder == null ? null : Along(cylinder.AxisVector) };
        }

        private static double[] At(Point p) { return new[] { p.X, p.Y, p.Z }; }
        private static double[] Along(UnitVector v) { return new[] { v.X, v.Y, v.Z }; }
    }
}
