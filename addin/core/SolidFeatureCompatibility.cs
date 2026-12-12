using System;

namespace Dutchman.Export
{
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
            int faceSetCount, JArr removedFacePoints)
        {
            // A per-face thickness override must never be flattened to the nominal wall.
            if (faceSetCount != 0)
                throw new InvalidOperationException("Shell: " + faceSetCount + " unique face thickness set(s) (ShellDefinition.FaceSetItem 1.." + faceSetCount +
                    "); SolidCraft solid.shell has no per-face thickness (0.60.2 ignores it), so there is no exact equivalent");
            if (!(thicknessMm > 0) || Double.IsInfinity(thicknessMm))
                throw new InvalidOperationException("Shell: thickness must be finite and positive");
            string mapped = ShellDirection(direction);
            if (removedFacePoints == null) throw new InvalidOperationException("Shell: InputFaces is null");
            return new JObj().Add("id", id).Add("name", name).Add("kind", "shell")
                .Add("suppressed", suppressed).Add("thickness_mm", thicknessMm)
                .Add("direction", mapped).Add("faces", removedFacePoints);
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

        // Result faces and their owning SurfaceBody cannot identify the consumed
        // subset. Keep this check before rollback and before reading face points.
        public static void RequireAllSplitFaces(bool splitAll)
        {
            if (!splitAll)
                throw new InvalidOperationException("Split: selected-face split input FacesOrBody is not exposed by Inventor 2016");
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
}
