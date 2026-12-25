using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    public static class SurfaceCompatibility
    {
        // Distance is the total thickness, including symmetric mode, as in surface.thicken.
        public static JObj Thicken(string id, string name, bool suppressed, double distanceMm,
            int direction, int operation, bool chain, bool blending, JArr sources)
        {
            if (operation != 20485) throw new InvalidOperationException("ThickenFeature: only new-body surface thicken is mapped here; Operation=" + operation);
            if (direction != 20993 && direction != 20994 && direction != 20995)
                throw new InvalidOperationException("ThickenFeature: unsupported Direction=" + direction);
            if (!(distanceMm > 0) || Double.IsInfinity(distanceMm))
                throw new InvalidOperationException("ThickenFeature: Distance must be finite and positive");
            if (chain || blending) throw new InvalidOperationException("ThickenFeature: AutomaticFaceChain or AutomaticBlending changes the selected surface");
            // Separate face copies cannot preserve adjacency for multi-face inputs.
            if (sources == null || sources.Count != 1)
                throw new InvalidOperationException("ThickenFeature: exactly one source face required; multi-face sewing is not mapped");
            JObj source = sources[0] as JObj;
            if (source == null || String.IsNullOrEmpty(source.Get("body") as string) || !(source.Get("point") is JArr))
                throw new InvalidOperationException("ThickenFeature: named source body and face point required");
            string surface = id + "_thicken_surface";
            JObj copy = new JObj().Add("body", source.Get("body")).Add("point", source.Get("point")).Add("body_name", surface);
            return new JObj().Add("id", id).Add("name", name).Add("kind", "thicken")
                .Add("suppressed", suppressed).Add("surface_bodies", new JArr(surface))
                .Add("source_faces", new JArr(copy)).Add("remove_source_faces", true).Add("thickness_mm", direction == 20994 ? -distanceMm : distanceMm)
                .Add("symmetric", direction == 20995).Add("operation", "new");
        }

        /// <summary>The walls of one chain of sketch curves, extruded as a surface (surface.extrude).</summary>
        public static JObj Extrude(string id, string name, bool suppressed, string sketchId, IList<string> curves, JObj extent, double taperDeg)
        {
            string type = extent == null ? null : (string)extent.Get("type");
            if (type != "distance" && type != "two_sides")
                throw new InvalidOperationException("ExtrudeFeature: a surface that ends at " + type + " has no exact mapping; only distances have");
            if (!(Math.Abs(taperDeg) <= 1e-9)) throw new InvalidOperationException("ExtrudeFeature: a surface with a taper is not mapped");
            return Swept("surface_extrude", id, name, suppressed, sketchId, curves).Add("extent", extent);
        }

        /// <summary>One chain of sketch curves turned about a line of the same sketch as a surface; the angles are added by the caller.</summary>
        public static JObj Revolve(string id, string name, bool suppressed, string sketchId, IList<string> curves, string axis, double angle)
        {
            if (curves.Contains(axis)) throw new InvalidOperationException("RevolveFeature: the axis is one of the turned curves");
            if (!(Math.Abs(angle) > 0) || Math.Abs(angle) > 2 * Math.PI + 1e-9) throw new InvalidOperationException("RevolveFeature: Angle is not in range");
            return Swept("surface_revolve", id, name, suppressed, sketchId, curves)
                .Add("axis", new JObj().Add("type", "sketch_line").Add("entity", axis)).Add("angle_deg", Units.RadToDeg(angle));
        }

        private static JObj Swept(string kind, string id, string name, bool suppressed, string sketchId, IList<string> curves)
        {
            var ids = new JArr();
            foreach (string curve in curves)
            {
                if (ids.Contains(curve)) throw new InvalidOperationException("the profile of the surface uses a sketch curve twice");
                ids.Add(curve);
            }
            if (ids.Count == 0) throw new InvalidOperationException("the profile of the surface is empty");
            return new JObj().Add("id", id).Add("name", name).Add("kind", kind).Add("suppressed", suppressed).Add("sketch", sketchId).Add("curves", ids);
        }

        /// <summary>
        /// An offset of one face as a surface of its own (Operation 20484). The distance is along the face's outward
        /// normal; for a flat face the finished surface decides its sign, for others Direction does (20993 outward).
        /// </summary>
        public static JObj Offset(string id, string name, bool suppressed, double distance, int direction, bool chain,
            bool blending, FaceRecord source, FaceRecord finished)
        {
            if (!(distance >= 0) || Double.IsInfinity(distance))
                throw new InvalidOperationException("ThickenFeature: Distance must be finite and not negative");
            if (direction != 20993 && direction != 20994)
                throw new InvalidOperationException("ThickenFeature: a surface on both sides (Direction=" + direction + ") has no exact mapping");
            if (chain || blending) throw new InvalidOperationException("ThickenFeature: AutomaticFaceChain or AutomaticBlending changes the selected surface");
            double signed = direction == 20993 ? distance : -distance;
            if (source.Kind == "plane")
            {
                double[] n = source.Direction;
                double apart = finished == null || finished.Kind != "plane" || Math.Abs(Math.Abs(Geo.Dot(finished.Direction, n)) - 1) > 1e-8 ? Double.NaN
                    : Geo.Dot(new[] { finished.Point[0] - source.Point[0], finished.Point[1] - source.Point[1], finished.Point[2] - source.Point[2] }, n);
                if (!(Math.Abs(Math.Abs(apart) - distance) <= 1e-5))
                    throw new InvalidOperationException("ThickenFeature: the finished surface is not the selected face moved by Distance");
                signed = apart;
            }
            return new JObj().Add("id", id).Add("name", name).Add("kind", "surface_offset").Add("suppressed", suppressed)
                .Add("body", source.Body).Add("faces", new JArr(Units.Point3Mm(source.On[0], source.On[1], source.On[2])))
                .Add("distance_mm", Units.CmToMm(signed));
        }

        /// <summary>
        /// A whole surface body made thick, half to each side. To one side only, the side is that of the surface's
        /// normal, and which way that points in the rebuilt surface isn't known here.
        /// </summary>
        public static JObj ThickenBody(string id, string name, bool suppressed, string body, int selectedFaces, int bodyFaces,
            double distanceMm, int direction, string operation, bool chain, bool blending)
        {
            if (selectedFaces != bodyFaces)
                throw new InvalidOperationException("ThickenFeature: " + selectedFaces + " of the " + bodyFaces + " faces of surface " + body + " are selected; only a whole surface has an exact mapping");
            if (direction != 20995)
                throw new InvalidOperationException("ThickenFeature: a surface body thickened to one side (Direction=" + direction + "): which side that is in the rebuilt surface is not established");
            if (blending) throw new InvalidOperationException("ThickenFeature: AutomaticBlending changes the thickened surface");
            if (!(distanceMm > 0) || Double.IsInfinity(distanceMm))
                throw new InvalidOperationException("ThickenFeature: Distance must be finite and positive");
            // Every face is selected already, so AutomaticFaceChain adds none.
            return new JObj().Add("id", id).Add("name", name).Add("kind", "thicken").Add("suppressed", suppressed)
                .Add("surface_bodies", new JArr(body)).Add("thickness_mm", distanceMm).Add("symmetric", true).Add("operation", operation);
        }

        public static string Refusal(string type)
        {
            return type + ": no verified exact surface replay; boundary loops, continuity, sewing tolerance, solid regions, and trim/extend tools must be preserved; refused by name";
        }
    }

    /// <summary>One edge of a body: its exact curve (null for anything but a line, arc, or circle), a point on it, and whether only one face has it.</summary>
    public sealed class SheetEdge
    {
        public PathCurve Curve;
        public double[] On;
        public bool Open;
    }

    /// <summary>One body, solid or surface, at one place in the history, in cm.</summary>
    public sealed class SheetRecord
    {
        public string Name;
        public bool Solid;
        public List<FaceRecord> Faces = new List<FaceRecord>();
        public List<SheetEdge> Edges = new List<SheetEdge>();
    }

    /// <summary>
    /// What a step did to surface bodies, worked out from the bodies before and after it: patches, stitches, trims,
    /// extensions, and solids closed by surfaces.
    /// </summary>
    public static class SheetChanges
    {
        private const double Length = 1e-5;  // cm
        private const double Turn = 1e-7;    // of unit vectors
        private const double Meet = 0.001;   // mm; edges that are stitched here lie on each other already

        private static double[] Less(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
        private static double Size(double[] v) { return Math.Sqrt(Geo.Dot(v, v)); }
        private static bool Parallel(double[] a, double[] b) { return Size(Geo.Cross(a, b)) <= Turn * Size(a) * Size(b); }
        private static bool Full(PathCurve c) { return Math.Abs(Math.Abs(c.Sweep) - 2 * Math.PI) <= 1e-9; }

        private static double[] Middle(PathCurve c)
        {
            if (c.Straight) return new[] { (c.Start[0] + c.End[0]) / 2, (c.Start[1] + c.End[1]) / 2, (c.Start[2] + c.End[2]) / 2 };
            double[] v = Less(c.Start, c.Center), w = Geo.Cross(c.Normal, v);
            double cos = Math.Cos(c.Sweep / 2), sin = Math.Sin(c.Sweep / 2);
            return new[] { c.Center[0] + cos * v[0] + sin * w[0], c.Center[1] + cos * v[1] + sin * w[1], c.Center[2] + cos * v[2] + sin * w[2] };
        }

        /// <summary>Whether two curves are the same piece, whichever way they run.</summary>
        public static bool SameCurve(PathCurve a, PathCurve b)
        {
            if (a == null || b == null || !SameCarrier(a, b)) return false;
            if (!a.Straight && (Full(a) || Full(b))) return Full(a) && Full(b);
            bool ends = (Geo.Close(a.Start, b.Start, Length) && Geo.Close(a.End, b.End, Length))
                || (Geo.Close(a.Start, b.End, Length) && Geo.Close(a.End, b.Start, Length));
            return ends && Geo.Close(Middle(a), Middle(b), Length);
        }

        // Whether two curves lie on one endless line or one circle.
        private static bool SameCarrier(PathCurve a, PathCurve b)
        {
            if (a.Straight != b.Straight) return false;
            if (!a.Straight) return Geo.Close(a.Center, b.Center, Length) && Math.Abs(a.Radius - b.Radius) <= Length && Parallel(a.Normal, b.Normal);
            double[] along = Geo.Normalize(Less(a.End, a.Start));
            return Size(Geo.Cross(Less(b.Start, a.Start), along)) <= Length && Size(Geo.Cross(Less(b.End, a.Start), along)) <= Length;
        }

        // Whether two faces lie on one surface, whichever way they face.
        private static bool Lies(FaceRecord a, FaceRecord b)
        {
            if (FaceChanges.Same(a, b)) return true;
            return a.Kind == "plane" && FaceChanges.Same(a, new FaceRecord { Kind = b.Kind, Point = b.Point, Direction = b.Direction == null ? null : Geo.Negate(b.Direction) });
        }

        private static List<PathCurve> Curves(string what, SheetRecord body)
        {
            var curves = new List<PathCurve>();
            foreach (SheetEdge edge in body.Edges)
            {
                if (edge.Curve == null) throw new InvalidOperationException(what + ": " + body.Name + " has an edge that is no line, arc, or circle");
                curves.Add(edge.Curve);
            }
            return curves;
        }

        private static SheetRecord Named(IEnumerable<SheetRecord> bodies, string name)
        {
            foreach (SheetRecord body in bodies) if (body.Name == name) return body;
            return null;
        }

        private static double AreaOf(SheetRecord body)
        {
            double area = 0;
            foreach (FaceRecord face in body.Faces) area += face.Area;
            return area;
        }

        /// <summary>The outline of a patch: one flat face with one closed loop of lines, arcs, or one circle.</summary>
        public static List<PathCurve> PatchLoop(SheetRecord made)
        {
            const string what = "BoundaryPatchFeature";
            if (made.Faces.Count != 1 || made.Faces[0].Kind != "plane")
                throw new InvalidOperationException(what + ": the patch is not one flat face; a curved patch is shaped differently in SolidCraft");
            List<PathCurve> loop = Curves(what, made);
            if (loop.Count == 1 && !loop[0].Straight && Full(loop[0])) return loop;
            var left = new List<PathCurve>(loop);
            if (left.Count < 2) throw new InvalidOperationException(what + ": the outline is not closed");
            double[] start = left[0].Start, at = left[0].End;
            left.RemoveAt(0);
            while (left.Count > 0)
            {
                PathCurve next = left.Find(delegate(PathCurve c) { return (c.Straight || !Full(c)) && (Geo.Close(c.Start, at, Length) || Geo.Close(c.End, at, Length)); });
                if (next == null) break;
                at = Geo.Close(next.Start, at, Length) ? next.End : next.Start;
                left.Remove(next);
            }
            if (left.Count > 0 || !Geo.Close(at, start, Length)) throw new InvalidOperationException(what + ": the outline is not one closed loop");
            return loop;
        }

        /// <summary>For each curve of the loop, which of the candidates is the same piece; null when one has none.</summary>
        public static int[] Match(IList<PathCurve> loop, IList<PathCurve> candidates)
        {
            var found = new int[loop.Count];
            for (int i = 0; i < loop.Count; i++)
            {
                found[i] = -1;
                for (int j = 0; j < candidates.Count && found[i] < 0; j++) if (SameCurve(loop[i], candidates[j])) found[i] = j;
                if (found[i] < 0) return null;
            }
            return found;
        }

        /// <summary>A patch on edges of a body whose name is known; null when no such body has them all.</summary>
        public static JObj PatchOnEdges(string id, string name, bool suppressed, IList<PathCurve> loop, IList<SheetRecord> before, ICollection<string> named)
        {
            foreach (SheetRecord body in before)
            {
                if (!named.Contains(body.Name)) continue;
                var curves = new List<PathCurve>();
                foreach (SheetEdge edge in body.Edges) curves.Add(edge.Curve);
                int[] match = Match(loop, curves);
                if (match == null) continue;
                var points = new JArr();
                foreach (int i in match) points.Add(Units.Point3Mm(body.Edges[i].On[0], body.Edges[i].On[1], body.Edges[i].On[2]));
                return new JObj().Add("id", id).Add("name", name).Add("kind", "surface_patch").Add("suppressed", suppressed)
                    .Add("body", body.Name).Add("edges", points);
            }
            return null;
        }

        public static JObj PatchOnSketch(string id, string name, bool suppressed, string sketchId, IList<string> curves)
        {
            var ids = new JArr();
            foreach (string curve in curves) ids.Add(curve);
            return new JObj().Add("id", id).Add("name", name).Add("kind", "surface_patch").Add("suppressed", suppressed)
                .Add("sketch", sketchId).Add("curves", ids);
        }

        /// <summary>
        /// Surfaces stitched into one body. Every open edge that is closed has to lie exactly on one of another surface,
        /// so that the tolerance of the step makes no difference.
        /// </summary>
        public static JObj Stitch(string id, string name, bool suppressed, IList<SheetRecord> before, IList<SheetRecord> after, ISet<string> named)
        {
            const string what = "StitchFeature";
            SheetRecord made = null;
            var used = new List<SheetRecord>();
            foreach (SheetRecord body in after)
            {
                SheetRecord old = Named(before, body.Name);
                if (old != null && old.Faces.Count == body.Faces.Count && old.Solid == body.Solid) continue;
                if (made != null) throw new InvalidOperationException(what + ": more than one body changes");
                made = body;
                if (old != null) used.Add(old); // the one that keeps its name comes first
            }
            if (made == null) throw new InvalidOperationException(what + ": no body changes");
            foreach (SheetRecord body in before) if (Named(after, body.Name) == null) used.Add(body);
            return Sewn(what, id, name, suppressed, used, made, named);
        }

        /// <summary>A new solid closed by surfaces that end exactly at each other (SculptFeature): the same as a stitch.</summary>
        public static JObj Sculpt(string id, string name, bool suppressed, IList<SheetRecord> before, IList<SheetRecord> after,
            ISet<string> named, out List<string> usedNames)
        {
            const string what = "SculptFeature";
            usedNames = new List<string>();
            SheetRecord made = null;
            foreach (SheetRecord body in after)
            {
                if (!body.Solid) continue;
                SheetRecord old = Named(before, body.Name);
                if (old != null && old.Faces.Count == body.Faces.Count && Math.Abs(AreaOf(old) - AreaOf(body)) <= 1e-6 * AreaOf(old)) continue;
                if (old != null || made != null) throw new InvalidOperationException(what + ": only one new solid has an exact mapping, not a change to a solid the part has");
                made = body;
            }
            if (made == null) throw new InvalidOperationException(what + ": no new solid");
            var used = new List<SheetRecord>();
            foreach (SheetRecord body in before)
            {
                if (body.Solid) continue;
                bool whole = true;
                foreach (FaceRecord face in body.Faces)
                {
                    bool found = false;
                    foreach (FaceRecord other in made.Faces) found |= Lies(face, other) && Math.Abs(face.Area - other.Area) <= 1e-6 * face.Area;
                    whole &= found;
                }
                if (whole) { used.Add(body); usedNames.Add(body.Name); }
            }
            return Sewn(what, id, name, suppressed, used, made, named);
        }

        private static JObj Sewn(string what, string id, string name, bool suppressed, List<SheetRecord> used, SheetRecord made, ISet<string> named)
        {
            if (used.Count < 2) throw new InvalidOperationException(what + ": " + used.Count + " whole surfaces make up " + made.Name + "; surfaces that have to be trimmed first are not mapped");
            int faces = 0;
            var names = new JArr();
            var edges = new List<KeyValuePair<SheetRecord, SheetEdge>>();
            foreach (SheetRecord body in used)
            {
                if (body.Solid) throw new InvalidOperationException(what + ": solid " + body.Name + " is used up");
                if (!named.Contains(body.Name)) throw new InvalidOperationException(what + ": surface " + body.Name + " has no established replay body name");
                Curves(what, body);
                names.Add(body.Name);
                faces += body.Faces.Count;
                foreach (FaceRecord face in body.Faces)
                    if (!made.Faces.Exists(delegate(FaceRecord other) { return Lies(face, other); }))
                        throw new InvalidOperationException(what + ": a face of " + body.Name + " is not part of " + made.Name);
                foreach (SheetEdge edge in body.Edges) if (edge.Open) edges.Add(new KeyValuePair<SheetRecord, SheetEdge>(body, edge));
            }
            if (faces != made.Faces.Count) throw new InvalidOperationException(what + ": " + faces + " faces become " + made.Faces.Count);
            bool open = false;
            foreach (KeyValuePair<SheetRecord, SheetEdge> one in edges)
            {
                bool closed = edges.Exists(delegate(KeyValuePair<SheetRecord, SheetEdge> other) { return other.Key != one.Key && SameCurve(other.Value.Curve, one.Value.Curve); });
                bool stays = made.Edges.Exists(delegate(SheetEdge edge) { return edge.Open && SameCurve(edge.Curve, one.Value.Curve); });
                if (closed == stays) throw new InvalidOperationException(what + ": an edge of " + one.Key.Name + (closed ? " meets another surface but stays open" : " doesn't lie exactly on one of another surface"));
                open |= stays;
            }
            if (open == made.Solid) throw new InvalidOperationException(what + ": " + made.Name + (open ? " is a solid with an open edge" : " is closed but stays a surface; SolidCraft makes a solid of it"));
            if (Named(used, made.Name) == null && !SolidFeatureCompatibility.ReplayBodyNameAllowed(made.Name, named))
                throw new InvalidOperationException(what + ": the name " + made.Name + " can't be given to the result");
            return new JObj().Add("id", id).Add("name", name).Add("kind", "surface_stitch").Add("suppressed", suppressed)
                .Add("bodies", names).Add("tolerance_mm", Meet).Add("body_name", made.Name);
        }

        // The one surface body that changes, before and after; both keep the name.
        private static SheetRecord Changed(string what, IList<SheetRecord> before, IList<SheetRecord> after, ICollection<string> named, out SheetRecord now)
        {
            SheetRecord changed = null;
            now = null;
            foreach (SheetRecord body in before)
            {
                SheetRecord other = Named(after, body.Name);
                if (other == null) throw new InvalidOperationException(what + ": body " + body.Name + " is gone");
                if (other.Faces.Count == body.Faces.Count && Math.Abs(AreaOf(other) - AreaOf(body)) <= 1e-6 * AreaOf(body)) continue;
                if (changed != null) throw new InvalidOperationException(what + ": several bodies change");
                changed = body; now = other;
            }
            if (changed == null || after.Count != before.Count) throw new InvalidOperationException(what + ": not simply one surface that changes");
            if (changed.Solid) throw new InvalidOperationException(what + ": " + changed.Name + " is a solid");
            if (!named.Contains(changed.Name)) throw new InvalidOperationException(what + ": surface " + changed.Name + " has no established replay body name");
            return changed;
        }

        /// <summary>A surface body cut off along one plane, whatever tool did it. The new edges give the plane.</summary>
        public static JObj Trim(string id, string name, bool suppressed, IList<SheetRecord> before, IList<SheetRecord> after, ICollection<string> named)
        {
            const string what = "TrimFeature";
            SheetRecord now, old = Changed(what, before, after, named, out now);
            List<PathCurve> was = Curves(what, old), cuts = new List<PathCurve>();
            foreach (PathCurve edge in Curves(what, now))
                if (!was.Exists(delegate(PathCurve other) { return SameCarrier(edge, other); })) cuts.Add(edge);
            if (cuts.Count == 0) throw new InvalidOperationException(what + ": no new edge");
            double[] origin = cuts[0].Straight ? cuts[0].Start : cuts[0].Center, normal = null;
            foreach (PathCurve cut in cuts) if (!cut.Straight) { origin = cut.Center; normal = Geo.Normalize(cut.Normal); }
            if (normal == null)
            {
                double[] along = Less(cuts[0].End, cuts[0].Start);
                foreach (PathCurve cut in cuts)
                    foreach (double[] end in new[] { cut.Start, cut.End })
                    {
                        double[] across = Geo.Cross(along, Less(end, origin));
                        if (Size(across) > Length * Size(along) && (normal == null || Size(across) > Size(normal))) normal = across;
                    }
                // One straight cut: the plane through it, square to the flat face it ends.
                foreach (FaceRecord face in now.Faces)
                    if (normal == null && face.Kind == "plane" && Math.Abs(Geo.Dot(along, face.Direction)) <= Turn * Size(along)
                        && Math.Abs(Geo.Dot(Less(origin, face.Point), face.Direction)) <= Length) normal = Geo.Cross(along, face.Direction);
                if (normal == null) throw new InvalidOperationException(what + ": the plane of the cut is not established");
                normal = Geo.Normalize(normal);
            }
            foreach (PathCurve cut in cuts)
                foreach (double[] at in new[] { cut.Start, cut.End, Middle(cut) })
                    if (Math.Abs(Geo.Dot(Less(at, origin), normal)) > Length) throw new InvalidOperationException(what + ": the new edges are not in one plane");
            double low = 0, high = 0;
            foreach (SheetEdge edge in now.Edges)
                foreach (double[] at in new[] { edge.Curve.Start, edge.Curve.End, edge.On })
                {
                    double off = Geo.Dot(Less(at, origin), normal);
                    low = Math.Min(low, off); high = Math.Max(high, off);
                }
            if (low < -Length && high > Length) throw new InvalidOperationException(what + ": what stays is on both sides of the cut's plane");
            if (Math.Max(high, -low) <= Length) throw new InvalidOperationException(what + ": the cut is not straight through the surface");
            var keep = new JArr();
            foreach (FaceRecord face in now.Faces)
            {
                if (Math.Abs(Geo.Dot(Less(face.On, origin), normal)) <= Length) throw new InvalidOperationException(what + ": no point tells which side of the cut stays");
                keep.Add(Units.Point3Mm(face.On[0], face.On[1], face.On[2]));
            }
            // Several points keep the pieces they are on, one point a whole side.
            if (keep.Count == 1) keep.Add(keep[0]);
            return new JObj().Add("id", id).Add("name", name).Add("kind", "surface_trim").Add("suppressed", suppressed).Add("body", old.Name)
                .Add("keep", keep).Add("plane", new JObj().Add("origin", Units.Point3Mm(origin[0], origin[1], origin[2]))
                    .Add("normal", Units.Vector3(normal[0], normal[1], normal[2])));
        }

        /// <summary>
        /// Edges of a surface body pushed straight out, along the surface and square to themselves. The edges beside them
        /// only get longer, so it makes no difference how SolidCraft or Inventor would turn them.
        /// </summary>
        public static JObj Extend(string id, string name, bool suppressed, IList<SheetRecord> before, IList<SheetRecord> after, ICollection<string> named)
        {
            const string what = "ExtendFeature";
            SheetRecord now, old = Changed(what, before, after, named, out now);
            if (old.Faces.Count != now.Faces.Count || !(AreaOf(now) > AreaOf(old))) throw new InvalidOperationException(what + ": the surface doesn't only get larger");
            foreach (FaceRecord face in old.Faces)
                if (!now.Faces.Exists(delegate(FaceRecord other) { return Lies(face, other); })) throw new InvalidOperationException(what + ": a face doesn't go on as it is");
            List<PathCurve> was = Curves(what, old), ends = Curves(what, now);
            var made = ends.FindAll(delegate(PathCurve edge) { return !was.Exists(delegate(PathCurve other) { return SameCarrier(edge, other); }); });
            var points = new JArr();
            double distance = 0;
            foreach (SheetEdge edge in old.Edges)
            {
                PathCurve from = edge.Curve;
                if (ends.Exists(delegate(PathCurve other) { return SameCarrier(from, other); })) continue;
                double[] shift = null;
                foreach (PathCurve to in made)
                {
                    double[] d = from.Straight ? Less(Middle(to), Middle(from)) : to.Straight ? new double[3] : Less(to.Center, from.Center);
                    var moved = new PathCurve { Start = Plus(from.Start, d), End = Plus(from.End, d), Center = from.Straight ? null : Plus(from.Center, d),
                        Normal = from.Normal, Sweep = from.Sweep, Radius = from.Radius };
                    bool square = from.Straight ? Math.Abs(Geo.Dot(d, Less(from.End, from.Start))) <= Length * Size(Less(from.End, from.Start)) : Parallel(d, from.Normal);
                    if (square && SameCurve(moved, to)) shift = d;
                }
                if (shift == null) throw new InvalidOperationException(what + ": an edge doesn't go straight out");
                if (points.Count > 0 && Math.Abs(Size(shift) - distance) > Length) throw new InvalidOperationException(what + ": edges go out by different distances");
                distance = Size(shift);
                points.Add(Units.Point3Mm(edge.On[0], edge.On[1], edge.On[2]));
            }
            if (points.Count == 0 || points.Count != made.Count) throw new InvalidOperationException(what + ": which edges go out is not established");
            return new JObj().Add("id", id).Add("name", name).Add("kind", "surface_extend").Add("suppressed", suppressed).Add("body", old.Name)
                .Add("edges", points).Add("distance_mm", Units.CmToMm(distance)).Add("neighbours", true);
        }

        private static double[] Plus(double[] a, double[] b) { return new[] { a[0] + b[0], a[1] + b[1], a[2] + b[2] }; }
    }
}
