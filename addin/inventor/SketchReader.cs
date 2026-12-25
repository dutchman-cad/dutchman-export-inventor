using System;
using System.Collections.Generic;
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
    }
}
