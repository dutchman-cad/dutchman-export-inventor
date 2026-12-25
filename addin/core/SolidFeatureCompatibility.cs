using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>One face as Inventor gives it, in cm. What Point, Direction, Radius, and Second are depends on the kind.</summary>
    public sealed class FaceRecord
    {
        public string Kind;       // plane, cylinder, cone, sphere, torus, or other
        public double[] Point;    // on the plane, on the axis, or the center
        public double[] Direction; // a plane's outward normal, or the axis; null for a sphere
        public double Radius;     // of a cylinder, sphere, or torus; of a cone where Point is
        public double Second;     // a cone's half angle, or a torus's small radius
        public double[] On;       // a point on the face itself
        public List<double[]> Corners = new List<double[]>();
        public double Area;
        public string Body;
    }

    /// <summary>The solids of a part at one place in its history, in cm.</summary>
    public sealed class SolidState
    {
        public List<string> Bodies = new List<string>();
        public List<FaceRecord> Faces = new List<FaceRecord>();
        public double Volume;
        public Dictionary<string, double> Volumes = new Dictionary<string, double>(); // of each body
    }

    /// <summary>The walls of a rib as they came out: how thick at the sketch, and which way they narrow (null for no draft).</summary>
    public sealed class RibShape
    {
        public double Thickness, DraftDegrees;
        public double[] Pull;
    }

    // Inventor 2016 ShellDefinition uses a count and an indexed FaceSetItem,
    // rather than a ThicknessFaceSets collection. Keep dispatch testable without COM.
    public static class SolidFeatureCompatibility
    {
        // Definition-first dispatch is intentional: older releases expose inputs on
        // the feature itself. Missing values never acquire modeling defaults.
        public static object RequiredInput(object feature, string member)
        {
            try { return EdgeCompatibility.FeatureInput(feature, member); }
            catch (Exception ex) { throw new InvalidOperationException(
                feature.GetType().Name + ": required input " + member + ": " + ex.Message); }
        }

        // Shared profile booleans carry no source-to-replay target body identity.
        // Even selecting every source body is unsafe until that identity is preserved.
        public static void CheckBooleanBodyScope(string operation, int solidBodyCount)
        {
            if (operation == "new") return;
            if (solidBodyCount != 1)
                throw new InvalidOperationException("BooleanBodyScope: " + operation +
                    " with " + solidBodyCount + " solid bodies; affected-body selection has no verified exact replay mapping");
        }

        // RCW equality compares COM identity, not body names or just cardinality.
        public static void CheckAffectedBodies(System.Collections.Generic.IList<object> affected,
            System.Collections.Generic.IList<object> solids)
        {
            var actual = affected == null ? new System.Collections.Generic.HashSet<object>()
                : new System.Collections.Generic.HashSet<object>(affected);
            if (solids == null || solids.Count == 0 || actual.Count == 0
                || actual.Count != affected.Count || !actual.SetEquals(solids))
                throw new InvalidOperationException("BooleanBodyScope: affected-body selection is unreadable or a subset; source-to-replay body names are not established");
        }

        // Subset joins and cuts name their bodies. Returns null when every solid body
        // is affected (no explicit targets needed), else the affected bodies' replay
        // names. An unreadable selection or a body no replayed command named is refused.
        public static System.Collections.Generic.List<string> AffectedBodyTargets(
            System.Collections.Generic.IList<string> affected, System.Collections.Generic.IList<string> solids,
            System.Collections.Generic.ISet<string> known)
        {
            if (affected == null || affected.Count == 0 || solids == null || solids.Count == 0)
                throw new InvalidOperationException("BooleanBodyScope: affected-body selection is unreadable");
            var chosen = new System.Collections.Generic.List<string>();
            foreach (string n in affected)
            {
                if (String.IsNullOrEmpty(n) || chosen.Contains(n))
                    throw new InvalidOperationException("BooleanBodyScope: affected-body selection is unreadable or repeats a body");
                chosen.Add(n);
            }
            if (chosen.Count == solids.Count && new System.Collections.Generic.HashSet<string>(solids).SetEquals(chosen)) return null;
            foreach (string n in chosen)
                if (!known.Contains(n))
                    throw new InvalidOperationException("BooleanBodyScope: affected body " + n + " has no established replay body name");
            return chosen;
        }

        // A replay name must not collide with the engine's default Body<N> names or
        // with a body already named.
        public static bool ReplayBodyNameAllowed(string name, System.Collections.Generic.ISet<string> used)
        {
            if (String.IsNullOrEmpty(name) || used.Contains(name)) return false;
            return !System.Text.RegularExpressions.Regex.IsMatch(name, "^Body[0-9]+$");
        }

        public static JObj Combine(string id, string name, bool suppressed, string target,
            System.Collections.Generic.IList<string> tools, string operation, bool keepTools)
        {
            if (String.IsNullOrEmpty(target) || tools == null || tools.Count == 0)
                throw new InvalidOperationException("CombineFeature: target and tool bodies are required");
            if (operation != "join" && operation != "cut" && operation != "intersect")
                throw new InvalidOperationException("CombineFeature: unsupported operation " + operation);
            var seen = new System.Collections.Generic.HashSet<string>();
            var values = new JArr();
            foreach (string tool in tools)
            {
                if (String.IsNullOrEmpty(tool) || tool == target || !seen.Add(tool))
                    throw new InvalidOperationException("CombineFeature: ambiguous target/tool body identities");
                values.Add(tool);
            }
            return new JObj().Add("id", id).Add("name", name).Add("suppressed", suppressed)
                .Add("kind", "combine").Add("target", target).Add("tools", values)
                .Add("operation", operation).Add("keep_tools", keepTools);
        }

        public static int ShellFaceSetCount(object definition)
        {
            int count = Convert.ToInt32(EdgeCompatibility.Property(definition, "FaceSetCount"));
            if (count < 0) throw new InvalidOperationException("Shell: negative FaceSetCount");
            return count;
        }

        // ShellDirectionEnum values read back on Inventor 2016 (DE-06 sh_job.vb readback):
        // 41217 inside, 41218 outside, 41219 both sides. SolidCraft solid.shell takes inside|outside|both.
        public static string ShellDirection(int value)
        {
            switch (value)
            {
                case 41217: return "inside";
                case 41218: return "outside";
                case 41219: return "both";
                default: throw new InvalidOperationException("Shell: direction value " + value + " is not one of 41217 (inside), 41218 (outside), 41219 (both sides)");
            }
        }

        public static JObj Shell(string id, string name, bool suppressed, double thicknessMm, int direction,
            JArr removedFacePoints)
        {
            if (!(thicknessMm > 0) || Double.IsInfinity(thicknessMm))
                throw new InvalidOperationException("Shell: thickness must be finite and positive");
            string mapped = ShellDirection(direction);
            if (removedFacePoints == null) throw new InvalidOperationException("Shell: InputFaces is null");
            return new JObj().Add("id", id).Add("name", name).Add("kind", "shell")
                .Add("suppressed", suppressed).Add("thickness_mm", thicknessMm)
                .Add("direction", mapped).Add("faces", removedFacePoints);
        }

        /// <summary>
        /// The walls of a shell with a thickness of their own. SolidCraft's shell has one thickness, so each such wall
        /// is then moved by what it has more: the inner side of a shell to the inside, the outer side of one to the
        /// outside. Every set is a thickness in cm and the outer faces of the body as it was before the shell; the
        /// finished faces have to show each wall. A wall thinner than the others is refused: its finished side
        /// reaches past the wall that is moved, so the wall can't be picked safely.
        /// </summary>
        public static List<JObj> ShellWalls(string name, bool suppressed, double thickness, int direction,
            IList<KeyValuePair<double, List<FaceRecord>>> sets, IList<FaceRecord> finished, Func<string> nextId)
        {
            var steps = new List<JObj>();
            if (sets.Count == 0) return steps;
            string side = ShellDirection(direction);
            if (side == "both")
                throw new InvalidOperationException("Shell: unique face thicknesses (FaceSetItem) on both sides have no exact mapping: how a wall's own thickness is shared out isn't stated");
            foreach (KeyValuePair<double, List<FaceRecord>> set in sets)
            {
                double more = set.Key - thickness;
                if (!(more > WallTolerance) || Double.IsInfinity(more))
                    throw new InvalidOperationException("Shell: a unique face thickness (FaceSetItem) of " + Units.CmToMm(set.Key) +
                        " mm is not more than the shell's own; only thicker walls are mapped");
                if (set.Value.Count == 0) throw new InvalidOperationException("Shell: a unique face thickness (FaceSetItem) has no faces");
                var points = new JArr();
                foreach (FaceRecord outer in set.Value)
                {
                    if (outer.Kind != "plane")
                        throw new InvalidOperationException("Shell: a unique thickness (FaceSetItem) on a " + outer.Kind + " face has no exact mapping; only flat faces have");
                    // Inside, the wall's other side looks away from the outer face; outside, it looks the same way.
                    double sign = side == "inside" ? -1 : 1;
                    FaceRecord wall = null;
                    foreach (FaceRecord face in finished)
                        if (face.Kind == "plane" && Math.Abs(Geo.Dot(face.Direction, outer.Direction) - sign) <= AngleTolerance
                            && Math.Abs(Height(face.Point, outer.Point, outer.Direction) - sign * set.Key) <= WallTolerance)
                        {
                            if (wall != null) throw new InvalidOperationException("Shell: two finished faces fit one unique face thickness (FaceSetItem)");
                            wall = face;
                        }
                    if (wall == null) throw new InvalidOperationException("Shell: no finished face shows the unique face thickness (FaceSetItem) of " + Units.CmToMm(set.Key) + " mm");
                    // A point of the wall as the plain shell leaves it.
                    double[] on = side == "inside" ? wall.On : outer.On;
                    double shift = side == "inside" ? more : thickness;
                    points.Add(Units.Point3Mm(on[0] + shift * outer.Direction[0], on[1] + shift * outer.Direction[1], on[2] + shift * outer.Direction[2]));
                }
                steps.Add(new JObj().Add("id", nextId()).Add("name", name + " wall " + (steps.Count + 1)).Add("kind", "offset_faces")
                    .Add("suppressed", suppressed).Add("distance_mm", Units.CmToMm(more)).Add("faces", points));
            }
            return steps;
        }

        // ThickenFeature on solid faces (2016: Direction 20993 positive, 20994 negative, 20995 symmetric;
        // Operation 20481 join, 20482 cut, 20484 surface, 20485 new body; DE-01 probe).
        // Positive = along the outward face normal. Only these cases are exactly an offset of the faces:
        // join + positive (adds a layer) and cut + negative (removes a layer). Anything else is refused by name.
        public static JObj ThickenAsOffset(string id, string name, bool suppressed, double distanceMm,
            int direction, int operation, bool automaticFaceChain, bool createVerticalSurfaces,
            bool automaticBlending, JArr facePoints)
        {
            if (operation == 20484) throw new InvalidOperationException("Thicken: surface output (kSurfaceOperation) produces a surface body, not an offset of solid faces");
            if (operation == 20485) throw new InvalidOperationException("Thicken: new-body output needs the surface_bodies thicken kind with a replayed source surface; not mapped");
            if (direction == 20995) throw new InvalidOperationException("Thicken: symmetric (kSymmetricExtentDirection) is not an exact solid.offset_face");
            if (direction != 20993 && direction != 20994) throw new InvalidOperationException("Thicken: direction value " + direction + " is not 20993 (positive) or 20994 (negative)");
            if (automaticFaceChain) throw new InvalidOperationException("Thicken: AutomaticFaceChain=true adds faces beyond the listed ones");
            if (automaticBlending) throw new InvalidOperationException("Thicken: AutomaticBlending=true blends beyond a plain face offset");
            if (!(distanceMm > 0) || Double.IsInfinity(distanceMm)) throw new InvalidOperationException("Thicken: distance must be finite and positive");
            if (facePoints == null || facePoints.Count == 0) throw new InvalidOperationException("Thicken: no input faces read");
            double signed;
            if (operation == 20481 && direction == 20993) signed = distanceMm;
            else if (operation == 20482 && direction == 20994) signed = -distanceMm;
            else throw new InvalidOperationException("Thicken: operation " + operation + " with direction " + direction +
                " is not a plain face offset (join+positive and cut+negative are mapped)");
            return new JObj().Add("id", id).Add("name", name).Add("kind", "offset_faces")
                .Add("suppressed", suppressed).Add("distance_mm", signed).Add("faces", facePoints);
        }

        private const double WallTolerance = 1e-5; // cm
        private const double AngleTolerance = 1e-8;

        /// <summary>
        /// Check the finished walls of a rib against what SolidCraft builds: always centered on the curves, or on
        /// the sketch's plane when the rib grows in it. Draft is read from the walls, at the sketch's plane, so it
        /// makes no difference whether Inventor held the thickness at the sketch or at the root.
        /// </summary>
        public static RibShape RibWalls(bool normalToSketch, double thickness, double[] sketchPoint, double[] sketchNormal,
            IList<PathCurve> curves, IList<FaceRecord> faces)
        {
            double[] k = Geo.Normalize(sketchNormal);
            var shape = new RibShape { Thickness = thickness };
            var walls = new HashSet<FaceRecord>();
            if (!normalToSketch)
                foreach (int side in new[] { 1, -1 })
                {
                    FaceRecord wall = null;
                    foreach (FaceRecord face in faces)
                        if (face.Kind == "plane" && Math.Abs(Geo.Dot(face.Direction, k) - side) <= AngleTolerance
                            && Math.Abs(side * Height(face.Point, sketchPoint, k) - thickness / 2) <= WallTolerance) wall = face;
                    if (wall == null) throw new InvalidOperationException("RibFeature: the finished walls aren't half the Thickness on each side of the sketch (ThicknessDirection); SolidCraft always centers a rib");
                    walls.Add(wall);
                }
            else
            {
                double half = Double.NaN, lean = Double.NaN;
                foreach (PathCurve curve in curves)
                    foreach (int side in new[] { 1, -1 })
                    {
                        double[] found = RibWall(curve, side, thickness, k, faces, walls);
                        if (Double.IsNaN(half)) { half = found[0]; lean = found[1]; }
                        if (Math.Abs(found[0] - half) > WallTolerance || Math.Abs(found[1] - lean) > AngleTolerance)
                            throw new InvalidOperationException("RibFeature: the finished walls aren't the same distance from the curves on both sides (ThicknessDirection); SolidCraft always centers a rib");
                    }
                if (Math.Abs(lean) > AngleTolerance)
                {
                    shape.Thickness = 2 * half;
                    shape.DraftDegrees = Units.RadToDeg(Math.Asin(Math.Abs(lean)));
                    shape.Pull = lean > 0 ? k : Geo.Negate(k);
                }
            }
            foreach (FaceRecord face in faces)
            {
                if (walls.Contains(face)) continue;
                double across = face.Direction == null ? 0.5 : Math.Abs(Geo.Dot(Geo.Normalize(face.Direction), k));
                bool plain = face.Kind == "plane" && (across <= AngleTolerance || Math.Abs(across - 1) <= AngleTolerance);
                // In the sketch's plane, the edge of the rib along an arc is a cylinder.
                if (face.Kind == "cylinder" && !normalToSketch) plain = OnArc(face, curves, k);
                if (!plain) throw new InvalidOperationException("RibFeature: the rib has a " + face.Kind +
                    " face beside its walls, such as a boss or an end with draft; that has no exact mapping");
            }
            return shape;
        }

        private static double Height(double[] point, double[] origin, double[] direction)
        {
            return Geo.Dot(new[] { point[0] - origin[0], point[1] - origin[1], point[2] - origin[2] }, direction);
        }

        // How far the wall on one side of a curve is from it at the sketch, and its outward normal's share along
        // the sketch's normal: the sine of the draft.
        private static double[] RibWall(PathCurve curve, int side, double thickness, double[] k, IList<FaceRecord> faces,
            HashSet<FaceRecord> walls)
        {
            if (curve.Straight)
            {
                double[] u = Geo.Normalize(new[] { curve.End[0] - curve.Start[0], curve.End[1] - curve.Start[1], curve.End[2] - curve.Start[2] });
                double[] v = Geo.Cross(k, u);
                if (side < 0) v = Geo.Negate(v);
                foreach (FaceRecord face in faces)
                {
                    if (face.Kind != "plane" || Math.Abs(Geo.Dot(face.Direction, u)) > AngleTolerance) continue;
                    double facing = Geo.Dot(face.Direction, v);
                    if (!(facing > 0.5)) continue;
                    double away = Height(face.Point, curve.Start, face.Direction) / facing;
                    double lean = Geo.Dot(face.Direction, k);
                    // Without draft only the stated thickness will do; another rib's wall may run beside it.
                    if (!(away > 0) || (Math.Abs(lean) <= AngleTolerance && Math.Abs(away - thickness / 2) > WallTolerance)) continue;
                    walls.Add(face);
                    return new[] { away, lean };
                }
            }
            else
                foreach (FaceRecord face in faces)
                    if (face.Kind == "cylinder" && OnArc(face, new[] { curve }, k)
                        && Math.Abs(face.Radius - curve.Radius - side * thickness / 2) <= WallTolerance)
                    {
                        walls.Add(face);
                        return new[] { thickness / 2, 0 };
                    }
            throw new InvalidOperationException("RibFeature: no finished wall lies half the Thickness beside each curve (ThicknessDirection, or draft along an arc); SolidCraft always centers a rib");
        }

        // A cylinder around the middle of one of the arcs, square to the sketch.
        private static bool OnArc(FaceRecord cylinder, IList<PathCurve> curves, double[] k)
        {
            double[] axis = Geo.Normalize(cylinder.Direction);
            if (Math.Abs(Math.Abs(Geo.Dot(axis, k)) - 1) > AngleTolerance) return false;
            foreach (PathCurve curve in curves)
            {
                if (curve.Straight) continue;
                double[] off = Geo.Cross(new[] { cylinder.Point[0] - curve.Center[0], cylinder.Point[1] - curve.Center[1],
                    cylinder.Point[2] - curve.Center[2] }, k);
                if (Math.Sqrt(Geo.Dot(off, off)) <= WallTolerance) return true;
            }
            return false;
        }

        /// <summary>
        /// A rib of one connected path, or a web of single curves with a wall for each. SolidCraft's thickness is
        /// centered, so neither of its growth options (symmetric, flip) has anything to do with ThicknessDirection.
        /// </summary>
        public static JObj Rib(string id, string name, bool suppressed, string sketch, IList<string> curves, bool separateWalls,
            RibShape shape, double? depthCm, bool normalToSketch, bool extend)
        {
            if (extend && normalToSketch)
                throw new InvalidOperationException("RibFeature: ExtendProfile with a rib square to the sketch has no equal: SolidCraft extends only a rib in the sketch's plane");
            JObj item = LoftWallCompatibility.Wall(id, name, suppressed, separateWalls, sketch, curves, shape.Thickness, depthCm,
                normalToSketch, extend, false, false);
            if (shape.Pull != null)
                item.Add("draft_deg", shape.DraftDegrees).Add("pull", Units.Vector3(shape.Pull[0], shape.Pull[1], shape.Pull[2]));
            return item;
        }

        // First readable member among candidates, Definition first then the feature itself. The
        // refusal lists every name tried, so a failed probe on a new release shows which to add.
        public static object FirstInput(object feature, string concept, string[] members, out string used)
        {
            var failures = new System.Collections.Generic.List<string>();
            foreach (string member in members)
            {
                string m = member;
                object value = EdgeCompatibility.Attempt<object>(concept + " via " + m, delegate {
                    try { return EdgeCompatibility.Property(EdgeCompatibility.Property(feature, "Definition"), m); }
                    catch (Exception) { return EdgeCompatibility.Property(feature, m); } }, failures);
                if (value != null) { used = m; return value; }
            }
            throw new InvalidOperationException(concept + " could not be read; names tried: " + String.Join("; ", failures.ToArray()));
        }

        // Split mode from whatever the release exposes: a bool (SplitBody), an enum name or an int.
        // Inventor 2016 SplitTypeEnum: kTrimSolid and kSplitPart are the SAME value
        // (32769), so an enum name cannot tell a trim (one side kept) from a split
        // part. Decide on the number first, and treat the shared value as a trim:
        // only kSplitBody (32771) is known to keep both sides.
        public static string SplitMode(object value, Func<object, string> enumName)
        {
            if (value is bool) return (bool)value ? "body" : "other";
            if (value is Enum || value is int || value is long || value is short || value is uint)
            {
                long number = Convert.ToInt64(value, System.Globalization.CultureInfo.InvariantCulture);
                if (number == 32769) return "trim";
                if (number == 32770) return "face";
                if (number == 32771) return "body";
                return "other:" + number;
            }
            string text = null;
            try { text = enumName == null ? null : enumName(value); } catch (Exception) { }
            if (text == null) text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
            if (text.IndexOf("Trim", StringComparison.OrdinalIgnoreCase) >= 0) return "trim";
            if (text.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0) return "face";
            if (text.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
                text.IndexOf("Part", StringComparison.OrdinalIgnoreCase) >= 0) return "body";
            return "other:" + text;
        }

        // The split's own contribution: a split-body feature turns one solid into
        // exactly two. A trim (one side removed) leaves the count unchanged, and any
        // other change means the replay would not reproduce the source bodies.
        public static void CheckSplitBodies(int solidsBefore, int solidsAfter)
        {
            if (solidsBefore != 1)
                throw new InvalidOperationException("Split: " + solidsBefore + " solid bodies precede the split; the replay body identity is not established");
            if (solidsAfter != 2)
                throw new InvalidOperationException("Split: the feature turned " + solidsBefore + " solid into " + solidsAfter + " (split-body keeps both sides: expected 2); skipped as an unverified trim");
        }

        // A bounding box wholly in one half-space proves which split piece survives.
        public static string TrimSide(double[] origin, double[] normal, double[] low, double[] high)
        {
            double min = 0, max = 0, norm = 0;
            for (int i = 0; i < 3; i++)
            {
                norm += normal[i] * normal[i];
                double a = (low[i] - origin[i]) * normal[i];
                double b = (high[i] - origin[i]) * normal[i];
                min += Math.Min(a, b); max += Math.Max(a, b);
            }
            if (Double.IsNaN(min) || Double.IsNaN(max) || Double.IsInfinity(min) || Double.IsInfinity(max) || !(norm > 1e-12))
                throw new InvalidOperationException("Split_trim: invalid retained body bounds or plane");
            double tolerance = 1e-7 * Math.Sqrt(norm);
            if (min >= -tolerance && max > tolerance) return "positive";
            if (max <= tolerance && min < -tolerance) return "negative";
            throw new InvalidOperationException("Split_trim: retained side cannot be proven from body bounds");
        }

        public static JObj SplitBody(string id, string name, bool suppressed, string mode, string replayBody,
            double[] originMm, double[] normal)
        {
            if (mode == "trim") throw new InvalidOperationException("Split: trim (TrimSolid keeps one side) has no shared split kind; solid.split_body keeps both");
            if (mode == "face") throw new InvalidOperationException("Split: a face split is built with SplitFace (solid.split_face), not SplitBody");
            if (mode != "body") throw new InvalidOperationException("Split: mode " + mode + " is not split-part");
            if (String.IsNullOrEmpty(replayBody)) throw new InvalidOperationException("Split: source-to-replay body identity is not established (more than one solid body)");
            if (originMm == null || originMm.Length != 3 || normal == null || normal.Length != 3)
                throw new InvalidOperationException("Split: plane origin and normal are required");
            double n2 = normal[0] * normal[0] + normal[1] * normal[1] + normal[2] * normal[2];
            if (!(n2 > 1e-12)) throw new InvalidOperationException("Split: degenerate plane normal");
            return new JObj().Add("id", id).Add("name", name).Add("kind", "split")
                .Add("suppressed", suppressed).Add("body", replayBody)
                .Add("plane", new JObj().Add("origin", new JArr(originMm[0], originMm[1], originMm[2]))
                    .Add("normal", new JArr(normal[0], normal[1], normal[2])));
        }

        /// <summary>A face split: a point on each face to split and the splitting tool (a plane or a sketch) (solid.split_face).</summary>
        public static JObj SplitFace(string id, string name, bool suppressed, string replayBody, JArr facePointsMm,
            double[] originMm, double[] normal, string sketchId)
        {
            if (String.IsNullOrEmpty(replayBody)) throw new InvalidOperationException("Split: source-to-replay body identity is not established (more than one solid body)");
            if (facePointsMm == null || facePointsMm.Count == 0) throw new InvalidOperationException("Split: no faces to split were read");
            JObj item = new JObj().Add("id", id).Add("name", name).Add("kind", "split_face")
                .Add("suppressed", suppressed).Add("body", replayBody).Add("faces", facePointsMm);
            if (sketchId != null)
            {
                if (originMm != null || normal != null) throw new InvalidOperationException("Split: a face split takes one tool (a plane or a sketch)");
                return item.Add("sketch", sketchId);
            }
            if (originMm == null || originMm.Length != 3 || normal == null || normal.Length != 3)
                throw new InvalidOperationException("Split: plane origin and normal are required");
            foreach (double v in new[] { originMm[0], originMm[1], originMm[2], normal[0], normal[1], normal[2] })
                if (Double.IsNaN(v) || Double.IsInfinity(v)) throw new InvalidOperationException("Split: plane is not finite");
            double n2 = normal[0] * normal[0] + normal[1] * normal[1] + normal[2] * normal[2];
            if (!(n2 > 1e-12)) throw new InvalidOperationException("Split: degenerate plane normal");
            return item.Add("plane", new JObj().Add("origin", new JArr(originMm[0], originMm[1], originMm[2]))
                .Add("normal", new JArr(normal[0], normal[1], normal[2])));
        }

        /// <summary>The name of a splitting tool SolidCraft cannot take (anything but a work plane or a planar sketch).</summary>
        public static string SplitFaceToolRefusal(string toolType)
        {
            return "Split: face split tool " + toolType + " is not mapped exactly (only a work plane or a planar sketch is)";
        }

        public static object ShellInputFaces(object definition)
        {
            object faces = EdgeCompatibility.Property(definition, "InputFaces");
            if (faces == null) throw new InvalidOperationException("Shell: InputFaces is null");
            return faces;
        }
    }

    /// <summary>
    /// What a step did to the faces of the solids, told from the faces before and after it. Drafts, moved, replaced,
    /// and deleted faces are read this way: Inventor's own inputs name faces that are gone and conventions that
    /// aren't stated, while the surfaces themselves leave nothing open. A change that isn't fully explained is refused.
    /// </summary>
    public static class FaceChanges
    {
        private const double Length = 1e-5;  // cm
        private const double Turn = 1e-7;    // of unit vectors

        /// <summary>One surface and all the faces on it.</summary>
        private sealed class Surface
        {
            public FaceRecord First;
            public List<FaceRecord> Faces = new List<FaceRecord>();
        }

        private static double[] Less(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
        private static double Size(double[] v) { return Math.Sqrt(Geo.Dot(v, v)); }

        // Where a plane lies along its own normal.
        private static double Reach(FaceRecord plane) { return Geo.Dot(plane.Point, plane.Direction); }

        private static bool SameLine(FaceRecord a, FaceRecord b)
        {
            return Size(Geo.Cross(a.Direction, b.Direction)) <= Turn && Size(Geo.Cross(Less(b.Point, a.Point), a.Direction)) <= Length;
        }

        /// <summary>Whether two faces lie on the same surface. For one without an exact surface, whether its corners are the same.</summary>
        public static bool Same(FaceRecord a, FaceRecord b)
        {
            if (a.Kind != b.Kind) return false;
            switch (a.Kind)
            {
                case "plane":
                    return Size(Less(a.Direction, b.Direction)) <= Turn && Math.Abs(Geo.Dot(Less(b.Point, a.Point), a.Direction)) <= Length;
                case "cylinder":
                    return SameLine(a, b) && Math.Abs(a.Radius - b.Radius) <= Length;
                case "cone":
                    double apart = Math.Abs(Geo.Dot(Less(b.Point, a.Point), a.Direction)) * Math.Tan(Math.Abs(a.Second));
                    return SameLine(a, b) && Math.Abs(a.Second - b.Second) <= Turn && Math.Abs(Math.Abs(a.Radius - b.Radius) - apart) <= Length;
                case "sphere":
                    return Size(Less(a.Point, b.Point)) <= Length && Math.Abs(a.Radius - b.Radius) <= Length;
                case "torus":
                    return Size(Less(a.Point, b.Point)) <= Length && Size(Geo.Cross(a.Direction, b.Direction)) <= Turn
                        && Math.Abs(a.Radius - b.Radius) <= Length && Math.Abs(a.Second - b.Second) <= Length;
                default:
                    if (a.Corners.Count == 0 || a.Corners.Count != b.Corners.Count) return false;
                    foreach (double[] corner in a.Corners)
                    {
                        bool found = false;
                        foreach (double[] other in b.Corners) found |= Geo.Close(corner, other, Length);
                        if (!found) return false;
                    }
                    return true;
            }
        }

        // The surfaces of some faces that none of the others lie on.
        private static List<Surface> Only(IList<FaceRecord> faces, IList<FaceRecord> others)
        {
            var found = new List<Surface>();
            foreach (FaceRecord face in faces)
            {
                bool kept = false;
                foreach (FaceRecord other in others) if (Same(face, other)) { kept = true; break; }
                if (kept) continue;
                Surface surface = null;
                foreach (Surface one in found) if (Same(one.First, face)) { surface = one; break; }
                if (surface == null) found.Add(surface = new Surface { First = face });
                surface.Faces.Add(face);
            }
            return found;
        }

        private static JArr Points(IEnumerable<Surface> surfaces)
        {
            var points = new JArr();
            foreach (Surface surface in surfaces)
                foreach (FaceRecord face in surface.Faces) points.Add(Units.Point3Mm(face.On[0], face.On[1], face.On[2]));
            return points;
        }

        // The body the changed faces are on, by the name an exported step gave it, or null for the only body of the part.
        private static string BodyOf(string what, IList<Surface> changed, SolidState before, SolidState after, ICollection<string> named)
        {
            if (!new HashSet<string>(before.Bodies).SetEquals(after.Bodies))
                throw new InvalidOperationException(what + ": the step makes or removes a solid; which one is not established");
            string body = null;
            foreach (Surface surface in changed)
                foreach (FaceRecord face in surface.Faces)
                {
                    if (body != null && face.Body != body) throw new InvalidOperationException(what + ": faces of several bodies change");
                    body = face.Body;
                }
            if (named.Contains(body)) return body;
            if (before.Bodies.Count != 1)
                throw new InvalidOperationException(what + ": body " + body + " has no established replay body name, and the part has " + before.Bodies.Count + " solids");
            return null;
        }

        private static void RequirePlanes(string what, IList<Surface> surfaces)
        {
            foreach (Surface surface in surfaces)
                if (surface.First.Kind != "plane")
                    throw new InvalidOperationException(what + ": a " + (surface.First.Kind == "other" ? "face without an exact plane, cylinder, cone, sphere, or torus" : surface.First.Kind)
                        + " changes; only flat faces have an exact mapping here");
        }

        /// <summary>
        /// A draft of flat walls that stood square to the neutral plane. Exactly one neutral plane, pull direction, and
        /// angle has to turn every wall that is gone into one that is new. Drafts to both sides of a parting line
        /// split the walls, which changes the number of faces.
        /// </summary>
        public static JObj Draft(string id, string name, bool suppressed, SolidState before, SolidState after, ICollection<string> named)
        {
            const string what = "FaceDraftFeature";
            List<Surface> gone = Only(before.Faces, after.Faces), made = Only(after.Faces, before.Faces);
            if (gone.Count == 0) throw new InvalidOperationException(what + ": no face of the part changes");
            RequirePlanes(what, gone);
            RequirePlanes(what, made);
            if (gone.Count != made.Count || before.Faces.Count != after.Faces.Count)
                throw new InvalidOperationException(what + ": the draft splits or merges faces, as one with a parting line or both sides does; SolidCraft's parting draft takes all walls, so there is no exact mapping");
            FaceRecord first = gone[0].First;
            double[] pull = null;
            double angle = 0, height = 0;
            foreach (Surface turned in made)
            {
                double cos = Geo.Dot(first.Direction, turned.First.Direction);
                double[] k = Less(turned.First.Direction, new[] { cos * first.Direction[0], cos * first.Direction[1], cos * first.Direction[2] });
                double sin = Size(k);
                if (cos < 0.7 || sin <= Turn) continue;
                k = new[] { k[0] / sin, k[1] / sin, k[2] / sin };
                double at = (Reach(turned.First) - cos * Reach(first)) / sin;
                if (!Explains(gone, made, k, cos, sin, at)) continue;
                if (pull != null) throw new InvalidOperationException(what + ": more than one draft explains the finished walls");
                pull = k; angle = Math.Atan2(sin, cos); height = at;
            }
            if (pull == null)
                throw new InvalidOperationException(what + ": no single neutral plane, pull direction, and angle explains the finished walls (walls that already leaned are not mapped)");
            var parameters = new JObj().Add("name", name).Add("faces", Points(gone)).Add("angle", Units.RadToDeg(angle))
                .Add("neutral", new JObj().Add("origin", Units.Point3Mm(height * pull[0], height * pull[1], height * pull[2]))
                    .Add("normal", Units.Vector3(pull[0], pull[1], pull[2])))
                .Add("pull", Units.Vector3(pull[0], pull[1], pull[2]));
            string body = BodyOf(what, gone, before, after, named);
            if (body != null) parameters.Add("body", body);
            return new JObj().Add("id", id).Add("name", name).Add("kind", "draft").Add("suppressed", suppressed).Add("parameters", parameters);
        }

        // Whether turning each wall by one angle about its line on the plane at this height gives the new walls, one each.
        private static bool Explains(IList<Surface> gone, IList<Surface> made, double[] pull, double cos, double sin, double height)
        {
            var used = new HashSet<Surface>();
            foreach (Surface wall in gone)
            {
                double[] n = wall.First.Direction;
                if (Math.Abs(Geo.Dot(n, pull)) > Turn) return false;
                double[] leaning = { cos * n[0] + sin * pull[0], cos * n[1] + sin * pull[1], cos * n[2] + sin * pull[2] };
                double reach = cos * Reach(wall.First) + sin * height;
                Surface match = null;
                foreach (Surface other in made)
                    if (!used.Contains(other) && Size(Less(other.First.Direction, leaning)) <= Turn && Math.Abs(Reach(other.First) - reach) <= Length) match = other;
                if (match == null) return false;
                used.Add(match);
            }
            return true;
        }

        // How far a plane went along its own normal.
        private static double Shift(FaceRecord old, FaceRecord now) { return Reach(now) - Reach(old); }

        private static JObj Offset(string id, string name, bool suppressed, double shift, JArr points, string body)
        {
            JObj item = new JObj().Add("id", id).Add("name", name).Add("kind", "offset_faces").Add("suppressed", suppressed)
                .Add("distance_mm", Units.CmToMm(shift)).Add("faces", points);
            return body == null ? item : item.Add("body", body);
        }

        /// <summary>
        /// Faces moved, turned, resized, or replaced (MoveFaceFeature, ReplaceFaceFeature, DirectEditFeature), told from
        /// the solids before and after. The faces around them have to stay on their surfaces. Flat faces that stay
        /// parallel are offset, one step for each distance; a single flat face may tilt; a single round face may
        /// change its radius or shift sideways.
        /// </summary>
        public static List<JObj> Moved(string what, bool replace, string name, bool suppressed, SolidState before, SolidState after,
            ICollection<string> named, Func<string> nextId)
        {
            List<Surface> gone = Only(before.Faces, after.Faces), made = Only(after.Faces, before.Faces);
            if (gone.Count == 0) throw new InvalidOperationException(what + ": no face of the part changes");
            if (made.Count == 0) throw new InvalidOperationException(what + ": the changed faces end on surfaces the part already had, or are gone; where each went is not established");
            if (!replace && before.Faces.Count != after.Faces.Count)
                throw new InvalidOperationException(what + ": the number of faces changes from " + before.Faces.Count + " to " + after.Faces.Count);
            var kept = new List<FaceRecord>();
            foreach (FaceRecord face in before.Faces)
                foreach (FaceRecord now in after.Faces) if (Same(face, now)) { kept.Add(face); break; }
            string body = BodyOf(what, gone, before, after, named);
            if (gone.Count == 1 && made.Count == 1 && gone[0].First.Kind == "cylinder" && made[0].First.Kind == "cylinder")
                return new List<JObj> { Round(what, name, suppressed, gone[0], made[0].First, kept, after.Volume > before.Volume, body, nextId) };
            RequirePlanes(what, gone);
            RequirePlanes(what, made);
            if (gone.Count == 1 && made.Count == 1 && Size(Less(gone[0].First.Direction, made[0].First.Direction)) > Turn)
                return new List<JObj> { Tilted(what, name, suppressed, gone[0], made[0].First, body, nextId) };

            // Which plane went where: planes that look the same way keep their order, and go by the same distance.
            var target = new Dictionary<Surface, Surface>();
            foreach (Surface wall in gone)
            {
                List<Surface> from = Alike(wall, gone), to = Alike(wall, made);
                if (replace && to.Count == 1) { target[wall] = to[0]; continue; }
                if (from.Count != to.Count)
                    throw new InvalidOperationException(what + ": " + from.Count + " flat faces that look the same way become " + to.Count + "; flat faces that turn together have no exact mapping");
                double shift = Shift(from[0].First, to[0].First);
                for (int i = 0; i < from.Count; i++)
                    if (Math.Abs(Shift(from[i].First, to[i].First) - shift) > Length
                        || (i > 0 && Math.Abs(shift) >= Reach(from[i].First) - Reach(from[i - 1].First)))
                        throw new InvalidOperationException(what + ": which of the " + from.Count + " flat faces that look the same way went where is not established");
                target[wall] = to[from.IndexOf(wall)];
            }
            foreach (Surface wall in gone)
            {
                double low = Math.Min(Reach(wall.First), Reach(target[wall].First)), high = Math.Max(Reach(wall.First), Reach(target[wall].First));
                foreach (FaceRecord face in kept)
                    if (face.Kind == "plane" && Size(Less(face.Direction, wall.First.Direction)) <= Turn && Reach(face) > low && Reach(face) < high)
                        throw new InvalidOperationException(what + ": a flat face passes another that looks the same way; which went where is not established");
            }

            var groups = new List<KeyValuePair<double, List<Surface>>>();
            foreach (Surface wall in gone)
            {
                double shift = Shift(wall.First, target[wall].First);
                List<Surface> group = null;
                foreach (KeyValuePair<double, List<Surface>> one in groups) if (Math.Abs(one.Key - shift) <= Length) { group = one.Value; break; }
                if (group == null) groups.Add(new KeyValuePair<double, List<Surface>>(shift, group = new List<Surface>()));
                group.Add(wall);
            }
            var steps = new List<JObj>();
            foreach (KeyValuePair<double, List<Surface>> group in groups)
            {
                JArr points = Points(group.Value);
                if (steps.Count > 0)
                {
                    // Earlier steps have changed the outline of these faces: take points that are on them either way.
                    points = new JArr();
                    foreach (Surface wall in group.Value)
                    {
                        if (wall.Faces.Count != 1 || (!replace && target[wall].Faces.Count != 1))
                            throw new InvalidOperationException(what + ": several faces of one plane move while others move by another distance");
                        double[] at = OnBoth(wall.First, replace ? wall.First : target[wall].First, replace ? 0 : group.Key);
                        if (at == null) throw new InvalidOperationException(what + ": a face has no point that stays on it while the other faces move");
                        points.Add(Units.Point3Mm(at[0], at[1], at[2]));
                    }
                }
                steps.Add(Offset(nextId(), steps.Count == 0 ? name : name + " " + (steps.Count + 1), suppressed, group.Key, points, body));
            }
            return steps;
        }

        // The planes that look the same way as this one, from the back to the front.
        private static List<Surface> Alike(Surface wall, IList<Surface> all)
        {
            var found = new List<Surface>();
            foreach (Surface other in all)
                if (Size(Less(other.First.Direction, wall.First.Direction)) <= Turn) found.Add(other);
            found.Sort(delegate(Surface a, Surface b) { return Reach(a.First).CompareTo(Reach(b.First)); });
            return found;
        }

        private static JObj Tilted(string what, string name, bool suppressed, Surface old, FaceRecord now, string body, Func<string> nextId)
        {
            double[] n = old.First.Direction, m = now.Direction, axis = Geo.Cross(n, m);
            double sin = Size(axis), cos = Geo.Dot(n, m);
            if (old.Faces.Count != 1) throw new InvalidOperationException(what + ": " + old.Faces.Count + " faces of one plane tilt; only one has an exact mapping");
            if (cos <= 0 || sin <= Turn) throw new InvalidOperationException(what + ": a flat face turns by 90 degrees or more");
            axis = new[] { axis[0] / sin, axis[1] / sin, axis[2] / sin };
            // The point of both planes that is nearest to the origin: a n + b m with the right reach along each.
            double a = (Reach(old.First) - cos * Reach(now)) / (sin * sin), b = (Reach(now) - cos * Reach(old.First)) / (sin * sin);
            JObj item = new JObj().Add("id", nextId()).Add("name", name).Add("kind", "move_face").Add("suppressed", suppressed)
                .Add("face", Units.Point3Mm(old.First.On[0], old.First.On[1], old.First.On[2]));
            if (body != null) item.Add("body", body);
            return item.Add("axis", Units.Vector3(axis[0], axis[1], axis[2]))
                .Add("origin", Units.Point3Mm(a * n[0] + b * m[0], a * n[1] + b * m[1], a * n[2] + b * m[2]))
                .Add("angle_deg", Units.RadToDeg(Math.Atan2(sin, cos)));
        }

        private static JObj Round(string what, string name, bool suppressed, Surface old, FaceRecord now, IList<FaceRecord> kept,
            bool grows, string body, Func<string> nextId)
        {
            FaceRecord first = old.First;
            double change = Math.Abs(now.Radius - first.Radius);
            // Outward is away from the material: a pin that gets thicker and a hole that gets smaller both add some.
            if (SameLine(first, now)) return Offset(nextId(), name, suppressed, grows ? change : -change, Points(new[] { old }), body);
            if (change > Length || Size(Geo.Cross(first.Direction, now.Direction)) > Turn)
                throw new InvalidOperationException(what + ": a round face tilts, or shifts and changes its radius");
            if (old.Faces.Count != 1) throw new InvalidOperationException(what + ": " + old.Faces.Count + " faces of one cylinder shift; only one has an exact mapping");
            double[] d = Less(now.Point, first.Point);
            double along = Geo.Dot(d, first.Direction);
            d = new[] { d[0] - along * first.Direction[0], d[1] - along * first.Direction[1], d[2] - along * first.Direction[2] };
            foreach (FaceRecord face in kept)
            {
                if (face.Kind != "cylinder" || Math.Abs(face.Radius - first.Radius) > Length || Size(Geo.Cross(face.Direction, first.Direction)) > Turn) continue;
                double[] w = Less(face.Point, first.Point);
                double up = Geo.Dot(w, first.Direction), part = Geo.Dot(w, d) / Geo.Dot(d, d);
                w = new[] { w[0] - up * first.Direction[0] - part * d[0], w[1] - up * first.Direction[1] - part * d[1], w[2] - up * first.Direction[2] - part * d[2] };
                if (Size(w) <= Length && part > 0 && part < 1)
                    throw new InvalidOperationException(what + ": a round face passes another like it; which went where is not established");
            }
            JObj item = new JObj().Add("id", nextId()).Add("name", name).Add("kind", "move_face").Add("suppressed", suppressed)
                .Add("face", Units.Point3Mm(first.On[0], first.On[1], first.On[2]));
            if (body != null) item.Add("body", body);
            return item.Add("translate", Units.Point3Mm(d[0], d[1], d[2]));
        }

        // A point of a flat face that is inside its old outline and inside its new one (moved back onto the old plane).
        private static double[] OnBoth(FaceRecord old, FaceRecord now, double shift)
        {
            double[] n = old.Direction;
            var back = new List<double[]>();
            foreach (double[] corner in now.Corners) back.Add(new[] { corner[0] - shift * n[0], corner[1] - shift * n[1], corner[2] - shift * n[2] });
            if (old.Corners.Count < 3 || back.Count < 3) return null;
            double[] a = Mean(old.Corners), b = Mean(back);
            foreach (double[] at in new[] { old.On, a, b, Mean(new List<double[]> { a, b }) })
                if (Holds(old.Corners, n, at) && Holds(back, n, at)) return at;
            return null;
        }

        private static double[] Mean(IList<double[]> points)
        {
            var sum = new double[3];
            foreach (double[] point in points) for (int i = 0; i < 3; i++) sum[i] += point[i] / points.Count;
            return sum;
        }

        // Whether a point is inside the convex outline through these corners. False for any other outline.
        private static bool Holds(IList<double[]> corners, double[] n, double[] at)
        {
            double[] middle = Mean(corners), x = Less(corners[0], middle), y = Geo.Cross(n, x);
            var ring = new List<double[]>(corners);
            ring.Sort(delegate(double[] p, double[] q) {
                double[] u = Less(p, middle), v = Less(q, middle);
                return Math.Atan2(Geo.Dot(u, y), Geo.Dot(u, x)).CompareTo(Math.Atan2(Geo.Dot(v, y), Geo.Dot(v, x))); });
            for (int i = 0; i < ring.Count; i++)
            {
                double[] from = ring[i], to = ring[(i + 1) % ring.Count], next = ring[(i + 2) % ring.Count];
                double[] side = Less(to, from);
                if (Geo.Dot(Geo.Cross(side, Less(next, from)), n) < -Length * Size(side)) return false;
                if (Geo.Dot(Geo.Cross(side, Less(at, from)), n) <= Length * Size(side)) return false;
            }
            return true;
        }

        /// <summary>
        /// Faces deleted with the gap healed (DeleteFaceFeature): the faces around them close it, so no surface is new
        /// and none that stays gets smaller.
        /// </summary>
        public static JObj Deleted(string what, string id, string name, bool suppressed, SolidState before, SolidState after, ICollection<string> named)
        {
            List<Surface> gone = Only(before.Faces, after.Faces), made = Only(after.Faces, before.Faces);
            if (gone.Count == 0) throw new InvalidOperationException(what + ": no face of the part is gone");
            string body = BodyOf(what, gone, before, after, named);
            if (made.Count > 0) throw new InvalidOperationException(what + ": the gap is closed by a new surface; only healing by the faces around it has an exact mapping");
            foreach (FaceRecord face in before.Faces)
            {
                double old = 0, now = 0;
                foreach (FaceRecord other in before.Faces) if (other.Body == face.Body && Same(face, other)) old += other.Area;
                foreach (FaceRecord other in after.Faces) if (other.Body == face.Body && Same(face, other)) now += other.Area;
                if (now > 0 && now < old * (1 - 1e-6))
                    throw new InvalidOperationException(what + ": only some of the faces on one surface are deleted; which ones is not established");
            }
            JObj item = new JObj().Add("id", id).Add("name", name).Add("kind", "delete_faces").Add("suppressed", suppressed)
                .Add("faces", Points(gone)).Add("heal", true);
            return body == null ? item : item.Add("body", body);
        }
    }
}
