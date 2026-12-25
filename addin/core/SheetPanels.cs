using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>One flat panel of the exported sheet.</summary>
    public sealed class SheetPanel
    {
        public double[] Point;  // on the surface side
        public double[] Normal; // out of the surface side: the side the first face was thickened toward
        public JObj Flange;     // the exported flange whose wall this is; null for the first face
        public double[] FarLo, FarHi; // the wall's far edge, on one of its skins
    }

    /// <summary>
    /// The flat panels exported so far, and the edges flanges stand on. SolidCraft measures some things from the
    /// sheet's surface side, which a finished body no longer shows; it is known here from the first face on.
    /// </summary>
    public sealed class SheetPanels
    {
        private readonly List<SheetPanel> _panels = new List<SheetPanel>();
        private readonly List<double[][]> _flanged = new List<double[][]>();
        private string _unread;
        public double Thickness;

        public IList<SheetPanel> Panels { get { return _panels; } }

        /// <summary>The first face. SolidCraft thickens it along x cross y of its sketch, or against it when flipped.</summary>
        public void AddFace(double[] sketchPoint, double[] sketchNormal, bool flip, double thickness)
        {
            double[] normal = Geo.Normalize(flip ? Geo.Negate(sketchNormal) : sketchNormal);
            Thickness = thickness;
            _panels.Add(new SheetPanel { Point = SheetSection.Plus(sketchPoint, normal, thickness), Normal = normal });
        }

        /// <summary>The panel whose slab the plane through the point with this normal bounds, or null.</summary>
        public SheetPanel Find(double[] point, double[] normal)
        {
            SheetPanel found = null;
            foreach (SheetPanel panel in _panels)
            {
                if (!SheetSection.Parallel(Geo.Normalize(normal), panel.Normal)) continue;
                double depth = Geo.Dot(SheetSection.Minus(point, panel.Point), panel.Normal);
                if (Math.Abs(depth) > SheetSection.Tol && Math.Abs(depth + Thickness) > SheetSection.Tol) continue;
                // Two panels in one plane that disagree about the surface side answer nothing.
                if (found != null && Geo.Dot(found.Normal, panel.Normal) < 0) return null;
                found = panel;
            }
            return found;
        }

        /// <summary>Remember the walls a flange, hem, or contour flange added.</summary>
        public void AddWall(MeasuredWall wall, IList<JObj> items)
        {
            SheetPanel from = Find(wall.Edge.A, wall.Normal);
            for (int i = 0; i < wall.Bends.Count; i++)
            {
                MeasuredBend bend = wall.Bends[i];
                if (from == null) break;
                bool outside = Geo.Dot(from.Normal, bend.From) > 0;
                double[] normal = outside ? bend.To : Geo.Negate(bend.To);
                // The inner skin is the surface side unless the surface is on the bend's outside.
                double[] point = outside ? SheetSection.Plus(bend.EndLo, bend.To, Thickness) : bend.EndLo;
                from = new SheetPanel { Point = point, Normal = normal, Flange = items == null || i >= items.Count ? null : items[i],
                    FarLo = bend.FarLo, FarHi = bend.FarHi };
                _panels.Add(from);
            }
            AddFlanged(wall.Edge.A, wall.Edge.B);
        }

        /// <summary>A flange whose edges couldn't be read: no later corner can be ruled out.</summary>
        public void AddUnread(string flange) { if (_unread == null) _unread = flange; }

        /// <summary>Whether a new piece that starts at the point and grows along the direction fills the slab of a panel.</summary>
        public bool Holds(double[] point, double[] growth)
        {
            SheetPanel panel = Find(point, growth);
            if (panel == null) return false;
            bool onSurface = Math.Abs(Geo.Dot(SheetSection.Minus(point, panel.Point), panel.Normal)) < SheetSection.Tol;
            return onSurface == (Geo.Dot(growth, panel.Normal) < 0);
        }

        public void AddFlanged(double[] a, double[] b) { _flanged.Add(new[] { a, b }); }

        /// <summary>
        /// SolidCraft closes the corner of two flanges by itself, also when they are two features. So an edge that
        /// comes near another flange's edge at an angle is refused unless the corner was measured.
        /// </summary>
        public void RequireClear(SheetEdge edge, double reach)
        {
            if (_unread != null) throw SheetSection.Refuse("the edges of " + _unread + " couldn't be read, so a shared corner can't be ruled out");
            foreach (double[][] other in _flanged) RequireApart(edge.A, edge.B, other[0], other[1], reach);
        }

        public static void RequireApart(double[] a, double[] b, double[] c, double[] d, double reach)
        {
            if (SheetSection.Parallel(Geo.Normalize(SheetSection.Minus(b, a)), Geo.Normalize(SheetSection.Minus(d, c)))) return;
            double gap = Math.Min(Math.Min(ToSegment(a, c, d), ToSegment(b, c, d)), Math.Min(ToSegment(c, a, b), ToSegment(d, a, b)));
            if (gap < reach)
                throw SheetSection.Refuse("the flange comes within " + SheetSection.Mm(gap) + " of another flange's edge, closer than "
                    + SheetSection.Mm(reach) + ", so the two meet in a corner that isn't mapped");
        }

        private static double ToSegment(double[] p, double[] a, double[] b)
        {
            double[] ab = SheetSection.Minus(b, a);
            double t = Geo.Dot(SheetSection.Minus(p, a), ab) / Geo.Dot(ab, ab);
            return SheetSection.Distance(p, SheetSection.Plus(a, ab, Math.Max(0, Math.Min(1, t))));
        }
    }

    /// <summary>What a flange's bend relief left in the sheet beside the bend.</summary>
    public sealed class MeasuredRelief
    {
        public string Shape; // rectangular, obround, or tear
        public double Width, Depth;
    }

    /// <summary>Turns measured walls into the export's sheet_flange and sheet_hem steps.</summary>
    public static class SheetSteps
    {
        /// <summary>
        /// The setbacks of a flange that covers only part of its edge. SolidCraft's "start" is the end met first
        /// when walking along n x o: n out of the sheet's surface side, o out of the sheet at the edge. Equal setbacks need no side.
        /// </summary>
        public static double[] Setbacks(MeasuredWall wall, SheetPanels panels)
        {
            double lo = wall.FreeLo, hi = wall.FreeHi;
            if (Math.Abs(lo - hi) < SheetSection.Tol) return new[] { Units.Clean(lo), Units.Clean(lo) };
            SheetPanel panel = panels.Find(wall.Edge.A, wall.Normal);
            if (panel == null)
                throw SheetSection.Refuse("the flange leaves " + SheetSection.Mm(lo) + " and " + SheetSection.Mm(hi)
                    + " of its edge free, and the sheet's surface side, which tells start from end, is unknown");
            bool forward = Geo.Dot(wall.Along, Geo.Cross(panel.Normal, wall.Outward)) > 0;
            return forward ? new[] { Units.Clean(lo), Units.Clean(hi) } : new[] { Units.Clean(hi), Units.Clean(lo) };
        }

        /// <summary>
        /// The relief slots beside a bend that covers only part of its edge. SolidCraft cuts a slot one relief width
        /// wide beside the bend, from one relief depth inside the bend's first line out to the edge; an obround slot's
        /// inner end is a half circle across the width. Read from the slot's bottom: a flat one is rectangular, a round one obround.
        /// </summary>
        public static MeasuredRelief Relief(MeasuredWall wall, SheetFaces made, double thickness, bool tear)
        {
            var found = new List<double[]>(); // from, to along the edge; depth; round
            Func<double[], double> x = delegate(double[] p) { return Geo.Dot(SheetSection.Minus(p, wall.Edge.A), wall.Outward); };
            Func<double[], double> y = delegate(double[] p) { return Geo.Dot(SheetSection.Minus(p, wall.Edge.A), wall.Normal); };
            Func<double[], double> z = delegate(double[] p) { return Geo.Dot(SheetSection.Minus(p, wall.Edge.A), wall.Along); };
            foreach (SheetPlane plane in made.Planes)
            {
                if (!SheetSection.Parallel(Geo.Normalize(plane.Normal), wall.Outward) || plane.Vertices.Count == 0) continue;
                double depth = wall.Offset - x(plane.Vertices[0]);
                if (depth < SheetSection.Tol) continue;
                double lo = Double.PositiveInfinity, hi = Double.NegativeInfinity;
                bool inSheet = true;
                foreach (double[] v in plane.Vertices)
                {
                    lo = Math.Min(lo, z(v)); hi = Math.Max(hi, z(v));
                    inSheet &= y(v) < SheetSection.Tol && y(v) > -thickness - SheetSection.Tol;
                }
                if (inSheet) found.Add(new[] { lo, hi, depth, 0 });
            }
            foreach (SheetCylinder round in made.Cylinders)
            {
                if (!SheetSection.Parallel(Geo.Normalize(round.Axis), wall.Normal)) continue;
                double center = z(round.Point), radius = round.Radius;
                found.Add(new[] { center - radius, center + radius, wall.Offset - (x(round.Point) - radius), 1 });
            }
            bool freeLo = wall.FreeLo > SheetSection.Tol, freeHi = wall.FreeHi > SheetSection.Tol;
            if (tear || (!freeLo && !freeHi))
            {
                if (found.Count > 0) throw SheetSection.Refuse("the sheet has a relief cut beside the bend that the feature's settings don't explain");
                return new MeasuredRelief { Shape = "tear" };
            }
            if (found.Count != (freeLo ? 1 : 0) + (freeHi ? 1 : 0))
                throw SheetSection.Refuse("found " + found.Count + " bend relief cuts beside the bend, not one at each free end");
            MeasuredRelief relief = null;
            bool sawLo = false, sawHi = false;
            foreach (double[] slot in found)
            {
                if (Math.Abs(slot[1] - wall.Lo) < SheetSection.Tol && slot[0] >= -SheetSection.Tol) sawLo = true;
                else if (Math.Abs(slot[0] - wall.Hi) < SheetSection.Tol && slot[1] <= wall.Edge.Length + SheetSection.Tol) sawHi = true;
                else throw SheetSection.Refuse("a bend relief lies from " + SheetSection.Mm(slot[0]) + " to " + SheetSection.Mm(slot[1])
                    + " along the edge, not beside the bend");
                var one = new MeasuredRelief { Shape = slot[3] == 1 ? "obround" : "rectangular",
                    Width = Units.Clean(slot[1] - slot[0]), Depth = Units.Clean(slot[2]) };
                if (relief != null && (relief.Shape != one.Shape || Math.Abs(relief.Width - one.Width) > SheetSection.Tol
                    || Math.Abs(relief.Depth - one.Depth) > SheetSection.Tol))
                    throw SheetSection.Refuse("the two bend reliefs differ");
                relief = one;
            }
            if (sawLo != freeLo || sawHi != freeHi) throw SheetSection.Refuse("a free end of the bend has no relief cut");
            return relief;
        }

        /// <summary>
        /// The miter gap of the corner between two flanges of 90 degrees whose bends start (R+T) before the edge.
        /// SolidCraft's notch corner leaves the bends square, ending where the other bend begins, and runs each wall
        /// on by R - g/sqrt(2). So the measured run gives g; a corner of any other shape is refused.
        /// </summary>
        public static double CornerGap(MeasuredWall one, MeasuredWall two, double thickness)
        {
            if (one.Bends.Count != 1 || two.Bends.Count != 1) throw SheetSection.Refuse("a corner between flanges of several bends isn't mapped");
            MeasuredBend a = one.Bends[0], b = two.Bends[0];
            if (Math.Abs(a.Angle - Math.PI / 2) > 1e-6 || Math.Abs(b.Angle - Math.PI / 2) > 1e-6 || Math.Abs(a.Radius - b.Radius) > SheetSection.Tol)
                throw SheetSection.Refuse("a mitered corner is mapped only between two 90 degree bends of one radius");
            if (Math.Abs(one.Offset + a.Radius + thickness) > SheetSection.Tol || Math.Abs(two.Offset + a.Radius + thickness) > SheetSection.Tol)
                throw SheetSection.Refuse("a mitered corner is mapped only for bends that stay inside the edge");
            if (Geo.Dot(a.From, b.From) < 0) throw SheetSection.Refuse("the flanges at the corner fold to opposite sides");
            if (Math.Abs(Geo.Dot(one.Along, two.Along)) > SheetSection.AngleTol) throw SheetSection.Refuse("a mitered corner is mapped only at a right angle");
            foreach (bool aHi in new[] { true, false }) foreach (bool bHi in new[] { true, false })
            {
                if (SheetSection.Distance(aHi ? a.StartHi : a.StartLo, bHi ? b.StartHi : b.StartLo) > SheetSection.Tol) continue;
                double runA = aHi ? a.After : a.Before, runB = bHi ? b.After : b.Before;
                double gap = (a.Radius - runA) * Math.Sqrt(2);
                if (Math.Abs(runA - runB) > SheetSection.Tol || runA < -SheetSection.Tol || gap < -SheetSection.Tol)
                    throw SheetSection.Refuse("the walls run " + SheetSection.Mm(runA) + " and " + SheetSection.Mm(runB)
                        + " past their bends, which no miter gap explains at radius " + SheetSection.Mm(a.Radius));
                return Units.Clean(Math.Max(0, gap));
            }
            throw SheetSection.Refuse("the two bends at the corner don't end where the other begins, so its relief isn't the trimmed corner");
        }

        /// <summary>The wall ends that run on past their bend must all be corners that were measured.</summary>
        private static void RequireSquareEnds(MeasuredWall wall, bool lo, bool hi)
        {
            foreach (MeasuredBend bend in wall.Bends)
                if ((!lo && Math.Abs(bend.Before) > SheetSection.Tol) || (!hi && Math.Abs(bend.After) > SheetSection.Tol))
                    throw SheetSection.Refuse("a wall runs " + SheetSection.Mm(Math.Max(bend.Before, bend.After)) + " past its bend where no other flange meets it");
        }

        /// <summary>
        /// The steps that build the walls: one sheet_flange per bend, or one sheet_hem per half turn. The first has the feature's name.
        /// <paramref name="rule"/> carries thickness, bend_radius, k_factor, unfold_method, and the relief as the
        /// feature states it. <paramref name="trim"/> is asked to cut a strip off the sheet when a hem starts inside its edge.
        /// </summary>
        public static List<JObj> Build(IList<MeasuredWall> walls, SheetFaces made, SheetPanels panels, JObj rule, string name, bool suppressed,
            Func<string> id, Func<MeasuredWall, double, JArr> trim)
        {
            double thickness = Convert.ToDouble(rule.Get("thickness"), System.Globalization.CultureInfo.InvariantCulture);
            bool tear = Object.Equals(rule.Get("bend_relief_shape"), "tear");
            var groups = new List<KeyValuePair<string, JObj>>();
            double? gap = null;
            var corners = new List<int>[walls.Count];
            for (int i = 0; i < walls.Count; i++) corners[i] = new List<int>();
            for (int i = 0; i < walls.Count; i++)
                for (int j = i + 1; j < walls.Count; j++)
                {
                    if (FlangeCompatibility.Meet(Cm(walls[i].Edge.A), Cm(walls[i].Edge.B), Cm(walls[j].Edge.A), Cm(walls[j].Edge.B)))
                    {
                        double one = CornerGap(walls[i], walls[j], thickness);
                        if (gap.HasValue && Math.Abs(gap.Value - one) > SheetSection.Tol) throw SheetSection.Refuse("the corners have different miter gaps");
                        gap = one;
                        corners[i].Add(j); corners[j].Add(i);
                    }
                    else SheetPanels.RequireApart(walls[i].Edge.A, walls[i].Edge.B, walls[j].Edge.A, walls[j].Edge.B, Near(walls[i], thickness));
                }
            foreach (MeasuredWall wall in walls)
            {
                panels.RequireClear(wall.Edge, Near(wall, thickness));
                bool lo = false, hi = false;
                int at = walls.IndexOf(wall);
                foreach (int other in corners[at])
                {
                    SheetEdge e = walls[other].Edge;
                    lo |= SheetSection.Distance(wall.Edge.A, e.A) < 1e-6 || SheetSection.Distance(wall.Edge.A, e.B) < 1e-6;
                    hi |= SheetSection.Distance(wall.Edge.B, e.A) < 1e-6 || SheetSection.Distance(wall.Edge.B, e.B) < 1e-6;
                }
                wall.CornerLo = lo;
                wall.CornerHi = hi;
                RequireSquareEnds(wall, lo, hi);
            }
            int depth = 0;
            foreach (MeasuredWall wall in walls) depth = Math.Max(depth, wall.Bends.Count);
            var found = new List<JObj>();
            for (int level = 0; level < depth; level++)
                foreach (MeasuredWall wall in walls)
                {
                    if (level >= wall.Bends.Count) continue;
                    int at = walls.IndexOf(wall);
                    JObj item = Step(wall, level, made, panels, rule, tear, corners[at].Count > 0, corners[at].Count > 0 ? gap : null, trim);
                    // Edges with the same values go into one step, as they were in one feature.
                    string key = level + Json.Write(item, false);
                    JArr pick = Pick(wall, level);
                    JObj same = null;
                    foreach (KeyValuePair<string, JObj> group in groups) if (group.Key == key) same = group.Value;
                    if (same != null) { ((JArr)((JObj)same.Get("parameters")).Get("edges")).Add(pick); continue; }
                    groups.Add(new KeyValuePair<string, JObj>(key, item));
                    found.Add(item);
                    ((JObj)item.Get("parameters")).Add("edges", new JArr((object)pick));
                }
            for (int i = 0; i < found.Count; i++)
            {
                string own = i == 0 ? name : name + " (" + (i + 1) + ")";
                ((JObj)found[i].Get("parameters")).Add("name", own);
                found[i].Add("id", id()).Add("name", own).Add("suppressed", suppressed);
            }
            return found;
        }

        /// <summary>Whether an exported flange's own values describe the faces it left. The words come from the source, the faces decide.</summary>
        public static bool Agrees(JObj parameters, IList<MeasuredWall> walls, double thickness)
        {
            Func<string, double> number = delegate(string key) {
                return Convert.ToDouble(parameters.Get(key), System.Globalization.CultureInfo.InvariantCulture); };
            foreach (MeasuredWall wall in walls)
            {
                if (wall.Bends.Count != 1) return false;
                MeasuredBend bend = wall.Bends[0];
                double tan = Math.Tan(bend.Angle / 2);
                double height = Object.Equals(parameters.Get("height_from"), "inner") ? bend.Wall + bend.Radius * tan : bend.OuterHeight(thickness);
                if (!Object.Equals(parameters.Get("position"), "inside") || Math.Abs(wall.Offset + (bend.Radius + thickness) * tan) > 1e-3
                    || Math.Abs(height - number("height")) > 1e-3 || Math.Abs(bend.Radius - number("radius")) > 1e-3
                    || Math.Abs(bend.Angle * 180 / Math.PI - number("angle")) > 1e-3
                    || !Object.Equals(parameters.Get("flip"), !wall.TowardPick)) return false;
            }
            return true;
        }

        // How near another flange's edge may come before SolidCraft would close a corner: both bends' widths.
        private static double Near(MeasuredWall wall, double thickness)
        {
            double most = 0;
            foreach (MeasuredBend bend in wall.Bends) most = Math.Max(most, bend.Radius);
            return 4 * (most + thickness);
        }

        private static double[] Cm(double[] mm) { return new[] { mm[0] / 10, mm[1] / 10, mm[2] / 10 }; }

        private static JArr Point(double[] p) { return new JArr(Units.Clean(p[0]), Units.Clean(p[1]), Units.Clean(p[2])); }

        private static double[] Middle(double[] a, double[] b) { return new[] { (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2 }; }

        // The first bend is picked where Inventor's edge is, a later one on the far edge of the wall before it,
        // on the skin it folds toward.
        private static JArr Pick(MeasuredWall wall, int level)
        {
            if (level == 0) return wall.Edge.Pick ?? Point(Middle(wall.Edge.A, wall.Edge.B));
            return Point(Middle(wall.Bends[level].StartLo, wall.Bends[level].StartHi));
        }

        private static JObj Step(MeasuredWall wall, int level, SheetFaces made, SheetPanels panels, JObj rule, bool tear, bool cornered,
            double? gap, Func<MeasuredWall, double, JArr> trim)
        {
            MeasuredBend bend = wall.Bends[level];
            double thickness = Convert.ToDouble(rule.Get("thickness"), System.Globalization.CultureInfo.InvariantCulture);
            if (bend.Angle > Math.PI + SheetSection.AngleTol)
                throw SheetSection.Refuse("a bend of " + SheetSection.Degrees(bend.Angle) + " with an inner radius of " + SheetSection.Mm(bend.Radius)
                    + " turns more than half around, and SolidCraft's bends stop at 180 degrees");
            if (bend.Radius <= SheetSection.Tol) throw SheetSection.Refuse("a bend without an inner radius");
            bool partial = wall.FreeLo > SheetSection.Tol || wall.FreeHi > SheetSection.Tol;
            if (partial && cornered) throw SheetSection.Refuse("a flange with a mitered corner at one end and a free end at the other isn't mapped");
            // The picked skin decides the side only for the first bend; a later one is picked on the skin it folds toward.
            bool away = level == 0 && !wall.TowardPick;
            if (Math.Abs(bend.Angle - Math.PI) <= SheetSection.AngleTol)
            {
                if (level == 0 && partial) throw SheetSection.Refuse("a hem covers only part of its edge, and SolidCraft's hem takes the whole edge");
                if (cornered) throw SheetSection.Refuse("hems that meet in a corner aren't mapped");
                if (level == 0 && wall.Offset > SheetSection.Tol) throw SheetSection.Refuse("the hem starts " + SheetSection.Mm(wall.Offset) + " outside its edge");
                if (level == 0 && wall.Offset < -SheetSection.Tol)
                {
                    if (trim == null) throw SheetSection.Refuse("the hem starts " + SheetSection.Mm(-wall.Offset) + " inside its edge");
                    wall.Edge.Pick = trim(wall, -wall.Offset);
                }
                // sheet.hem folds over the face opposite the picked edge unless flipped, and its length ends at the bend's outside.
                return new JObj().Add("kind", "sheet_hem").Add("parameters", new JObj()
                    .Add("length", Units.Clean(bend.Wall + bend.Radius + thickness)).Add("gap", Units.Clean(2 * bend.Radius))
                    .Add("flip", !away));
            }
            JObj own = new JObj();
            // Only a bend with a free end has a relief, and its size is measured below.
            foreach (KeyValuePair<string, object> pair in rule.Items)
                if (pair.Key != "relief_width" && pair.Key != "relief_depth") own.Add(pair.Key, pair.Value);
            own.Add("bend_relief_shape", "tear");
            own.Add("bend_radius", Units.Clean(bend.Radius));
            JObj parameters = new JObj().Add("type", "edge").Add("height", Units.Clean(bend.OuterHeight(thickness)))
                .Add("angle", Units.RadToDeg(bend.Angle)).Add("radius", Units.Clean(bend.Radius)).Add("height_from", "outer").Add("flip", away);
            if (level == 0)
            {
                SheetSection.Position(parameters, wall.Offset, bend.Radius, thickness, bend.Angle);
                MeasuredRelief relief = Relief(wall, made, thickness, tear);
                if (partial)
                {
                    double[] setbacks = Setbacks(wall, panels);
                    parameters.Add("start_setback", setbacks[0]).Add("end_setback", setbacks[1]);
                    own.Add("bend_relief_shape", relief.Shape);
                    if (relief.Shape != "tear")
                    {
                        if (relief.Shape == "obround" && relief.Depth < relief.Width / 2) throw SheetSection.Refuse("a round relief shallower than half its width");
                        own.Add("relief_width", relief.Width).Add("relief_depth", relief.Depth);
                    }
                }
            }
            else parameters.Add("position", "outside");
            if (gap.HasValue)
            {
                own.Add("gap", gap.Value);
                parameters.Add("corner_relief_shape", "notch").Add("corner_relief", Units.Clean(bend.Radius + thickness));
            }
            parameters.Add("bend_relief_shape", own.Get("bend_relief_shape"));
            return new JObj().Add("kind", "sheet_flange").Add("parameters", parameters).Add("relief_rule", own);
        }

        /// <summary>
        /// A hem that starts inside the edge of an exported flange's wall: that flange is shortened by as much.
        /// False when the edge isn't the far edge of such a wall over its whole width.
        /// </summary>
        public static bool ShortenWall(SheetPanels panels, MeasuredWall wall, double by, IList<SheetPanel> shortened)
        {
            foreach (SheetPanel panel in panels.Panels)
            {
                if (panel.Flange == null || panel.FarLo == null || !Object.Equals(panel.Flange.Get("kind"), "sheet_flange")) continue;
                if (!SameEdge(panel, wall.Edge, panels.Thickness)) continue;
                JObj parameters = (JObj)panel.Flange.Get("parameters");
                double height = Convert.ToDouble(parameters.Get("height"), System.Globalization.CultureInfo.InvariantCulture);
                if (height - by <= SheetSection.Tol || ((JArr)parameters.Get("edges")).Count != 1) return false;
                shortened.Add(panel);
                return true;
            }
            return false;
        }

        private static bool SameEdge(SheetPanel panel, SheetEdge edge, double thickness)
        {
            // The picked edge is on either skin, a thickness apart.
            Func<double[], double[], bool> near = delegate(double[] a, double[] b) {
                double[] d = SheetSection.Minus(a, b);
                double through = Math.Abs(Geo.Dot(d, panel.Normal));
                double beside = SheetSection.Length(SheetSection.Plus(d, panel.Normal, -Geo.Dot(d, panel.Normal)));
                return beside < SheetSection.Tol && (through < SheetSection.Tol || Math.Abs(through - thickness) < SheetSection.Tol); };
            return (near(panel.FarLo, edge.A) && near(panel.FarHi, edge.B)) || (near(panel.FarLo, edge.B) && near(panel.FarHi, edge.A));
        }

        /// <summary>
        /// Whether the sheet's sides run straight back from both ends of the edge for at least this far, so that a
        /// rectangle along the edge takes exactly that strip off.
        /// </summary>
        public static bool SquareBehind(MeasuredWall wall, double by)
        {
            SheetPlane big = null;
            foreach (SheetPlane plane in new[] { wall.Edge.First, wall.Edge.Second })
                if (plane != null && SheetSection.Parallel(Geo.Normalize(plane.Normal), wall.Normal)) big = plane;
            if (big == null) return false;
            foreach (double[] corner in new[] { wall.Edge.A, wall.Edge.B })
            {
                bool found = false;
                foreach (double[][] segment in big.Segments)
                    foreach (bool turn in new[] { false, true })
                    {
                        double[] from = segment[turn ? 1 : 0], to = segment[turn ? 0 : 1];
                        if (SheetSection.Distance(from, corner) > SheetSection.Tol) continue;
                        double[] way = SheetSection.Minus(to, from);
                        found |= SheetSection.Parallel(Geo.Normalize(way), wall.Outward)
                            && Geo.Dot(way, wall.Outward) < -by - SheetSection.Tol;
                    }
                if (!found) return false;
            }
            return true;
        }
    }
}
