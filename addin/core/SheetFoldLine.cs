using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>
    /// A fold along a line across a flat panel. Inventor's bend line can be the bend's middle, start, or end;
    /// SolidCraft's "start" is the line where the bend begins on the side that stays. That line is measured, so
    /// the location Inventor used doesn't matter.
    /// </summary>
    public static class SheetFoldLine
    {
        /// <param name="made">the faces the fold made</param>
        /// <param name="before">the body's faces just before the fold</param>
        /// <param name="after">the body's faces just after it</param>
        /// <param name="kFactor">the rule's K factor: a bend of angle a takes a (R + K T) of flat sheet</param>
        public static JObj Read(SheetFaces made, SheetFaces before, SheetFaces after, SheetPanels panels, double thickness, double kFactor)
        {
            if (made.Cylinders.Count == 0) throw SheetSection.Refuse("the fold has no bend");
            double[] along = Geo.Normalize(made.Cylinders[0].Axis);
            List<SheetSection.Pair> pairs = SheetSection.Bends(made, along, thickness);
            if (pairs.Count != 1) throw SheetSection.Refuse("the fold has " + pairs.Count + " bends, not one");
            SheetSection.Pair pair = pairs[0];
            if (pair.Angle > Math.PI + SheetSection.AngleTol) throw SheetSection.Refuse("the fold turns " + SheetSection.Degrees(pair.Angle) + ", more than half around");
            if (pair.Radius <= SheetSection.Tol) throw SheetSection.Refuse("a fold without an inner radius");
            // The panel that stays was there before the fold, with both of its skins; the other one moved.
            bool startStays = Stays(pair, true, before), endStays = Stays(pair, false, before);
            if (startStays == endStays)
                throw SheetSection.Refuse(startStays ? "both sides of the fold lie where the flat sheet was" : "neither side of the fold lies where the sheet was before it");
            double[] inner = pair.Inner(startStays), outer = pair.Outer(startStays), radial = pair.Radial(startStays), into = pair.Into(startStays);
            double[] a = SheetSection.Plus(inner, pair.Axis, pair.Lo), b = SheetSection.Plus(inner, pair.Axis, pair.Hi);

            double[] farInner = pair.Inner(!startStays), way = Geo.Negate(pair.Into(!startStays));
            double flat = Farthest(before, inner, radial, into, pair);
            double wall = Farthest(after, farInner, pair.Radial(!startStays), way, pair);
            double taken = pair.Angle * (pair.Radius + kFactor * thickness);
            if (Math.Abs(flat - taken - wall) > SheetSection.Tol)
                throw SheetSection.Refuse("the flat sheet reached " + SheetSection.Mm(flat) + " past the bend's start and the folded side is "
                    + SheetSection.Mm(wall) + " long, so the bend took " + SheetSection.Mm(flat - wall) + ", not the " + SheetSection.Mm(taken)
                    + " of K factor " + Json.Number(kFactor));

            SheetPanel panel = panels.Find(inner, radial);
            if (panel == null) throw SheetSection.Refuse("the sheet's surface side at the fold is unknown");
            // Seen from the surface side and looking from a to b, the left is n x (b - a).
            double[] left = Geo.Cross(panel.Normal, SheetSection.Minus(b, a));
            bool staysLeft = Geo.Dot(left, into) < 0;
            // The points go on the surface skin, whichever skin the bend's inside is on.
            if (Math.Abs(Geo.Dot(SheetSection.Minus(inner, panel.Point), panel.Normal)) > SheetSection.Tol)
            {
                a = SheetSection.Plus(a, SheetSection.Minus(outer, inner), 1);
                b = SheetSection.Plus(b, SheetSection.Minus(outer, inner), 1);
            }
            return new JObj().Add("points", new JArr(Point(a), Point(b))).Add("angle", Units.RadToDeg(pair.Angle))
                .Add("radius", Units.Clean(pair.Radius)).Add("position", "start").Add("stays", staysLeft ? "left" : "right")
                // Unflipped, the moving side turns toward the surface side, where the bend's axis then is.
                .Add("flip", Geo.Dot(radial, panel.Normal) > 0);
        }

        private static JArr Point(double[] p) { return new JArr(Units.Clean(p[0]), Units.Clean(p[1]), Units.Clean(p[2])); }

        private static bool Stays(SheetSection.Pair pair, bool atStart, SheetFaces before)
        {
            return Covers(before, pair.Inner(atStart), pair.Radial(atStart)) && Covers(before, pair.Outer(atStart), pair.Radial(atStart));
        }

        private static bool Covers(SheetFaces faces, double[] point, double[] normal)
        {
            return faces.Planes.Exists(delegate(SheetPlane plane) {
                return SheetSection.Parallel(Geo.Normalize(plane.Normal), normal)
                    && Math.Abs(Geo.Dot(SheetSection.Minus(plane.Point, point), normal)) < SheetSection.Tol; });
        }

        // How far the flat skin through the point reaches in the direction. Exactly one face there may carry on from the bend.
        private static double Farthest(SheetFaces faces, double[] point, double[] normal, double[] way, SheetSection.Pair pair)
        {
            double? found = null;
            foreach (SheetPlane plane in faces.Planes)
            {
                if (!SheetSection.Parallel(Geo.Normalize(plane.Normal), normal)
                    || Math.Abs(Geo.Dot(SheetSection.Minus(plane.Point, point), normal)) > SheetSection.Tol) continue;
                double far = Double.NegativeInfinity, lo = Double.PositiveInfinity, hi = Double.NegativeInfinity;
                foreach (double[] v in plane.Vertices)
                {
                    far = Math.Max(far, Geo.Dot(SheetSection.Minus(v, point), way));
                    double z = Geo.Dot(SheetSection.Minus(v, point), pair.Axis);
                    lo = Math.Min(lo, z); hi = Math.Max(hi, z);
                }
                if (far <= SheetSection.Tol || hi < pair.Lo + SheetSection.Tol || lo > pair.Hi - SheetSection.Tol) continue;
                if (!plane.Straight) throw SheetSection.Refuse("the folded side has a curved outline, so its length can't be compared");
                if (found.HasValue) throw SheetSection.Refuse("the panel at the fold is in several pieces");
                found = far;
            }
            if (!found.HasValue) throw SheetSection.Refuse("no flat panel follows the bend");
            return found.Value;
        }
    }
}
