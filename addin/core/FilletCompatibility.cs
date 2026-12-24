using System;
using System.Collections.Generic;
using System.Reflection;

namespace Dutchman.Export
{
    // All coordinates/radii supplied by Inventor are centimetres. No output-face
    // boundary is ever used to guess a consumed input edge.
    public static class FilletCompatibility
    {
        public static object Read(object source, params string[] names)
        {
            var failures = new List<string>();
            foreach (string name in names)
            {
                try
                {
                    object value = EdgeCompatibility.Property(source, name);
                    if (value != null) return value;
                    failures.Add(name + ": null");
                }
                catch (Exception ex) { failures.Add(name + ": " + ex.GetBaseException().Message); }
            }
            throw new InvalidOperationException("Fillet_read: " + string.Join("; ", failures));
        }

        public sealed class IndexedInputs
        {
            private readonly object source;
            private readonly string[] itemNames;
            public int Count { get; private set; }
            public IndexedInputs(object input, int count, params string[] names)
            { source = input; Count = count; itemNames = names; }
            public object this[int index]
            {
                get
                {
                    var failures = new List<string>();
                    foreach (string name in itemNames)
                    {
                        try { return source.GetType().InvokeMember(name, BindingFlags.GetProperty, null, source, new object[] { index }); }
                        catch (Exception ex) { failures.Add(name + ": " + ex.GetBaseException().Message); }
                    }
                    throw new InvalidOperationException("Fillet_read: " + string.Join("; ", failures));
                }
            }
        }

        public static object SetbackVertices(object definition)
        {
            try { return Read(definition, "SetbackVertices", "SetbackVertexSets", "SetbackSets"); }
            catch (InvalidOperationException collections)
            {
                try
                {
                    int n = Convert.ToInt32(Read(definition, "SetbackVertexCount", "SetbackCount"));
                    if (n < 0) throw new InvalidOperationException("Fillet: negative setback count");
                    return new IndexedInputs(definition, n, "SetbackVertexItem", "SetbackItem");
                }
                catch (Exception counts) { throw new InvalidOperationException(collections.Message + "; " + counts.Message); }
            }
        }

        public static object Item(object collection, int index)
        {
            return collection.GetType().InvokeMember("Item", BindingFlags.GetProperty, null,
                collection, new object[] { index });
        }

        public static int Count(object collection)
        {
            int n = Convert.ToInt32(Read(collection, "Count"));
            if (n < 0) throw new InvalidOperationException("Fillet: negative collection Count");
            return n;
        }

        public static double Length(object value)
        {
            if (!(value is double) && !(value is int)) value = Read(value, "Value");
            double n = Convert.ToDouble(value);
            if (Double.IsNaN(n) || Double.IsInfinity(n) || n <= 0)
                throw new InvalidOperationException("Fillet: radius/distance must be finite and positive");
            return n;
        }

        public static JObj Variable(string id, string name, bool suppressed, object set,
            List<double[]> edges, Func<object, double[]> point)
        {
            if (edges.Count != 1) throw new InvalidOperationException("Variable-radius fillet: requires exactly one input edge; multi-edge orientation is ambiguous");
            object intermediate = Read(set, "IntermediateRadii", "IntermediatePoints", "RadiusPoints");
            string law = Convert.ToString(Read(set, "RadiusInterpolation", "InterpolationType", "RadiusLaw"));
            if (law != "Linear" && law != "kLinearInterpolation" && law != "kLinearRadiusLaw")
                throw new InvalidOperationException("Variable-radius fillet: unsupported radius law " + law);
            double r1 = Length(StartRadius(set));
            double r2 = Length(EndRadius(set));
            double[] start = point(Read(set, "StartVertex", "StartPoint"));
            return VariableEnds(id, name, suppressed, Count(intermediate), r1, r2, start, edges);
        }

        // Typed path: the 2016 FilletVariableRadiusEdgeSet exposes
        // IntermediateRadiusCount, StartRadius and EndRadius, with no law
        // property. With no intermediate stations the radius runs between the
        // two end radii, which is the endpoint law the emitter replays. Any
        // station is refused by name.
        public static JObj VariableEnds(string id, string name, bool suppressed, int intermediateCount,
            double r1, double r2, double[] start, List<double[]> edges)
        {
            if (edges.Count != 1) throw new InvalidOperationException("Variable-radius fillet: requires exactly one input edge; multi-edge orientation is ambiguous");
            if (intermediateCount != 0)
                throw new InvalidOperationException("Variable-radius fillet: " + intermediateCount + " intermediate radius stations are not representable by the endpoint law");
            r1 = Length(r1); r2 = Length(r2);
            // Validate start with the same finite-coordinate rules as edge selectors.
            ModelBuilder.Fillet(id, name, suppressed, new[] {
                new KeyValuePair<double, List<double[]>>(r1, new List<double[]> { start }) });
            return ModelBuilder.Fillet(id, name, suppressed, new[] {
                new KeyValuePair<double, List<double[]>>(r1, edges) })
                .Add("fillet_type", "variable").Add("radius2_mm", Units.CmToMm(r2))
                .Add("start", Units.Point3Mm(start[0], start[1], start[2]));
        }

        public static object StartRadius(object set) { return Read(set, "StartRadius", "RadiusOne", "Radius1"); }

        public static object EndRadius(object set) { return Read(set, "EndRadius", "RadiusTwo", "Radius2"); }

        /// <summary>
        /// The formulas of the setbacks that <see cref="Setbacks"/> wrote. SolidCraft has one distance for a corner, so
        /// it can only follow when every edge there has the same formula.
        /// </summary>
        public static void SetbackFormulas(StepFormulas formulas, object vertices, Func<Func<object>, string> text)
        {
            int count = Count(vertices);
            for (int i = 1; i <= count; i++)
            {
                string shared = "";
                try
                {
                    object distances = Read(Item(vertices, i), "SetbackDistances", "Distances");
                    shared = text(delegate { return Item(distances, 1); });
                    for (int k = 2; k <= Count(distances); k++)
                    {
                        int index = k;
                        if (text(delegate { return Item(distances, index); }) != shared) { shared = ""; break; }
                    }
                }
                catch (Exception) { shared = ""; }
                formulas.Add("setbacks." + (i - 1) + ".distance", shared);
            }
        }

        public static JObj Setbacks(JObj result, object vertices, Func<object, double[]> point)
        {
            int count = Count(vertices);
            if (count == 0) return result;
            var sets = (JArr)result.Get("edge_sets");
            if (sets.Count != 1 || result.Has("fillet_type"))
                throw new InvalidOperationException("Setback fillet: requires one constant-radius edge set");
            var setbacks = new JArr();
            for (int i = 1; i <= count; i++)
            {
                object entry = Item(vertices, i);
                // The shared kind has one distance per vertex, so unequal edge
                // setbacks are refused instead of choosing the first distance.
                object distances = Read(entry, "SetbackDistances", "Distances");
                int n = Count(distances);
                if (n == 0) throw new InvalidOperationException("Setback fillet: empty distances");
                double distance = Length(Item(distances, 1));
                for (int k = 2; k <= n; k++)
                    if (Length(Item(distances, k)) != distance)
                        throw new InvalidOperationException("Setback fillet: unequal per-edge setback distances");
                double[] p = point(Read(entry, "Vertex", "Point"));
                ModelBuilder.Fillet("check", name: "Setback", suppressed: false, sets: new[] {
                    new KeyValuePair<double, List<double[]>>(distance, new List<double[]> { p }) });
                setbacks.Add(new JObj().Add("vertex", Units.Point3Mm(p[0], p[1], p[2]))
                    .Add("distance", Units.CmToMm(distance)));
            }
            return result.Add("setbacks", setbacks);
        }
    }
}
