using System;
using System.Collections.Generic;
using Dutchman.Export;

namespace Dutchman.Export.Tests
{
    /// <summary>
    /// Sheet metal measured from finished faces. The sheet is 100 x 60 x 2 mm, from z = 0 to z = 2, with an inner
    /// bend radius of 1, unless a test says otherwise. Every expected number is worked out by hand beside its check.
    /// </summary>
    public static class SheetMetalTests
    {
        private static Action<bool, string> _check;
        private static readonly double[] X = { 1, 0, 0 }, Y = { 0, 1, 0 }, Z = { 0, 0, 1 };

        private static void Check(bool ok, string what) { _check(ok, what); }
        private static bool Near(double a, double b) { return Math.Abs(a - b) < 1e-6; }
        private static double Number(object o) { return Convert.ToDouble(o, System.Globalization.CultureInfo.InvariantCulture); }
        private static double[] P(double x, double y, double z) { return new[] { x, y, z }; }

        private static string Refusal(Action run)
        {
            try { run(); return ""; }
            catch (InvalidOperationException ex) { return ex.Message; }
        }

        // A flat rectangle or polygon from its corners in order.
        private static SheetPlane Flat(params double[][] corners)
        {
            var plane = new SheetPlane { Point = corners[0],
                Normal = Geo.Normalize(Geo.Cross(SheetSection.Minus(corners[1], corners[0]), SheetSection.Minus(corners[2], corners[1]))) };
            plane.Vertices.AddRange(corners);
            for (int i = 0; i < corners.Length; i++) plane.Segments.Add(new[] { corners[i], corners[(i + 1) % corners.Length] });
            return plane;
        }

        private static SheetCylinder Round(double[] axisPoint, double[] axis, double radius, double[] from, double[] toward, double angle, double lo, double hi)
        {
            Func<double, double, double[]> at = delegate(double a, double z) {
                return SheetSection.Plus(SheetSection.Plus(SheetSection.Plus(axisPoint, from, radius * Math.Cos(a)), toward, radius * Math.Sin(a)), axis, z); };
            var face = new SheetCylinder { Point = axisPoint, Axis = axis, Radius = radius, Inside = at(angle / 2, (lo + hi) / 2) };
            face.Vertices.AddRange(new[] { at(0, lo), at(0, hi), at(angle, lo), at(angle, hi) });
            return face;
        }

        /// <summary>
        /// The faces a chain of bends leaves. It starts "start" mm outward from the edge at a; u runs along the edge,
        /// o out of the sheet, n out of the picked face. The chain lists radius, angle in degrees, and wall length;
        /// a negative radius folds away from the picked face. Walls run "before" and "after" past the bend's ends.
        /// </summary>
        private static SheetFaces Made(double[] a, double[] u, double[] o, double[] n, double start, double lo, double hi,
            double before, double after, params double[] chain)
        {
            const double T = 2;
            var made = new SheetFaces();
            double[] point = SheetSection.Plus(a, o, start), up = n; // on the picked skin; up is that skin's normal
            for (int i = 0; i < chain.Length; i += 3)
            {
                bool toward = chain[i] > 0;
                double r = Math.Abs(chain[i]), angle = chain[i + 1] * Math.PI / 180, wall = chain[i + 2];
                double[] radial = toward ? Geo.Negate(up) : up;
                double[] skin = toward ? point : SheetSection.Plus(point, up, -T);
                double[] axis = SheetSection.Plus(skin, radial, -r);
                made.Add(Round(axis, u, r, radial, o, angle, lo, hi));
                made.Add(Round(axis, u, r + T, radial, o, angle, lo, hi));
                double[] end = Geo.Normalize(SheetSection.Plus(SheetSection.Plus(new double[3], radial, Math.Cos(angle)), o, Math.Sin(angle)));
                double[] way = Geo.Normalize(SheetSection.Plus(SheetSection.Plus(new double[3], radial, -Math.Sin(angle)), o, Math.Cos(angle)));
                foreach (double radius in new[] { r, r + T })
                {
                    double[] s = SheetSection.Plus(axis, end, radius), e = SheetSection.Plus(s, way, wall);
                    made.Add(Flat(SheetSection.Plus(s, u, lo - before), SheetSection.Plus(s, u, hi + after),
                        SheetSection.Plus(e, u, hi + after), SheetSection.Plus(e, u, lo - before)));
                }
                up = toward ? Geo.Negate(end) : end;
                point = SheetSection.Plus(SheetSection.Plus(axis, end, toward ? r : r + T), way, wall);
                o = way;
            }
            return made;
        }

        private static readonly SheetPlane Top = Flat(P(0, 0, 2), P(100, 0, 2), P(100, 60, 2), P(0, 60, 2));
        private static readonly SheetPlane Bottom = Flat(P(0, 0, 0), P(100, 0, 0), P(100, 60, 0), P(0, 60, 0));

        // The edge at y = 60 on the top face, from x = 0 to x = 100.
        private static SheetEdge Back()
        {
            return new SheetEdge { A = P(0, 60, 2), B = P(100, 60, 2), First = Top, Second = Flat(P(0, 60, 0), P(100, 60, 0), P(100, 60, 2), P(0, 60, 2)) };
        }

        // The edge at x = 100 on the top face, from y = 0 to y = 60.
        private static SheetEdge Right()
        {
            return new SheetEdge { A = P(100, 0, 2), B = P(100, 60, 2), First = Flat(P(100, 0, 0), P(100, 60, 0), P(100, 60, 2), P(100, 0, 2)), Second = Top };
        }

        private static SheetPanels Panels()
        {
            var panels = new SheetPanels();
            panels.AddFace(P(0, 0, 0), Z, false, 2); // drawn at z = 0 and thickened up, so the surface side is the top
            return panels;
        }

        private static JObj Rule(string relief)
        {
            JObj rule = new JObj().Add("thickness", 2.0).Add("k_factor", 0.44).Add("unfold_method", "k_factor");
            return relief == null ? rule : rule.Add("bend_relief_shape", relief);
        }

        private static List<JObj> Steps(IList<SheetEdge> edges, SheetFaces made, string relief, SheetPanels panels)
        {
            int id = 0;
            return SheetSteps.Build(SheetSection.Read(edges, made, 2), made, panels, Rule(relief), "F", false, delegate { return "t" + ++id; }, null);
        }

        private static JObj One(SheetEdge edge, SheetFaces made)
        {
            List<JObj> items = Steps(new[] { edge }, made, "tear", Panels());
            Check(items.Count == 1, "one bend, one step");
            return (JObj)items[0].Get("parameters");
        }

        public static void Run(Action<bool, string> check)
        {
            _check = check;
            Positions();
            Widths();
            Chains();
            Corners();
            Hems();
            Folds();
            Cuts();
            Outlines();
            Rolls();
            Rules();
        }

        private static void Positions()
        {
            // R = 1, T = 2, 90 degrees: tan(45) = 1, so "inside" starts 3 before the edge, "middle" 1.5, "material_outside" 1.
            foreach (KeyValuePair<double, string> at in new Dictionary<double, string> {
                { 0, "outside" }, { -3, "inside" }, { -1.5, "middle" }, { -1, "material_outside" } })
            {
                JObj p = One(Back(), Made(P(0, 60, 2), X, Y, Z, at.Key, 0, 100, 0, 0, 1, 90, 17));
                Check((string)p.Get("position") == at.Value && !p.Has("offset"), "a bend starting at " + at.Key + " is " + at.Value);
                // A flat 17 after the bend, plus R + T = 3 up to the outer corner.
                Check(Near(Number(p.Get("height")), 20) && (string)p.Get("height_from") == "outer", "height 17 + 3");
                Check(Near(Number(p.Get("angle")), 90) && Near(Number(p.Get("radius")), 1) && (bool)p.Get("flip") == false, "angle, radius, side");
            }
            JObj moved = One(Back(), Made(P(0, 60, 2), X, Y, Z, 1.25, 0, 100, 0, 0, 1, 90, 17));
            Check((string)moved.Get("position") == "outside" && Near(Number(moved.Get("offset")), 1.25), "any other start is an offset");
            // Folded down from the top edge: away from the picked face.
            JObj down = One(Back(), Made(P(0, 60, 2), X, Y, Z, -3, 0, 100, 0, 0, -1, 90, 17));
            Check((bool)down.Get("flip") && (string)down.Get("position") == "inside" && Near(Number(down.Get("height")), 20), "a flange folded away is flipped");
            // 120 degrees: tan(60) = 1.7320508, so "inside" starts 5.1961524 before the edge and 10 + 5.1961524 is the outer height.
            JObj steep = One(Back(), Made(P(0, 60, 2), X, Y, Z, -3 * Math.Sqrt(3), 0, 100, 0, 0, 1, 120, 10));
            Check((string)steep.Get("position") == "inside" && Math.Abs(Number(steep.Get("height")) - 15.196152423) < 1e-6, "120 degrees");

            Check(Refusal(delegate { One(Back(), Made(P(0, 60, 2), X, Y, Z, -40, 0, 100, 0, 0, 1, 90, 17)); }).Contains("too far"), "a bend elsewhere isn't taken for the edge's");
            SheetFaces lone = Made(P(0, 60, 2), X, Y, Z, 0, 0, 100, 0, 0, 1, 90, 17);
            lone.Cylinders.RemoveAt(1);
            Check(Refusal(delegate { One(Back(), lone); }).Contains("no second skin"), "a bend needs both skins");
            SheetFaces cut = Made(P(0, 60, 2), X, Y, Z, 0, 0, 100, 0, 0, 1, 90, 17);
            cut.Planes[0].Vertices[2] = P(80, cut.Planes[0].Vertices[2][1], cut.Planes[0].Vertices[2][2]);
            Check(Refusal(delegate { One(Back(), cut); }).Contains("rectangle"), "a wall that isn't a rectangle is refused");
            SheetFaces shaped = Made(P(0, 60, 2), X, Y, Z, 0, 0, 100, 0, 0, 1, 90, 17);
            shaped.Others = 1;
            Check(Refusal(delegate { One(Back(), shaped); }).Contains("neither flat"), "formed faces are refused");

            JObj values = new JObj().Add("position", "inside").Add("height", 20.0).Add("height_from", "outer").Add("angle", 90.0).Add("radius", 1.0).Add("flip", false);
            Func<double, List<MeasuredWall>> walls = delegate(double start) {
                return SheetSection.Read(new[] { Back() }, Made(P(0, 60, 2), X, Y, Z, start, 0, 100, 0, 0, 1, 90, 17), 2); };
            Check(SheetSteps.Agrees(values, walls(-3), 2), "source values that describe the faces");
            Check(!SheetSteps.Agrees(values, walls(-1), 2), "source values that put the bend elsewhere");
            values.Add("height_from", "inner").Add("height", 18.0); // 17 + R
            Check(SheetSteps.Agrees(values, walls(-3), 2), "the inner height is one radius over the flat");

            // Both skins' edges fit; the one on the side the wall rises toward is taken.
            SheetEdge low = new SheetEdge { A = P(0, 60, 0), B = P(100, 60, 0), First = Bottom, Second = Back().Second };
            SheetFaces up = Made(P(0, 60, 2), X, Y, Z, -3, 0, 100, 0, 0, 1, 90, 17);
            Check(SheetSection.Choose(new[] { low, Back(), Right() }, up, 2).A[2] == 2, "the edge is found from the bend");
            Check(SheetSection.MayCarry(P(0, 60, 2), P(100, 60, 2), up, 2) && !SheetSection.MayCarry(P(100, 0, 2), P(100, 60, 2), up, 2), "only edges along the bend are tried");
        }

        private static void Widths()
        {
            // The bend covers x = 10 to x = 70 of 100. n = +z and o = +y give n x o = -x, so "start" is the end at x = 100: 30.
            SheetFaces made = Made(P(0, 60, 2), X, Y, Z, 0, 10, 70, 0, 0, 1, 90, 17);
            JObj p = One(Back(), made);
            Check(Near(Number(p.Get("start_setback")), 30) && Near(Number(p.Get("end_setback")), 10), "unequal setbacks go by the surface side");
            var under = new SheetPanels();
            under.AddFace(P(0, 0, 2), Z, true, 2); // drawn on top and thickened down: the surface side is the bottom
            JObj other = (JObj)Steps(new[] { Back() }, made, "tear", under)[0].Get("parameters");
            Check(Near(Number(other.Get("start_setback")), 10) && Near(Number(other.Get("end_setback")), 30), "the other surface side swaps them");
            Check(Refusal(delegate { Steps(new[] { Back() }, made, "tear", new SheetPanels()); }).Contains("surface side"), "unequal setbacks need the surface side");
            JObj centered = (JObj)Steps(new[] { Back() }, Made(P(0, 60, 2), X, Y, Z, 0, 20, 80, 0, 0, 1, 90, 17), "tear", new SheetPanels())[0].Get("parameters");
            Check(Near(Number(centered.Get("start_setback")), 20) && Near(Number(centered.Get("end_setback")), 20), "a centered width needs no side");

            // Slots 1.5 wide beside a bend from 10 to 90 that starts 3 inside; their bottoms lie 2.5 deeper, at y = 60 - 5.5.
            Func<bool, SheetFaces> slots = delegate(bool round) {
                SheetFaces f = Made(P(0, 60, 2), X, Y, Z, -3, 10, 90, 0, 0, 1, 90, 17);
                foreach (double lo in new[] { 8.5, 90 })
                    if (round) f.Add(Round(P(lo + 0.75, 54.5 + 0.75, 0), Z, 0.75, P(-1, 0, 0), P(0, -1, 0), Math.PI, 0, 2));
                    else f.Add(Flat(P(lo, 54.5, 0), P(lo + 1.5, 54.5, 0), P(lo + 1.5, 54.5, 2), P(lo, 54.5, 2)));
                return f; };
            foreach (bool round in new[] { false, true })
            {
                JObj rule = (JObj)Steps(new[] { Back() }, slots(round), null, Panels())[0].Get("relief_rule");
                Check((string)rule.Get("bend_relief_shape") == (round ? "obround" : "rectangular") && Near(Number(rule.Get("relief_width")), 1.5)
                    && Near(Number(rule.Get("relief_depth")), 2.5), "a relief slot's width and its depth behind the bend");
            }
            Check(Refusal(delegate { Steps(new[] { Back() }, slots(false), "tear", Panels()); }).Contains("relief cut"), "a slot under a tear is refused");
            Check(Refusal(delegate { Steps(new[] { Back() }, made, null, Panels()); }).Contains("not one at each free end"), "an unknown relief without a slot is refused");
        }

        private static void Chains()
        {
            // A Z: up 90 with a flat of 14, then outward 90 with radius 2 and a flat of 9.
            // Outer heights: 14 + (1 + 2) = 17, and 9 + (2 + 2) = 13.
            SheetFaces made = Made(P(0, 60, 2), X, Y, Z, 0, 0, 100, 0, 0, 1, 90, 14, -2, 90, 9);
            SheetPanels panels = Panels();
            List<MeasuredWall> walls = SheetSection.Read(new[] { Back() }, made, 2);
            int id = 0;
            List<JObj> items = SheetSteps.Build(walls, made, panels, Rule("tear"), "Z", false, delegate { return "t" + ++id; }, null);
            JObj a = (JObj)items[0].Get("parameters"), b = (JObj)items[1].Get("parameters");
            Check(items.Count == 2 && (string)items[0].Get("name") == "Z" && (string)items[1].Get("name") == "Z (2)", "a step for each bend, the first with the feature's name");
            Check(Near(Number(a.Get("height")), 17) && Near(Number(b.Get("height")), 13) && Near(Number(b.Get("radius")), 2), "each wall's own height");
            // The bend starts at y = 60, its axis is at z = 3, the wall runs from z = 3 to z = 17. It is 2 thick, from y = 61 to y = 63,
            // and the second bend folds toward +y: picked on the outer skin at y = 63.
            JArr pick = (JArr)((JArr)b.Get("edges"))[0];
            Check(Near(Number(pick[0]), 50) && Near(Number(pick[1]), 63) && Near(Number(pick[2]), 17) && (bool)b.Get("flip") == false
                && (string)b.Get("position") == "outside", "the second bend is picked on the skin it folds toward");
            panels.AddWall(walls[0], items);
            // The surface side was the top (+z). After folding up toward it, it faces back over the sheet, at y = 61.
            SheetPanel wall = panels.Find(P(0, 61, 10), Y);
            Check(wall != null && Near(wall.Normal[1], -1) && Near(wall.Point[1], 61), "a wall's surface side turns with the bend");
            // Then outward: the surface side is the outside of that bend, and faces up again.
            SheetPanel shelf = panels.Panels[2];
            Check(Near(shelf.Normal[2], 1), "the surface side after two opposite bends");
            Check(Refusal(delegate { SheetSection.Read(new[] { Back() }, Made(P(0, 60, 2), X, Y, Z, 0, 0, 100, 0, 0, 1, 90, 0, 1, 90, 9), 2); }).Length > 0,
                "two bends without a wall between them are refused");
        }

        private static void Corners()
        {
            // Two inside flanges of 90 degrees on the edges x = 100 and y = 60. The bends start at x = 97 and y = 57 and end
            // where the other begins. With a gap of 0.5 each wall runs on by R - g/sqrt(2) = 1 - 0.3535534 = 0.6464466, so the
            // walls end at x = 97.6464466 and y = 57.6464466, which is where SolidCraft's notch corner ends them.
            double run = 1 - 0.5 / Math.Sqrt(2);
            Func<double, double, SheetFaces> pair = delegate(double r, double end) {
                SheetFaces f = Made(P(0, 60, 2), X, Y, Z, -3, 0, end, 0, r, 1, 90, 17);
                SheetFaces g = Made(P(100, 0, 2), Y, X, Z, -3, 0, end - 40, 0, r, 1, 90, 17);
                f.Planes.AddRange(g.Planes); f.Cylinders.AddRange(g.Cylinders);
                return f; };
            List<JObj> items = Steps(new[] { Back(), Right() }, pair(run, 97), "tear", Panels());
            JObj p = (JObj)items[0].Get("parameters");
            Check(items.Count == 1 && ((JArr)p.Get("edges")).Count == 2, "equal flanges stay one step");
            Check(Near(Number(((JObj)items[0].Get("relief_rule")).Get("gap")), 0.5) && (string)p.Get("corner_relief_shape") == "notch"
                && Near(Number(p.Get("corner_relief")), 3), "the walls' run gives the miter gap");
            Check(Refusal(delegate { Steps(new[] { Back(), Right() }, pair(1.5, 97), "tear", Panels()); }).Contains("no miter gap explains"), "walls that overlap are refused");
            Check(Refusal(delegate { Steps(new[] { Back(), Right() }, pair(0, 95), "tear", Panels()); }).Length > 0, "bends cut back further are refused");
            Check(Refusal(delegate { Steps(new[] { Back() }, Made(P(0, 60, 2), X, Y, Z, -3, 0, 97, 0, run, 1, 90, 17), "tear", Panels()); }).Contains("no other flange"),
                "a wall that runs on alone is refused");
            SheetPanels earlier = Panels();
            earlier.AddFlanged(P(100, 0, 2), P(100, 60, 2));
            Check(Refusal(delegate { Steps(new[] { Back() }, Made(P(0, 60, 2), X, Y, Z, -3, 0, 100, 0, 0, 1, 90, 17), "tear", earlier); }).Contains("another flange's edge"),
                "a corner with an earlier flange is refused");
            SheetPanels unread = Panels();
            unread.AddUnread("Flange1");
            Check(Refusal(delegate { Steps(new[] { Back() }, Made(P(0, 60, 2), X, Y, Z, -3, 0, 100, 0, 0, 1, 90, 17), "tear", unread); }).Contains("Flange1"),
                "an earlier flange with unknown edges is named");
        }

        private static void Hems()
        {
            // Folded back over the top with R = 1 and a leg of 8, starting 3 inside the edge. SolidCraft's hem starts at the
            // edge, so 3 come off first. Its gap is 2 R = 2 and its length 8 + R + T = 11, folded over the picked side.
            SheetFaces made = Made(P(0, 60, 2), X, Y, Z, -3, 0, 100, 0, 0, 1, 180, 8);
            List<MeasuredWall> walls = SheetSection.Read(new[] { Back() }, made, 2);
            Check(SheetSteps.SquareBehind(walls[0], 3) && !SheetSteps.SquareBehind(walls[0], 60), "the sheet's sides run straight back");
            double trimmed = 0;
            Func<string> id = delegate { return "t"; };
            List<JObj> items = SheetSteps.Build(walls, made, Panels(), Rule("tear"), "Hem", false, id, delegate(MeasuredWall w, double by) {
                trimmed = by; return new JArr(50.0, 57.0, 2.0); });
            JObj p = (JObj)items[0].Get("parameters");
            Check((string)items[0].Get("kind") == "sheet_hem" && Near(trimmed, 3), "a half turn is a hem, and its strip comes off");
            Check(Near(Number(p.Get("length")), 11) && Near(Number(p.Get("gap")), 2) && (bool)p.Get("flip"), "hem length, gap, and side");
            Check(Refusal(delegate { SheetSteps.Build(walls, made, Panels(), Rule("tear"), "Hem", false, id, null); }).Contains("inside its edge"), "without a trim it is refused");

            // On a flange: its wall ends at z = 20; the hem takes 3 of it, so the flange becomes 17 high.
            SheetPanels panels = Panels();
            SheetFaces flange = Made(P(0, 60, 2), X, Y, Z, 0, 0, 100, 0, 0, 1, 90, 17);
            List<MeasuredWall> wall = SheetSection.Read(new[] { Back() }, flange, 2);
            List<JObj> built = SheetSteps.Build(wall, flange, panels, Rule("tear"), "Flange", false, id, null);
            panels.AddWall(wall[0], built);
            SheetPlane inner = Flat(P(0, 61, 3), P(100, 61, 3), P(100, 61, 20), P(0, 61, 20));
            SheetEdge top = new SheetEdge { A = P(0, 61, 20), B = P(100, 61, 20), First = inner, Second = Flat(P(0, 61, 20), P(100, 61, 20), P(100, 63, 20), P(0, 63, 20)) };
            List<MeasuredWall> hem = SheetSection.Read(new[] { top }, Made(P(0, 61, 20), X, Z, P(0, -1, 0), -3, 0, 100, 0, 0, 1, 180, 8), 2);
            var shortened = new List<SheetPanel>();
            Check(SheetSteps.ShortenWall(panels, hem[0], 3, shortened) && shortened.Count == 1 && shortened[0].Flange == built[0], "the hem's flange is found by its far edge");

            // A teardrop turns past 180 degrees.
            SheetFaces drop = Made(P(0, 60, 2), X, Y, Z, 0, 0, 100, 0, 0, 1, 210, 5);
            Check(Refusal(delegate { Steps(new[] { Back() }, drop, "tear", Panels()); }).Contains("210 degrees"), "a bend past half a turn is refused with its angle");
        }

        private static void Folds()
        {
            // A 100 x 60 sheet folded up at 90 degrees along x. The bend starts at y = 40 with R = 1 and K = 0.44, so it takes
            // pi/2 (1 + 0.88) = 2.9530971 of the 20 behind it and leaves a wall of 17.0469029.
            double wall = 20 - Math.PI / 2 * 1.88;
            var before = new SheetFaces();
            before.Add(Top); before.Add(Bottom);
            Func<double, bool, SheetFaces> made = delegate(double length, bool up) {
                return Made(P(0, 40, 2), X, Y, Z, 0, 0, 100, 0, 0, up ? 1 : -1, 90, length); };
            Func<SheetFaces, SheetFaces> after = delegate(SheetFaces f) {
                var all = new SheetFaces();
                all.Planes.AddRange(f.Planes); all.Cylinders.AddRange(f.Cylinders);
                all.Add(Flat(P(0, 0, 2), P(100, 0, 2), P(100, 40, 2), P(0, 40, 2)));
                all.Add(Flat(P(0, 0, 0), P(100, 0, 0), P(100, 40, 0), P(0, 40, 0)));
                return all; };
            SheetFaces fold = made(wall, true);
            JObj p = SheetFoldLine.Read(fold, before, after(fold), Panels(), 2, 0.44);
            JArr points = (JArr)p.Get("points"), a = (JArr)points[0], b = (JArr)points[1];
            Check(Near(Number(a[1]), 40) && Near(Number(b[1]), 40) && Near(Number(a[2]), 2) && Near(Math.Abs(Number(a[0]) - Number(b[0])), 100), "the line is where the bend starts");
            // Along +x with the surface side up, the left is +y. The part at y < 40 stays, which is the right.
            Check((string)p.Get("stays") == (Number(b[0]) > Number(a[0]) ? "right" : "left"), "the side that stays");
            Check((bool)p.Get("flip") == false && Near(Number(p.Get("angle")), 90) && (string)p.Get("position") == "start", "folded toward the surface side");
            SheetFaces down = made(wall, false);
            JObj q = SheetFoldLine.Read(down, before, after(down), Panels(), 2, 0.44);
            Check((bool)q.Get("flip") && Near(Number(((JArr)((JArr)q.Get("points"))[0])[2]), 2), "folded away, with the line still on the surface side");
            SheetFaces longer = made(18, true);
            Check(Refusal(delegate { SheetFoldLine.Read(longer, before, after(longer), Panels(), 2, 0.44); }).Contains("the bend took 2 mm, not the 2.9531 mm"), "another bend allowance is refused with both numbers");
            Check(Refusal(delegate { SheetFoldLine.Read(fold, new SheetFaces(), after(fold), Panels(), 2, 0.44); }).Contains("neither side"), "a fold whose fixed side is unknown is refused");
        }

        private static void Cuts()
        {
            // A 10 x 10 hole straight down.
            SheetFaces hole = Prism(P(20, 20, 2), P(30, 20, 2), P(30, 30, 2), P(20, 30, 2));
            Check(SheetCut.IsStraight(hole, Z, false), "sides along the sketch's normal are an ordinary cut");
            hole.Add(Flat(P(20, 20, 1), P(30, 20, 1), P(30, 30, 1), P(20, 30, 1)));
            Check(!SheetCut.IsStraight(hole, Z, false) && SheetCut.IsStraight(hole, Z, true), "a floor needs a depth");

            // The flange starts at y = 60, R = 1, K = 0.44: the bend is pi/2 * 1.88 = 2.9530971 flat. A slot from y = 50 to y = 70
            // in the flat reaches 70 - 60 - 2.9530971 = 7.0469029 up the wall, which starts at z = 3.
            double top = 3 + 10 - Math.PI / 2 * 1.88;
            SheetFaces bent = Made(P(0, 60, 2), X, Y, Z, 0, 0, 100, 0, 0, 1, 90, 17);
            var region = new Region();
            var loop = new Loop(true);
            double[][] slot = { new[] { 4.0, 5 }, new[] { 6.0, 5 }, new[] { 6.0, 7 }, new[] { 4.0, 7 } }; // cm
            for (int i = 0; i < 4; i++) loop.Boundary.Add(new[] { slot[i][0], slot[i][1], slot[(i + 1) % 4][0], slot[(i + 1) % 4][1] });
            region.Loops.Add(loop);
            Func<double[], double> flat = delegate(double[] p) { return 10 * SheetCut.ToOutline(p[0] / 10, p[1] / 10, new[] { region }); };
            Func<double, SheetFaces> cut = delegate(double z) {
                var f = new SheetFaces();
                foreach (double x in new[] { 40.0, 60 }) // each side: down the sheet, round the bend, and up the wall
                    f.Add(Flat(P(x, 50, 0), P(x, 60, 0), P(x, 63, 3), P(x, 63, z), P(x, 61, z), P(x, 61, 3), P(x, 60, 2), P(x, 50, 2)));
                f.Add(Flat(P(40, 50, 0), P(60, 50, 0), P(60, 50, 2), P(40, 50, 2)));
                f.Add(Flat(P(40, 61, z), P(60, 61, z), P(60, 63, z), P(40, 63, z)));
                return f; };
            Check(!SheetCut.IsStraight(cut(top), Z, false), "a cut around a bend isn't straight");
            Check(Refusal(delegate { SheetCut.RequireUnrolled(cut(top), bent, P(0, 0, 2), Z, 2, 0.44, flat, 1e-4); }) == "", "the cut laid flat has the sketch's corners");
            Check(Refusal(delegate { SheetCut.RequireUnrolled(cut(top + 0.5), bent, P(0, 0, 2), Z, 2, 0.44, flat, 1e-4); }).Contains("0.5 mm off"), "a cut that ends elsewhere is refused with the distance");
            Check(Refusal(delegate { SheetCut.RequireUnrolled(cut(top), bent, P(0, 0, 2), Z, 2, 0.3, flat, 1e-4); }).Length > 0, "another K factor lays it elsewhere");
        }

        // The sides of a hole through the sheet, from its corners on the top.
        private static SheetFaces Prism(params double[][] corners)
        {
            var faces = new SheetFaces();
            for (int i = 0; i < corners.Length; i++)
            {
                double[] a = corners[i], b = corners[(i + 1) % corners.Length];
                faces.Add(Flat(a, b, SheetSection.Plus(b, Z, -2), SheetSection.Plus(a, Z, -2)));
            }
            return faces;
        }

        private static void Outlines()
        {
            // An obround punch: two straight sides 20 long, 6 apart, and two half circles of radius 3.
            var slot = new SheetFaces();
            slot.Add(Flat(P(20, 17, 0), P(40, 17, 0), P(40, 17, 2), P(20, 17, 2)));
            slot.Add(Flat(P(20, 23, 0), P(40, 23, 0), P(40, 23, 2), P(20, 23, 2)));
            slot.Add(Round(P(20, 20, 0), Z, 3, P(0, 1, 0), P(-1, 0, 0), Math.PI, 0, 2));
            slot.Add(Round(P(40, 20, 0), Z, 3, P(0, -1, 0), P(1, 0, 0), Math.PI, 0, 2));
            SheetOutline outline = SheetOutline.Punch(slot, 2, "punch");
            IList<Region> regions;
            SketchBuilder sketch = outline.Sketch("s1", "Punch", false, out regions);
            JObj record = sketch.Build();
            Check(outline.Loops.Count == 1 && ((JArr)record.Get("lines")).Count == 2 && ((JArr)record.Get("arcs")).Count == 2 && regions.Count == 1, "a punched slot becomes one outline");
            foreach (JObj arc in (JArr)record.Get("arcs")) Check(Near(Number(arc.Get("radius_mm")), 3) && Near(Number(arc.Get("sweep_deg")), 180), "its half circles");
            JObj cut = outline.Cut("e1", "Punch", false, sketch, regions, 2);
            Check((string)cut.Get("operation") == "cut" && Near(Number(((JObj)cut.Get("extent")).Get("distance_mm")), 2)
                && (string)((JObj)cut.Get("extent")).Get("direction") == "negative", "it is cut one thickness down");

            // Two round punches: each a cylinder with a rim on either skin.
            var holes = new SheetFaces();
            foreach (double x in new[] { 20.0, 50 })
            {
                var c = new SheetCylinder { Point = P(x, 20, 0), Axis = Z, Radius = 4, Inside = P(x + 4, 20, 1) };
                c.Rims.Add(P(x, 20, 0)); c.Rims.Add(P(x, 20, 2));
                holes.Add(c);
            }
            Check(SheetOutline.Punch(holes, 2, "punch").Loops.Count == 2, "round punches are circles");
            holes.Cylinders[1].Point = P(25, 20, 0);
            holes.Cylinders[1].Rims[0] = P(25, 20, 0); holes.Cylinders[1].Rims[1] = P(25, 20, 2);
            Check(Refusal(delegate { SheetOutline.Punch(holes, 2, "punch"); }).Contains("across each other"), "outlines that cross are refused");
            SheetFaces open = Prism(P(20, 20, 2), P(30, 20, 2), P(30, 30, 2), P(20, 30, 2));
            open.Planes.RemoveAt(3);
            Check(Refusal(delegate { SheetOutline.Punch(open, 2, "punch"); }).Contains("don't close"), "an open outline is refused");
            SheetFaces formed = Prism(P(20, 20, 2), P(30, 20, 2), P(30, 30, 2), P(20, 30, 2));
            formed.Others = 2;
            Check(Refusal(delegate { SheetOutline.Punch(formed, 2, "punch"); }).Contains("shapes the sheet"), "a forming punch is refused");
            SheetFaces deep = Prism(P(20, 20, 2), P(30, 20, 2), P(30, 30, 2), P(20, 30, 2));
            Check(Refusal(delegate { SheetOutline.Punch(deep, 3, "punch"); }).Contains("not at the sheet's 3 mm"), "sides that don't go through are refused");

            // A rip 0.5 wide across the 60 mm.
            var rip = new SheetFaces();
            rip.Add(Flat(P(50, 0, 0), P(50, 60, 0), P(50, 60, 2), P(50, 0, 2)));
            rip.Add(Flat(P(50.5, 0, 0), P(50.5, 60, 0), P(50.5, 60, 2), P(50.5, 0, 2)));
            SheetOutline strip = SheetOutline.Rip(rip, 2, "rip");
            sketch = strip.Sketch("s2", "Rip", false, out regions);
            Check(((JArr)sketch.Build().Get("lines")).Count == 4 && Near(SheetSection.Distance(strip.Loops[0][1].A, strip.Loops[0][1].B), 0.5), "a rip is a strip as wide as its gap");
            rip.Planes[1] = Flat(P(50.5, 0, 0), P(50.5, 50, 0), P(50.5, 50, 2), P(50.5, 0, 2));
            Check(Refusal(delegate { SheetOutline.Rip(rip, 2, "rip"); }).Contains("rectangular gap"), "uneven sides are refused");

            // A corner chamfer of 5 x 8 at (100, 60).
            var chamfer = new SheetFaces();
            chamfer.Add(Flat(P(95, 60, 0), P(100, 52, 0), P(100, 52, 2), P(95, 60, 2)));
            var corner = new SheetEdge { A = P(100, 60, 0), B = P(100, 60, 2), First = Back().Second, Second = Right().First };
            var elsewhere = new SheetEdge { A = P(0, 60, 0), B = P(0, 60, 2), First = Back().Second, Second = Flat(P(0, 0, 0), P(0, 60, 0), P(0, 60, 2), P(0, 0, 2)) };
            SheetOutline triangle = SheetOutline.Corners(chamfer, new[] { elsewhere, corner }, 2, "corner chamfer");
            Check(triangle.Loops.Count == 1 && triangle.Loops[0].Count == 3 && Near(triangle.Loops[0][0].A[0], 100) && Near(triangle.Loops[0][0].A[1], 60), "a chamfer takes the triangle to the old corner");
            Check(Refusal(delegate { SheetOutline.Corners(chamfer, new[] { elsewhere }, 2, "corner chamfer"); }).Contains("no corner"), "a chamfer without its corner is refused");
        }

        private static void Rolls()
        {
            // A line rolled a quarter turn: a tube piece of inner radius 10, 50 long.
            var made = new SheetFaces();
            made.Add(Round(P(0, 0, 5), Z, 10, X, Y, Math.PI / 2, 0, 50));
            made.Add(Round(P(0, 0, 5), Z, 12, X, Y, Math.PI / 2, 0, 50));
            SketchBuilder sketch;
            JObj roll = SheetRoll.Read(made, 2, "s1", "Roll", false, out sketch);
            JObj arc = (JObj)((JArr)sketch.Build().Get("arcs"))[0];
            Check((string)roll.Get("kind") == "sheet_contour" && Near(Number(roll.Get("distance_mm")), 50) && (string)roll.Get("thickness_side") == "right", "a roll is a contour along an arc");
            Check(Near(Number(arc.Get("radius_mm")), 10) && Near(Number(arc.Get("sweep_deg")), 90), "the arc is the inner skin, with the sheet outside");
            Check(Near(Number(((JArr)sketch.Plane.Get("origin"))[2]), 5), "it starts at the tube's end");
            made.Add(Flat(P(10, 0, 5), P(30, 0, 5), P(30, 0, 55), P(10, 0, 55)));
            Check(Near(Number(SheetRoll.Read(made, 2, "s1", "Roll", false, out sketch).Get("distance_mm")), 50), "its flat ends lie across the axis");
            made.Add(Flat(P(10, 5, 5), P(30, 5, 5), P(30, 5, 55), P(10, 5, 55)));
            Check(Refusal(delegate { SketchBuilder s; SheetRoll.Read(made, 2, "s1", "Roll", false, out s); }).Contains("beside the tube"), "a flat beside the tube is refused");
        }

        private static void Rules()
        {
            Check(SheetRules.NotLinear("kBendTableUnfoldMethod", delegate { return "Steel"; }).Contains("kBendTableUnfoldMethod \"Steel\""), "a bend table is named");
            Check(SheetRules.NotLinear("kBendTableUnfoldMethod", delegate { throw new Exception("no name"); }).Contains("kBendTableUnfoldMethod;"), "an unread name is left out");
            JObj relief = SheetRules.Relief("kRoundBendReliefShape", delegate { return 2; }, delegate { return 3; });
            Check((string)relief.Get("bend_relief_shape") == "obround" && Near(Number(relief.Get("relief_width_mm")), 2) && Near(Number(relief.Get("relief_depth_mm")), 3), "the style's relief");
            Check((string)SheetRules.Relief("kTearReliefShape", delegate { throw new Exception(); }, delegate { throw new Exception(); }).Get("bend_relief_shape") == "tear", "a tear has no sizes");
            JObj face = new JObj().Add("kind", "sheet_face"), flange = new JObj().Add("kind", "sheet_flange").Add("relief_rule", new JObj().Add("relief_width", 2.0).Add("relief_depth", 3.0));
            Check(SheetRules.AddRelief(new JArr(face, flange), relief) && Near(Number(face.Get("relief_width_mm")), 2), "the first face carries the style's relief");
            JObj plain = new JObj().Add("kind", "sheet_face");
            ((JObj)flange.Get("relief_rule")).Add("relief_width", 1.0);
            Check(!SheetRules.AddRelief(new JArr(plain, flange), relief) && !plain.Has("relief_width_mm"), "a flange with another size keeps the style's out");
            SheetPanels panels = Panels();
            Check(panels.Holds(P(5, 5, 0), Z) && panels.Holds(P(5, 5, 2), P(0, 0, -1)), "a piece in the sheet's own thickness");
            Check(!panels.Holds(P(5, 5, 2), Z) && !panels.Holds(P(5, 5, 5), Z), "a piece on top of the sheet, or off it");
        }
    }
}
