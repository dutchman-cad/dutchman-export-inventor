using System;
using System.Collections.Generic;
using System.Reflection;
using Inventor;

namespace Dutchman.Export.Inv
{
    /// <summary>
    /// Reads what a sketch holds besides its curves. Members are read by name, so one that a version of Inventor
    /// doesn't have costs only that constraint or fact. What is written is decided in SketchRelations.
    /// </summary>
    internal static class SketchReader
    {
        private static object Member(object source, string name) { return EdgeCompatibility.Property(source, name); }

        /// <summary>A yes-or-no member; no when it can't be read.</summary>
        public static bool Flag(object source, string name)
        {
            try { return Convert.ToBoolean(Member(source, name)); }
            catch (Exception) { return false; }
        }

        /// <summary>The first of several names for a member that gives something.</summary>
        private static object First(object source, string[] names)
        {
            foreach (string name in names)
            {
                try
                {
                    object value = Member(source, name);
                    if (value != null) return value;
                }
                catch (Exception) { }
            }
            throw new InvalidOperationException("no " + String.Join(" or ", names));
        }

        private static SketchOperand Operand(object value, Func<SketchEntity, string> key)
        {
            SketchPoint point = value as SketchPoint;
            if (point != null)
            {
                Point2d at = point.Geometry;
                return SketchOperand.Point(at.X, at.Y);
            }
            SketchEntity curve = value as SketchEntity;
            if (curve == null) throw new InvalidOperationException("one of its entities is neither a sketch point nor a sketch curve");
            return SketchOperand.Curve(key(curve), "a spline or ellipse");
        }

        // A type SolidCraft has nothing for keeps its name only.
        private static void Operands(object source, SketchRelation relation, Func<SketchEntity, string> key)
        {
            string[][] members = SketchRelations.Members(relation.Type);
            if (members == null) return;
            foreach (string[] names in members) relation.Operands.Add(Operand(First(source, names), key));
        }

        public static void Constraints(PlanarSketch sketch, IList<SketchRelation> found, Func<ObjectTypeEnum, string> typeName,
            Func<SketchEntity, string> key)
        {
            foreach (GeometricConstraint constraint in sketch.GeometricConstraints)
            {
                SketchRelation relation = new SketchRelation { Type = "constraint" };
                try
                {
                    relation.Type = typeName(constraint.Type);
                    Operands(constraint, relation, key);
                }
                catch (Exception ex) { relation.Unread = ex.Message; }
                found.Add(relation);
            }
        }

        public static void Dimensions(PlanarSketch sketch, IList<SketchRelation> found, Func<ObjectTypeEnum, string> typeName,
            Func<SketchEntity, string> key, Func<object, string, string> enumName)
        {
            foreach (DimensionConstraint dimension in sketch.DimensionConstraints)
            {
                SketchRelation relation = new SketchRelation { Type = "dimension", Dimension = true };
                try
                {
                    relation.Type = typeName(dimension.Type);
                    Parameter p = dimension.Parameter;
                    relation.Parameter = p.Name;
                    relation.Expression = p.Expression;
                    double value = (double)p.Value;
                    relation.Quantity = ModelBuilder.Quantity((string)p.get_Units());
                    relation.Value = relation.Quantity == "angle" ? Units.RadToDeg(value)
                        : relation.Quantity == "length" ? Units.CmToMm(value) : value;
                    // Without this it isn't known whether the dimension drives the sketch, so it can't be written.
                    relation.Driven = Convert.ToBoolean(Member(dimension, "Driven"));
                    string kind = SketchRelations.Kind(relation.Type);
                    if (kind == "twopointdistancedim")
                        relation.Detail = enumName(Member(dimension, "Orientation"), "DimensionOrientationEnum");
                    else if (kind == "offsetdim")
                        relation.Detail = Convert.ToBoolean(Member(dimension, "LinearDiameter")) ? "diameter" : "";
                    Operands(dimension, relation, key);
                }
                catch (Exception ex) { relation.Unread = ex.Message; }
                try
                {
                    Point2d text = (Point2d)Member(dimension, "TextPoint");
                    relation.Text = new double[] { text.X, text.Y };
                }
                catch (Exception) { } // only where the text is drawn
                found.Add(relation);
            }
        }

        private static double Number(object source, string name)
        {
            return Convert.ToDouble(Member(source, name), System.Globalization.CultureInfo.InvariantCulture);
        }

        private static IEnumerable<object> Items(object source, string collection)
        {
            object items = Member(source, collection);
            int count = Convert.ToInt32(Member(items, "Count"));
            for (int i = 1; i <= count; i++)
                yield return items.GetType().InvokeMember("Item", BindingFlags.GetProperty, null, items, new object[] { i });
        }

        /// <summary>How many things a collection has; none when it can't be read.</summary>
        public static int Count(object source, string collection)
        {
            try { return Convert.ToInt32(Member(Member(source, collection), "Count")); }
            catch (Exception) { return 0; }
        }

        /// <summary>The sketch's texts. A fact that can't be read is named in the record.</summary>
        public static void Texts(PlanarSketch sketch, JArr found)
        {
            foreach (object box in Items(sketch, "TextBoxes"))
            {
                JObj text = new JObj();
                JArr unread = new JArr();
                object source = box;
                Read(text, unread, "text", delegate { return Convert.ToString(Member(source, "Text")); });
                Read(text, unread, "font", delegate { return Convert.ToString(Member(Member(source, "Style"), "Font")); });
                Read(text, unread, "height_mm", delegate { return Units.CmToMm(Number(Member(source, "Style"), "FontSize")); });
                Read(text, unread, "bold", delegate { return Convert.ToBoolean(Member(Member(source, "Style"), "Bold")); });
                Read(text, unread, "italic", delegate { return Convert.ToBoolean(Member(Member(source, "Style"), "Italic")); });
                Read(text, unread, "at", delegate { return Units.Point2Mm(Number(Member(source, "Origin"), "X"), Number(Member(source, "Origin"), "Y")); });
                Read(text, unread, "rotation_deg", delegate { return Units.RadToDeg(Number(source, "Rotation")); });
                if (unread.Count > 0) text.Add("unread", unread);
                found.Add(text);
            }
        }

        private static void Read(JObj record, JArr unread, string field, Func<object> read)
        {
            try { record.Add(field, read()); }
            catch (Exception) { unread.Add(field); }
        }

        // ---- sketches in space ----

        private static readonly string[] Space = { "SketchLines3D", "SketchArcs3D", "SketchCircles3D", "SketchSplines3D",
            "SketchControlPointSplines3D", "SketchFixedSplines3D", "SketchEquationCurves3D", "SketchEllipses3D",
            "SketchEllipticalArcs3D", "HelicalCurves", "IntersectionCurves", "SilhouetteCurves", "ProjectToSurfaceCurves" };

        /// <summary>
        /// The curves of a sketch in space. A curve that SolidCraft can't draw exactly gives a reason, and so does a
        /// collection that can't be read, because what is in it isn't known.
        /// </summary>
        public static JArr Curves3D(object sketch, IList<string> reasons)
        {
            JArr curves = new JArr();
            List<string> unknown = new List<string>();
            foreach (string collection in Space)
            {
                string kind = collection.EndsWith("s3D", StringComparison.Ordinal)
                    ? collection.Substring(0, collection.Length - 3) + "3D" : collection.Substring(0, collection.Length - 1);
                List<object> items;
                try { items = new List<object>(Items(sketch, collection)); }
                catch (Exception) { unknown.Add(collection); continue; }
                foreach (object item in items)
                    try { foreach (JObj curve in Curve3D(item, collection)) curves.Add(curve); }
                    catch (Exception ex) { reasons.Add(kind + ": " + (ex.InnerException ?? ex).Message); }
            }
            if (unknown.Count > 0)
                reasons.Add("any curves in " + String.Join(", ", unknown.ToArray()) + ", which this version of Inventor doesn't give");
            return curves;
        }

        private static IEnumerable<JObj> Curve3D(object curve, string collection)
        {
            object geometry = Member(curve, "Geometry");
            switch (collection)
            {
                case "SketchLines3D":
                    return new[] { Sketch3DCompatibility.Line(Triple(Member(geometry, "StartPoint")), Triple(Member(geometry, "EndPoint"))) };
                case "SketchArcs3D":
                    double[][] ends = { Triple(Member(Member(curve, "StartSketchPoint"), "Geometry")),
                        Triple(Member(Member(curve, "EndSketchPoint"), "Geometry")) };
                    return Sketch3DCompatibility.Arc(Triple(Member(geometry, "Center")), Triple(Member(geometry, "Normal")),
                        Triple(Member(geometry, "ReferenceVector")), Number(geometry, "Radius"), Number(geometry, "StartAngle"),
                        Number(geometry, "SweepAngle"), ends);
                case "SketchCircles3D":
                    double[] normal = Triple(Member(geometry, "Normal"));
                    return Sketch3DCompatibility.Arc(Triple(Member(geometry, "Center")), normal, Sketch3DCompatibility.Across(normal),
                        Number(geometry, "Radius"), 0, 2 * Math.PI, null);
                case "SketchSplines3D": case "SketchControlPointSplines3D": case "SketchFixedSplines3D": case "SketchEquationCurves3D":
                    object[] info = { 0, 0, 0, false, false, false };
                    geometry.GetType().InvokeMember("GetBSplineInfo", BindingFlags.InvokeMethod, null, geometry, info);
                    object[] data = { new double[0], new double[0], new double[0] };
                    geometry.GetType().InvokeMember("GetBSplineData", BindingFlags.InvokeMethod, null, geometry, data);
                    return Sketch3DCompatibility.Spline(Convert.ToInt32(info[0]) - 1, (double[])data[0], (double[])data[1],
                        Convert.ToBoolean(info[3]) ? (double[])data[2] : new double[0]);
                default:
                    throw new InvalidOperationException("SolidCraft can't draw it exactly");
            }
        }

        /// <summary>The coordinates of a point or direction in space.</summary>
        public static double[] Triple(object at)
        {
            return new double[] { Number(at, "X"), Number(at, "Y"), Number(at, "Z") };
        }

        // ---- work geometry ----

        /// <summary>The names of the planes that a work feature is made from, or null when it isn't made from such planes only.</summary>
        public static string[] Planes(object work, params string[] members)
        {
            try
            {
                object definition = Member(work, "Definition");
                List<string> names = new List<string>();
                foreach (string member in members)
                {
                    WorkPlane plane = Member(definition, member) as WorkPlane;
                    if (plane == null) return null;
                    names.Add(plane.Name);
                }
                return names.ToArray();
            }
            catch (Exception) { return null; } // made another way: it keeps its place
        }

        /// <summary>Inventor's name for the way a work feature is defined, or null.</summary>
        public static string Definition(object work, string enumeration, Func<object, string, string> enumName)
        {
            try { return enumName(Member(work, "DefinitionType"), enumeration); }
            catch (Exception) { return null; }
        }

        /// <summary>False only when Inventor says that it is hidden.</summary>
        public static bool Visible(object source)
        {
            try { return Convert.ToBoolean(Member(source, "Visible")); }
            catch (Exception) { return true; }
        }
    }
}
