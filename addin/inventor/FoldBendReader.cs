using System;
using System.Collections.Generic;
using Inventor;

namespace Dutchman.Export.Inv
{
    // Reads a sheet-metal bend's faces. Members used, each documented under
    // https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/ :
    //   Bend.htm: Bend_IsFlat.htm, Bend_FrontFaces.htm, Bend_BackFaces.htm (a Bend has no angle, radius or axis of its own)
    //   Face_Geometry.htm, Face_PointOnFace.htm (inside the face), Face_Edges.htm
    //   Edge_Geometry.htm, Edge_Faces.htm, LineSegment_StartPoint.htm, LineSegment_EndPoint.htm
    //   Cylinder.htm (BasePoint, AxisVector, Radius), Plane_Normal.htm
    // All of them were introduced in version 2010 or earlier.
    internal static class FoldBendReader
    {
        internal static FoldBendSource Source(Bend bend)
        {
            return new FoldBendSource
            {
                Flat = delegate { return bend.IsFlat; },
                Front = delegate { return Side(bend.FrontFaces); },
                Back = delegate { return Side(bend.BackFaces); }
            };
        }

        private static IList<FoldBendFace> Side(Faces faces)
        {
            List<FoldBendFace> result = new List<FoldBendFace>();
            for (int i = 1; i <= faces.Count; i++)
            {
                Face face = faces[i];
                result.Add(new FoldBendFace
                {
                    Surface = delegate { return Surface(face); },
                    PointOnFace = delegate { return At(face.PointOnFace); },
                    StraightEdges = delegate { return StraightEdges(face); }
                });
            }
            return result;
        }

        private static FoldBendSurface Surface(Face face)
        {
            object geometry = face.Geometry;
            Cylinder cylinder = geometry as Cylinder;
            if (cylinder != null)
                return new FoldBendSurface { Point = At(cylinder.BasePoint), Direction = Along(cylinder.AxisVector), Radius = cylinder.Radius };
            Plane plane = geometry as Plane;
            if (plane != null) return new FoldBendSurface { Flat = true, Direction = Along(plane.Normal) };
            throw new InvalidOperationException("a bend face is neither a cylinder nor a plane");
        }

        private static IList<FoldBendEdge> StraightEdges(Face face)
        {
            List<FoldBendEdge> result = new List<FoldBendEdge>();
            Edges edges = face.Edges;
            for (int i = 1; i <= edges.Count; i++)
            {
                Edge edge = edges[i];
                LineSegment line = edge.Geometry as LineSegment;
                if (line == null) continue;
                FoldBendEdge found = new FoldBendEdge { Start = At(line.StartPoint), End = At(line.EndPoint) };
                bool own = false;
                Faces sides = edge.Faces;
                for (int k = 1; k <= sides.Count; k++)
                {
                    Face side = sides[k];
                    if (side.Equals(face)) { own = true; continue; }
                    Plane plane = side.Geometry as Plane;
                    if (plane != null) found.NeighborNormal = Along(plane.Normal);
                }
                // Without this, a flat bend face could pass for its own neighbor.
                if (!own) throw new InvalidOperationException("an edge of the bend face doesn't list that face");
                result.Add(found);
            }
            return result;
        }

        private static double[] At(Point p) { return new[] { p.X, p.Y, p.Z }; }
        private static double[] Along(UnitVector v) { return new[] { v.X, v.Y, v.Z }; }
    }
}
