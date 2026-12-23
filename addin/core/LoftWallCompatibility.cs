using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>Inventor loft / rib / web / emboss serialization and conservative option checks.</summary>
    public static class LoftWallCompatibility
    {
        /// <summary>First readable, non-null value of the candidate names (each also tried under Definition).</summary>
        public static object Read(string feature, object source, Func<object, string, object> member, params string[] names)
        {
            List<string> tried = new List<string>();
            foreach (string name in names)
            {
                foreach (string path in new[] { name, "Definition." + name })
                {
                    tried.Add(path);
                    try
                    {
                        object value = source;
                        foreach (string part in path.Split('.')) value = member(value, part);
                        if (value != null) return value;
                    }
                    catch (Exception) { }
                }
            }
            throw new InvalidOperationException(feature + ": could not read " + String.Join(" | ", tried.ToArray()));
        }

        /// <summary>Like Read, but a missing optional input is null, not a refusal (the property may legitimately be absent).</summary>
        public static object Optional(object source, Func<object, string, object> member, params string[] names)
        {
            foreach (string name in names)
            {
                foreach (string path in new[] { name, "Definition." + name })
                {
                    try
                    {
                        object value = source;
                        foreach (string part in path.Split('.')) value = member(value, part);
                        if (value != null) return value;
                    }
                    catch (Exception) { }
                }
            }
            return null;
        }

        /// <summary>A section or rail end condition other than free (no tangency, direction or weight) has no exact mapping.</summary>
        public static void RequireFreeCondition(string feature, string what, string enumName)
        {
            string n = (enumName ?? "").ToLowerInvariant();
            if (n == "kfreeloftcondition" || n == "kfreecondition") return;
            throw new InvalidOperationException(feature + ": " + what + " end condition " + enumName
                + " (tangent/smooth/direction/weight) has no exact mapping");
        }

        // Values and property names verified against the Inventor 2016 interop member list.
        // Keep this check independent of COM so option loss can be regression tested.
        public static void RegularLoftOptions(string type, string first, string last, bool closed,
            object mapPointCurves, object centerline)
        {
            if (type != "kRegularLoft" && type != "kLoftWithRails")
                throw new InvalidOperationException("LoftFeature: LoftType " + type
                    + " has no exact mapping (centerline or area-graph section dimensions)");
            RequireFreeCondition("LoftFeature", "FirstSectionCondition", first);
            RequireFreeCondition("LoftFeature", "LastSectionCondition", last);
            if (closed) throw new InvalidOperationException("LoftFeature: Closed has no shared loft flag");
            if (mapPointCurves != null)
                throw new InvalidOperationException("LoftFeature: MapPointCurves is non-null; must be translated to connectors before option validation");
            if (centerline != null)
                throw new InvalidOperationException("LoftFeature: Centerline is non-null for kRegularLoft");
        }

        /// <summary>MergeTangentFaces only decides whether tangent-continuous faces are merged; the solid is the same, so it is a note, not a refusal.</summary>
        public static string MergeTangentFacesNote(string name, bool mergeTangentFaces)
        {
            if (mergeTangentFaces) return null;
            return name + ": loft MergeTangentFaces=false keeps tangent faces split; the solid's shape is unchanged and the shared loft has no face-merge option";
        }

        // Different edge counts require kernel-specific splitting and automatic correspondence.
        // Profile selectors identify regions, not Inventor's generated circle seam/map points.
        public static void RequireMatchingSectionEdges(IList<int> counts)
        {
            for (int i = 1; i < counts.Count; i++)
                if (counts[i] != counts[0])
                    throw new InvalidOperationException("LoftFeature: unequal section edge counts are not supported yet: section 1 has "
                        + counts[0] + " edges; section " + (i + 1) + " has " + counts[i]
                        + " edges. Split the section with fewer edges so both sections have the same number of edges"
                        + "; then verify the rebuilt shape. Inventor automatic section mapping"
                        + " (including polygon-to-circle seams) has no verified exact mapping; mass may differ");
        }

        // Endpoints avoid assuming Inventor's curve parameter convention.
        public static JObj EndpointConnector(string curve, double distanceToStart, double distanceToEnd)
        {
            const double toleranceCm = 1e-8;
            if (String.IsNullOrEmpty(curve)) throw new InvalidOperationException("LoftFeature: map point curve is not exported");
            if (distanceToStart <= toleranceCm && distanceToEnd > toleranceCm)
                return new JObj().Add("curve", curve).Add("at", 0);
            if (distanceToEnd <= toleranceCm && distanceToStart > toleranceCm)
                return new JObj().Add("curve", curve).Add("at", 1);
            throw new InvalidOperationException("LoftFeature: map point is not a unique nondegenerate line endpoint");
        }

        public static JObj Section(string sketchId, JArr profiles)
        {
            return new JObj().Add("sketch", sketchId).Add("profiles", profiles);
        }

        public static JObj Rail(string sketchId, IList<string> curves)
        {
            if (curves.Count == 0) throw new InvalidOperationException("LoftFeature: a rail has no curves");
            JArr c = new JArr();
            foreach (string s in curves) c.Add(s);
            return new JObj().Add("sketch", sketchId).Add("curves", c);
        }

        public static JObj Loft(string id, string name, bool suppressed, IList<JObj> sections,
            IList<JObj> rails, JObj centerline, bool closed, string operation)
        {
            if (closed) throw new InvalidOperationException("LoftFeature: Closed loop loft has no shared-kind representation (the loft kind has no closed flag)");
            if (sections.Count < 2 || sections.Count > 50)
                throw new InvalidOperationException("LoftFeature: needs 2 to 50 sections, found " + sections.Count);
            if (rails.Count > 0 && centerline != null)
                throw new InvalidOperationException("LoftFeature: rails and a center line together have no exact mapping");
            CheckOperation("LoftFeature", operation);
            JArr s = new JArr();
            foreach (JObj o in sections) s.Add(o);
            JObj item = new JObj().Add("id", id).Add("name", name).Add("kind", "loft").Add("suppressed", suppressed).Add("sections", s);
            if (rails.Count > 0)
            {
                JArr r = new JArr();
                foreach (JObj o in rails) r.Add(o);
                item.Add("rails", r);
            }
            if (centerline != null) item.Add("centerline", centerline);
            return item.Add("operation", operation);
        }

        /// <summary>Rib / web. Direction: Inventor parallel-to-sketch-plane = in_plane, normal-to-sketch-plane = normal.</summary>
        public static JObj Wall(string id, string name, bool suppressed, bool web, string sketchId, IList<string> curves,
            double thicknessCm, double? depthCm, bool normalToSketch, bool extend, bool symmetric, bool flip)
        {
            if (curves.Count == 0) throw new InvalidOperationException("RibFeature: empty profile path");
            if (!(thicknessCm > 0) || Double.IsInfinity(thicknessCm)) throw new InvalidOperationException("RibFeature: thickness must be finite and positive");
            JArr c = new JArr();
            foreach (string s in curves) c.Add(s);
            JObj item = new JObj().Add("id", id).Add("name", name).Add("kind", web ? "web" : "rib").Add("suppressed", suppressed)
                .Add("sketch", sketchId).Add("curves", c).Add("thickness_mm", Units.CmToMm(thicknessCm));
            if (depthCm.HasValue)
            {
                if (!(depthCm.Value > 0) || Double.IsInfinity(depthCm.Value)) throw new InvalidOperationException("RibFeature: depth must be finite and positive");
                item.Add("depth_mm", Units.CmToMm(depthCm.Value));
            }
            return item.Add("direction", normalToSketch ? "normal" : "in_plane").Add("extend", extend)
                .Add("symmetric", symmetric).Add("flip", flip);
        }

        /// <summary>Maps an EmbossType enum name; the both-sided kind and anything unknown refuse.</summary>
        public static string EmbossMode(string enumName)
        {
            string n = (enumName ?? "").ToLowerInvariant();
            bool engrave = n.Contains("engrave"), emboss = n.Contains("emboss");
            if (engrave && emboss)
                throw new InvalidOperationException("EmbossFeature: EmbossType " + enumName + " (emboss and engrave together) has no exact mapping");
            if (engrave) return "engrave";
            if (emboss) return "emboss";
            throw new InvalidOperationException("EmbossFeature: EmbossType " + enumName + " has no exact mapping");
        }

        public static JObj Emboss(string id, string name, bool suppressed, string sketchId, IList<IList<string>> profiles,
            double[] faceCm, double depthCm, string mode)
        {
            if (profiles.Count == 0) throw new InvalidOperationException("EmbossFeature: empty profile");
            if (faceCm == null || faceCm.Length != 3) throw new InvalidOperationException("EmbossFeature: face point needs three coordinates");
            foreach (double v in faceCm) if (Double.IsNaN(v) || Double.IsInfinity(v)) throw new InvalidOperationException("EmbossFeature: face point is not finite");
            if (!(depthCm > 0) || Double.IsInfinity(depthCm)) throw new InvalidOperationException("EmbossFeature: depth must be finite and positive");
            if (mode != "emboss" && mode != "engrave") throw new InvalidOperationException("EmbossFeature: mode " + mode);
            JArr ps = new JArr();
            foreach (IList<string> curves in profiles)
            {
                JArr c = new JArr();
                foreach (string s in curves) c.Add(s);
                ps.Add(new JObj().Add("curves", c));
            }
            return new JObj().Add("id", id).Add("name", name).Add("kind", "emboss").Add("suppressed", suppressed)
                .Add("parameters", new JObj().Add("sketch", sketchId).Add("profiles", ps)
                    .Add("face", Units.Point3Mm(faceCm[0], faceCm[1], faceCm[2]))
                    .Add("depth", Units.CmToMm(depthCm)).Add("mode", mode));
        }

        /// <summary>
        /// State which splines of an emboss's profiles run against their sketch record: one list for each profile.
        /// It stands beside "parameters", which go to SolidCraft as they are.
        /// </summary>
        public static void EmbossReversed(JObj item, IList<Region> regions)
        {
            for (int i = 0; i < regions.Count; i++)
            {
                int index = i;
                regions[i].Loops[0].StateReversed(delegate(JArr reversed) {
                    JArr all = item.Get("reversed") as JArr;
                    if (all == null)
                    {
                        all = new JArr();
                        foreach (Region region in regions) all.Add(new JArr());
                        item.Add("reversed", all);
                    }
                    all[index] = reversed;
                });
            }
        }

        private static void CheckOperation(string feature, string operation)
        {
            if (operation != "new" && operation != "join" && operation != "cut" && operation != "intersect")
                throw new InvalidOperationException(feature + ": Operation " + operation);
        }
    }
}
