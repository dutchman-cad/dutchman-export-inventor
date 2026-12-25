using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>The sheet-metal style as the sheet's rule.</summary>
    public static class SheetRules
    {
        /// <summary>
        /// Why a rule without a K factor is refused. A bend table gives each radius and angle an allowance of its own;
        /// one K factor would unfold the part to another length without a sign of it.
        /// </summary>
        public static string NotLinear(string method, Func<object> readName)
        {
            string name = null;
            try { name = Convert.ToString(readName(), System.Globalization.CultureInfo.InvariantCulture); }
            catch (Exception) { }
            return "sheet-metal unfold rule is not a linear K-factor: " + method + (String.IsNullOrEmpty(name) ? "" : " \"" + name + "\"")
                + "; its bend allowances aren't read, and one K factor would unfold the part to a wrong length";
        }

        /// <summary>
        /// Put the style's bend relief on the first face, under the model's names. A sheet has one relief size in
        /// SolidCraft, so a flange that needs another one keeps its own and the style's stays out.
        /// </summary>
        public static bool AddRelief(JArr timeline, JObj relief)
        {
            JObj face = null;
            foreach (JObj item in timeline)
            {
                if (face == null && Object.Equals(item.Get("kind"), "sheet_face")) face = item;
                JObj rule = item.Get("relief_rule") as JObj;
                if (rule == null) continue;
                if (Differs(rule, "relief_width", relief, "relief_width_mm") || Differs(rule, "relief_depth", relief, "relief_depth_mm")) return false;
            }
            if (face == null) return false;
            foreach (KeyValuePair<string, object> pair in relief.Items) face.Add(pair.Key, pair.Value);
            return true;
        }

        private static bool Differs(JObj rule, string key, JObj relief, string other)
        {
            if (!rule.Has(key)) return false;
            return !relief.Has(other) || Math.Abs(Convert.ToDouble(rule.Get(key), System.Globalization.CultureInfo.InvariantCulture)
                - Convert.ToDouble(relief.Get(other), System.Globalization.CultureInfo.InvariantCulture)) > 1e-9;
        }

        /// <summary>The style's relief from its shape's name and sizes, for <see cref="AddRelief"/>.</summary>
        public static JObj Relief(string shape, Func<double> widthMm, Func<double> depthMm)
        {
            bool tear = shape == "kTearReliefShape" || shape == "kTearBendReliefShape";
            JObj flange = ModelBuilder.FlangeRelief(shape, tear ? 0 : widthMm() / 10, tear ? 0 : depthMm() / 10);
            JObj found = new JObj().Add("bend_relief_shape", flange.Get("bend_relief_shape"));
            if (!tear) found.Add("relief_width_mm", flange.Get("relief_width")).Add("relief_depth_mm", flange.Get("relief_depth"));
            return found;
        }
    }

    /// <summary>
    /// A contour roll of one line along its axis: a piece of a tube. SolidCraft makes the same sheet from an arc
    /// across the axis, pushed along it. An arc drawn counterclockwise about the sketch's normal has its material on
    /// the outside, so the arc is the tube's inner skin.
    /// </summary>
    public static class SheetRoll
    {
        public static JObj Read(SheetFaces made, double thickness, string sketchId, string name, bool suppressed, out SketchBuilder sketch)
        {
            if (made.Others > 0 || made.Cylinders.Count == 0) throw SheetSection.Refuse("the roll isn't a piece of a tube: only one straight line along the axis is mapped");
            double[] axis = Geo.Normalize(made.Cylinders[0].Axis);
            List<SheetSection.Pair> pairs = SheetSection.Bends(made, axis, thickness);
            if (pairs.Count != 1 || made.Cylinders.Count != 2) throw SheetSection.Refuse("the roll has " + made.Cylinders.Count + " round faces, not the two of a tube");
            SheetSection.Pair pair = pairs[0];
            foreach (SheetPlane plane in made.Planes)
            {
                double[] n = Geo.Normalize(plane.Normal);
                bool end = SheetSection.Parallel(n, pair.Axis);
                bool side = Math.Abs(Geo.Dot(n, pair.Axis)) < SheetSection.AngleTol
                    && Math.Abs(Geo.Dot(SheetSection.Minus(plane.Point, pair.Center), n)) < SheetSection.Tol;
                if (!end && !side) throw SheetSection.Refuse("the roll has flat faces beside the tube's ends");
            }
            double[] origin = SheetSection.Plus(pair.Center, pair.Axis, pair.Lo), x = pair.Start, y = Geo.Cross(pair.Axis, pair.Start);
            sketch = new SketchBuilder(sketchId, name + " (profile)", suppressed);
            sketch.Plane = ModelBuilder.Plane(new[] { origin[0] / 10, origin[1] / 10, origin[2] / 10 }, x, y);
            double r = pair.Radius / 10;
            double ex = r * Math.Cos(pair.Angle), ey = r * Math.Sin(pair.Angle);
            // Worked out from the numbers AddArc gets, so that a half tube keeps its side.
            string arc = sketch.AddArc(0, 0, r, 0, ex, ey, r, Geo.CcwSweepRad(0, 0, r, 0, ex, ey), false);
            return new JObj().Add("name", name).Add("kind", "sheet_contour").Add("suppressed", suppressed)
                .Add("sketch", sketchId).Add("curves", new JArr((object)arc))
                .Add("distance_mm", Units.Clean(pair.Hi - pair.Lo)).Add("symmetric", false).Add("reverse", false)
                .Add("thickness_side", "right");
        }
    }
}
