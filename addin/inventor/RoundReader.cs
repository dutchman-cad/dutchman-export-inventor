using System;
using System.Collections.Generic;
using System.Reflection;
using Inventor;

namespace Dutchman.Export.Inv
{
    /// <summary>What Inventor states of a fillet or chamfer. The history marker is just before the step.</summary>
    internal sealed class RoundInputs
    {
        public readonly List<RoundSet> Sets = new List<RoundSet>();
        public readonly List<string> Bodies = new List<string>();
        /// <summary>Inventor's automatic edge chain. Null when unread.</summary>
        public bool? Chain;
        /// <summary>"all rounds" or "all fillets". Null for picked edges.</summary>
        public string Every;
        public bool? RollingCorners;
        public JArr Setbacks;
        /// <summary>Why the step can't be exported although it was read.</summary>
        public string Refusal;
    }

    /// <summary>The faces a step made. The history marker is just after it. A null field couldn't be read.</summary>
    internal sealed class FinishedRound
    {
        public int? Count;
        public double? Area;
        public List<FlatFace> Flats;
        public Func<double[], double> Distance;
    }

    /// <summary>
    /// Reads the edges and faces of fillets and chamfers. RoundPlan decides what they mean. Members that no part has
    /// confirmed yet are read late-bound, so a release without them still compiles; docs/inventor-rounds.md lists them.
    /// </summary>
    internal static class RoundReader
    {
        internal static RoundEdge Read(Edge edge, int pick)
        {
            RoundEdge read = new RoundEdge { Point = Extractor.PointOn(edge), Pick = pick };
            try
            {
                LineSegment line = edge.Geometry as LineSegment;
                if (line != null)
                {
                    read.Start = At(line.StartPoint);
                    read.End = At(line.EndPoint);
                    read.Straight = true;
                }
                else if (edge.Geometry is Circle) read.Circle = true;
                else
                {
                    read.Start = At(edge.StartVertex.Point);
                    read.End = At(((Vertex)EdgeCompatibility.Property(edge, "StopVertex")).Point);
                }
            }
            catch (Exception) { read.Start = read.End = null; read.Straight = false; }
            try
            {
                Faces sides = edge.Faces;
                if (sides.Count != 2) return read;
                object[] keys = { Key(sides[1]), Key(sides[2]) };
                read.Faces = keys;
                double[] one = OutwardNormal(sides[1]), two = OutwardNormal(sides[2]);
                if (one != null && two != null) read.Normals = new[] { one, two };
            }
            catch (Exception) { }
            return read;
        }

        internal static object Key(object face) { return EdgeCompatibility.Property(face, "TransientKey"); }

        // Null for a face that isn't flat.
        private static double[] OutwardNormal(Face face)
        {
            Plane plane = face.Geometry as Plane;
            if (plane == null) return null;
            double[] normal = Along(plane.Normal);
            return Convert.ToBoolean(EdgeCompatibility.Property(face, "IsParamReversed")) ? Geo.Negate(normal) : normal;
        }

        /// <summary>Adds an edge and the edges that continue it smoothly.</summary>
        internal static void Add(RoundSet set, Edge edge, int pick)
        {
            set.Edges.Add(Read(edge, pick));
            if (pick == 0) set.Connected = new List<RoundEdge>();
            if (set.Connected == null) return;
            try
            {
                object connected = EdgeCompatibility.Property(edge, "TangentiallyConnectedEdges");
                for (int i = 1; i <= FilletCompatibility.Count(connected); i++)
                    set.Connected.Add(Read((Edge)FilletCompatibility.Item(connected, i), pick));
            }
            catch (Exception) { set.Connected = null; }
        }

        /// <summary>A radius between the ends of a variable edge set: its position from 0 to 1, and the radius in cm.</summary>
        internal static KeyValuePair<double, double> Station(object set, int index)
        {
            object[] values = { index, null, null };
            ParameterModifier byReference = new ParameterModifier(3);
            byReference[1] = true;
            byReference[2] = true;
            set.GetType().InvokeMember("GetIntermediateRadius", BindingFlags.InvokeMethod, null, set, values,
                new[] { byReference }, null, null);
            return new KeyValuePair<double, double>(FilletCompatibility.Length(values[1]), FilletCompatibility.Length(values[2]));
        }

        /// <summary>The edges of the faces in one set of a face fillet, one list for each face.</summary>
        internal static List<List<RoundEdge>> EdgesOf(object faces)
        {
            List<List<RoundEdge>> beside = new List<List<RoundEdge>>();
            for (int i = 1; i <= FilletCompatibility.Count(faces); i++)
            {
                List<RoundEdge> own = new List<RoundEdge>();
                Edges edges = ((Face)FilletCompatibility.Item(faces, i)).Edges;
                for (int k = 1; k <= edges.Count; k++)
                {
                    RoundEdge edge = Read(edges[k], beside.Count * 1000 + k);
                    own.Add(edge);
                }
                beside.Add(own);
            }
            return beside;
        }

        internal static List<object> Keys(object faces)
        {
            List<object> keys = new List<object>();
            for (int i = 1; i <= FilletCompatibility.Count(faces); i++) keys.Add(Key(FilletCompatibility.Item(faces, i)));
            return keys;
        }

        internal static FinishedRound Finished(PartFeature feature, Inventor.Application app)
        {
            FinishedRound made = new FinishedRound();
            List<Face> faces = new List<Face>();
            try
            {
                foreach (Face face in feature.Faces) faces.Add(face);
            }
            catch (Exception) { return made; }
            if (faces.Count == 0) return made;
            made.Count = faces.Count;
            try
            {
                double area = 0;
                foreach (Face face in faces) area += face.Evaluator.Area;
                made.Area = area;
            }
            catch (Exception) { }
            try
            {
                List<FlatFace> flats = new List<FlatFace>();
                foreach (Face face in faces)
                {
                    Plane plane = face.Geometry as Plane;
                    if (plane != null) flats.Add(new FlatFace { Point = At(plane.RootPoint), Normal = Along(plane.Normal) });
                }
                made.Flats = flats;
            }
            catch (Exception) { }
            made.Distance = delegate(double[] point)
            {
                try
                {
                    object at = Call(EdgeCompatibility.Property(app, "TransientGeometry"), "CreatePoint", point[0], point[1], point[2]);
                    object tools = EdgeCompatibility.Property(app, "MeasureTools");
                    double nearest = double.PositiveInfinity;
                    foreach (Face face in faces)
                        nearest = Math.Min(nearest, Convert.ToDouble(Call(tools, "GetMinimumDistance", at, face)));
                    return nearest;
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException("the distance to the finished round couldn't be measured: " + ex.GetBaseException().Message);
                }
            };
            return made;
        }

        private static object Call(object source, string member, params object[] values)
        {
            return source.GetType().InvokeMember(member, BindingFlags.InvokeMethod, null, source, values);
        }

        private static double[] At(Point p) { return new[] { p.X, p.Y, p.Z }; }
        private static double[] Along(UnitVector v) { return new[] { v.X, v.Y, v.Z }; }
    }
}
