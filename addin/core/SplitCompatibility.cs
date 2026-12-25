using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    public static class SplitCompatibility
    {
        public static object Tool(object feature)
        {
            return PathCompatibility.Read(feature, "SplitFeature tool",
                "SplitTool", "SplitToolEntity", "SplittingTool");
        }

        public static object Body(object feature)
        {
            return PathCompatibility.Read(feature, "SplitFeature input body",
                "SurfaceBody", "InputBody", "Body");
        }

        public static bool IsBodySplit(object feature)
        {
            object value = PathCompatibility.Read(feature, "SplitFeature mode",
                "SplitBody", "IsSplitBody", "SplitType");
            // A trim discards one side; the current split node retains both.
            // Do not coerce enum integers into booleans (or treat a trim as split).
            if (value is bool) return (bool)value;
            string mode = Convert.ToString(value);
            if (mode == "kSplitBody" || mode == "kSplitBodyType") return true;
            if (mode == "kSplitFaces" || mode == "kSplitFacesType") return false;
            throw new InvalidOperationException("SplitFeature: SplitType/SplitBody/IsSplitBody value " + mode +
                " has no verified exact mapping (trim/unknown)");
        }
    }

    /// <summary>A split whose pieces would be more bodies in SolidCraft than in Inventor. No other way of splitting helps.</summary>
    public sealed class LumpException : InvalidOperationException
    {
        public LumpException(string message) : base(message) { }
    }

    /// <summary>
    /// Steps on whole bodies, worked out from the solids before and after them: which body a split takes and which
    /// piece keeps its name, what a combine leaves, and how far bodies moved. All lengths in cm.
    /// </summary>
    public static class BodyChanges
    {
        private const double Length = 1e-5;  // cm
        private const double Part = 1e-6;    // of a volume or an area

        private static double[] Less(double[] a, double[] b) { return new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }
        private static double Size(double[] v) { return Math.Sqrt(Geo.Dot(v, v)); }
        private static bool Equal(double a, double b) { return Math.Abs(a - b) <= Part * Math.Max(Math.Abs(a), Math.Abs(b)); }

        private static List<FaceRecord> FacesOf(SolidState state, string body)
        {
            var faces = new List<FaceRecord>();
            foreach (FaceRecord face in state.Faces) if (face.Body == body) faces.Add(face);
            return faces;
        }

        // The one body that is gone or has another volume.
        private static string Changed(string what, SolidState before, SolidState after)
        {
            string changed = null;
            foreach (string body in before.Bodies)
            {
                double volume;
                if (after.Volumes.TryGetValue(body, out volume) && Equal(volume, before.Volumes[body])) continue;
                if (changed != null) throw new InvalidOperationException(what + ": several solids change");
                changed = body;
            }
            if (changed == null) throw new InvalidOperationException(what + ": no solid changes");
            return changed;
        }

        private static void RequireNamed(string what, string body, ICollection<string> named)
        {
            if (!named.Contains(body)) throw new InvalidOperationException(what + ": body " + body + " has no established replay body name");
        }

        // How many groups of faces don't share a corner. A void inside, and a face without corners, is a group of its own.
        private static int Groups(IList<FaceRecord> faces)
        {
            var groups = new List<List<double[]>>();
            foreach (FaceRecord face in faces)
            {
                var joined = new List<double[]>(face.Corners);
                for (int i = groups.Count - 1; i >= 0; i--)
                {
                    bool touch = false;
                    foreach (double[] corner in face.Corners)
                        foreach (double[] other in groups[i]) touch |= Geo.Close(corner, other, Length);
                    if (!touch) continue;
                    joined.AddRange(groups[i]);
                    groups.RemoveAt(i);
                }
                groups.Add(joined);
            }
            return groups.Count;
        }

        // SolidCraft makes a body of every lump, where Inventor keeps the lumps of one side in one body.
        private static void RequireWhole(string what, string body, SolidState before, SolidState after, string piece)
        {
            if (Groups(FacesOf(after, piece)) > Groups(FacesOf(before, body)))
                throw new LumpException(what + ": " + piece + " comes out in several separate lumps");
        }

        // A point of a piece on one of the faces that the body had before, off the splitting plane.
        private static JArr PointOf(string what, string piece, IList<FaceRecord> old, SolidState after, double[] origin, double[] normal)
        {
            FaceRecord best = null;
            double far = Length;
            foreach (FaceRecord face in FacesOf(after, piece))
            {
                bool kept = false;
                foreach (FaceRecord was in old) if (FaceChanges.Same(was, face)) { kept = true; break; }
                if (!kept) continue;
                double off = origin == null ? face.Area : Math.Abs(Geo.Dot(Less(face.On, origin), Geo.Normalize(normal)));
                if (off > far) { far = off; best = face; }
            }
            if (best == null) throw new InvalidOperationException(what + ": no face tells which piece keeps the name " + piece);
            return Units.Point3Mm(best.On[0], best.On[1], best.On[2]);
        }

        private static JObj SplitStep(string id, string name, bool suppressed, string body, string other, JArr keep,
            double[] origin, double[] normal, string toolBody, double[] toolPoint)
        {
            var item = new JObj().Add("id", id).Add("name", name).Add("kind", "split").Add("suppressed", suppressed).Add("body", body);
            if (toolBody == null)
                item.Add("plane", new JObj().Add("origin", Units.Point3Mm(origin[0], origin[1], origin[2]))
                    .Add("normal", Units.Vector3(normal[0], normal[1], normal[2])));
            else
                item.Add("tool", new JObj().Add("body", toolBody).Add("point", Units.Point3Mm(toolPoint[0], toolPoint[1], toolPoint[2])))
                    .Add("tool_sheet", "body");
            return item.Add("keep_name_at", keep)
                .Add("result_bodies", new JArr(new JObj().Add("name", body), new JObj().Add("name", other)));
        }

        /// <summary>
        /// A solid split in two by a plane, or by a whole surface body (toolBody, with a point on it). One of the
        /// pieces has to keep the solid's name. The new piece's name is the caller's to add to the known ones.
        /// </summary>
        public static JObj Split(string id, string name, bool suppressed, SolidState before, SolidState after,
            ISet<string> named, double[] origin, double[] normal, string toolBody, double[] toolPoint, out string other)
        {
            const string what = "Split";
            string body = Changed(what, before, after);
            other = null;
            foreach (string made in after.Bodies)
            {
                if (before.Bodies.Contains(made)) continue;
                if (other != null) throw new InvalidOperationException(what + ": more than two pieces");
                other = made;
            }
            if (other == null || !after.Bodies.Contains(body))
                throw new InvalidOperationException(what + ": " + body + " does not become itself and one new solid");
            if (!Equal(after.Volumes[body] + after.Volumes[other], before.Volumes[body]))
                throw new InvalidOperationException(what + ": the pieces don't add up to " + body);
            RequireWhole(what, body, before, after, body);
            RequireWhole(what, body, before, after, other);
            RequireNamed(what, body, named);
            if (!SolidFeatureCompatibility.ReplayBodyNameAllowed(other, named))
                throw new InvalidOperationException(what + ": the name " + other + " can't be given to the new piece");
            return SplitStep(id, name, suppressed, body, other, PointOf(what, body, FacesOf(before, body), after, origin, normal),
                origin, normal, toolBody, toolPoint);
        }

        /// <summary>A solid cut down to one side of the tool: a split, and the other piece removed.</summary>
        public static List<JObj> Trim(string name, bool suppressed, SolidState before, SolidState after, ISet<string> named,
            double[] origin, double[] normal, string toolBody, double[] toolPoint, Func<string> nextId)
        {
            const string what = "Split_trim";
            string body = Changed(what, before, after);
            if (!new HashSet<string>(before.Bodies).SetEquals(after.Bodies) || !(after.Volumes[body] < before.Volumes[body]))
                throw new InvalidOperationException(what + ": " + body + " is not simply cut down");
            RequireWhole(what, body, before, after, body);
            // Every lump that is cut off leaves a cut of its own on what stays.
            var cuts = new List<FaceRecord>();
            foreach (FaceRecord face in FacesOf(after, body))
            {
                bool old = false;
                foreach (FaceRecord was in FacesOf(before, body)) old |= FaceChanges.Same(was, face);
                if (!old) cuts.Add(face);
            }
            if (Groups(cuts) != 1)
                throw new LumpException(what + ": " + Groups(cuts) + " separate cuts; what is cut off may come apart in lumps");
            RequireNamed(what, body, named);
            JArr keep = PointOf(what, body, FacesOf(before, body), after, origin, normal);
            string rest = name + " rest";
            while (named.Contains(rest) || before.Bodies.Contains(rest)) rest += " 2";
            return new List<JObj> {
                SplitStep(nextId(), name, suppressed, body, rest, keep, origin, normal, toolBody, toolPoint),
                new JObj().Add("id", nextId()).Add("name", name + " remove").Add("kind", "remove").Add("suppressed", suppressed)
                    .Add("bodies", new JArr(rest)) };
        }

        /// <summary>
        /// Points on the faces that a face split cut up, and their body: those that no finished face has the surface
        /// and the area of. Only these were chosen, or the others don't reach the tool, which gives the same faces.
        /// </summary>
        public static JArr SplitFaces(SolidState before, SolidState after, out string body)
        {
            var points = new JArr();
            body = null;
            double areaBefore = 0, areaAfter = 0;
            foreach (FaceRecord face in after.Faces) areaAfter += face.Area;
            foreach (FaceRecord face in before.Faces)
            {
                areaBefore += face.Area;
                bool kept = false;
                foreach (FaceRecord now in after.Faces) if (now.Body == face.Body && FaceChanges.Same(face, now) && Equal(face.Area, now.Area)) { kept = true; break; }
                if (kept) continue;
                if (body != null && body != face.Body) throw new InvalidOperationException("Split: faces of several solids are split");
                body = face.Body;
                points.Add(Units.Point3Mm(face.On[0], face.On[1], face.On[2]));
            }
            if (points.Count == 0) throw new InvalidOperationException("Split: no split face shows in the finished part");
            if (!Equal(areaBefore, areaAfter) || after.Faces.Count <= before.Faces.Count)
                throw new InvalidOperationException("Split: the faces don't only come apart");
            return points;
        }

        /// <summary>Solids combined into one. The target keeps its name; the finished part shows whether the tools stay.</summary>
        public static JObj Combine(string id, string name, bool suppressed, string target, IList<string> tools, string operation,
            bool keep, SolidState after, ICollection<string> named)
        {
            JObj item = SolidFeatureCompatibility.Combine(id, name, suppressed, target, tools, operation, keep);
            var all = new List<string>(tools);
            all.Add(target);
            foreach (string body in all)
                if (!named.Contains(body)) throw new InvalidOperationException("CombineFeature: body " + body + " has no established replay body name");
            if (!after.Bodies.Contains(target)) throw new InvalidOperationException("CombineFeature: the result is not named " + target + " like its target");
            foreach (string tool in tools)
                if (after.Bodies.Contains(tool) != keep)
                    throw new InvalidOperationException("CombineFeature: KeepToolBodies is " + keep + ", but tool " + tool + (keep ? " is gone" : " is still there"));
            return item;
        }

        /// <summary>
        /// Solids moved or turned as they are. The motion comes from their corners, and has to carry every corner and
        /// every face of a solid onto one it has afterwards. One step for each different motion.
        /// </summary>
        public static List<JObj> Move(string name, bool suppressed, SolidState before, SolidState after, ICollection<string> named, Func<string> nextId)
        {
            const string what = "MoveFeature";
            if (!new HashSet<string>(before.Bodies).SetEquals(after.Bodies))
                throw new InvalidOperationException(what + ": solids are added or removed");
            var motions = new List<KeyValuePair<double[][], List<string>>>();
            foreach (string body in before.Bodies)
            {
                List<FaceRecord> old = FacesOf(before, body), now = FacesOf(after, body);
                if (Carries(Unmoved, old, now)) continue;
                if (!named.Contains(body)) throw new InvalidOperationException(what + ": body " + body + " has no established replay body name");
                if (!Equal(before.Volumes[body], after.Volumes[body]) || old.Count != now.Count)
                    throw new InvalidOperationException(what + ": body " + body + " doesn't keep its shape");
                bool known = false;
                foreach (KeyValuePair<double[][], List<string>> motion in motions)
                    if (Carries(motion.Key, old, now)) { motion.Value.Add(body); known = true; break; }
                if (known) continue;
                double[][] found = Motion(old, now);
                if (found == null) throw new InvalidOperationException(what + ": no single motion carries the corners and faces of body " + body + " to where they end");
                motions.Add(new KeyValuePair<double[][], List<string>>(found, new List<string> { body }));
            }
            if (motions.Count == 0) throw new InvalidOperationException(what + ": no solid moves");
            var steps = new List<JObj>();
            foreach (KeyValuePair<double[][], List<string>> motion in motions)
            {
                var rows = new JArr();
                for (int i = 0; i < 3; i++)
                {
                    double[] r = motion.Key[i];
                    // The turn stays exact: rounding it would leave it not quite rigid.
                    rows.Add(new JArr(r[0], r[1], r[2], Units.CmToMm(motion.Key[3][i])));
                }
                rows.Add(new JArr(0.0, 0.0, 0.0, 1.0));
                var bodies = new JArr();
                foreach (string body in motion.Value) bodies.Add(body);
                steps.Add(new JObj().Add("id", nextId()).Add("name", steps.Count == 0 ? name : name + " " + (steps.Count + 1))
                    .Add("kind", "move").Add("suppressed", suppressed).Add("bodies", bodies).Add("matrix", rows));
            }
            return steps;
        }

        /// <summary>One solid made larger or smaller by the same factor in every direction, about one point.</summary>
        public static JObj Scale(string id, string name, bool suppressed, SolidState before, SolidState after, ICollection<string> named)
        {
            const string what = "Scale";
            string body = Changed(what, before, after);
            double old = before.Volumes[body], now;
            if (!after.Volumes.TryGetValue(body, out now) || !(old > 0) || !(now > 0)) throw new InvalidOperationException(what + ": body " + body + " is gone");
            double factor = Math.Pow(now / old, 1.0 / 3);
            List<FaceRecord> from = FacesOf(before, body), to = FacesOf(after, body);
            double[] point = null, moved = null;
            for (int i = 0; i < from.Count && i < to.Count && point == null; i++)
                if (from[i].Corners.Count > 0 && from[i].Corners.Count == to[i].Corners.Count) { point = from[i].Corners[0]; moved = to[i].Corners[0]; }
            if (point == null) throw new InvalidOperationException(what + ": body " + body + " has no corner to measure from");
            var origin = new double[3];
            for (int i = 0; i < 3; i++) origin[i] = (moved[i] - factor * point[i]) / (1 - factor);
            var larger = new List<FaceRecord>();
            foreach (FaceRecord face in from)
            {
                var one = new FaceRecord { Kind = face.Kind, Radius = face.Radius * factor, Second = face.Kind == "torus" ? face.Second * factor : face.Second,
                    Point = face.Point == null ? null : About(origin, factor, face.Point), Direction = face.Direction, Area = face.Area * factor * factor };
                foreach (double[] corner in face.Corners) one.Corners.Add(About(origin, factor, corner));
                larger.Add(one);
            }
            if (!Carries(Unmoved, larger, to)) throw new InvalidOperationException(what + ": the faces of body " + body + " are not all scaled by one factor about one point");
            RequireNamed(what, body, named);
            return new JObj().Add("id", id).Add("name", name).Add("kind", "scale").Add("suppressed", suppressed)
                .Add("parameters", new JObj().Add("bodies", new JArr(body)).Add("factor", Units.Clean(factor))
                    .Add("origin", Units.Point3Mm(origin[0], origin[1], origin[2])));
        }

        private static double[] About(double[] origin, double factor, double[] p)
        {
            return new[] { origin[0] + factor * (p[0] - origin[0]), origin[1] + factor * (p[1] - origin[1]), origin[2] + factor * (p[2] - origin[2]) };
        }

        // Three rows of a rotation, then the shift.
        private static readonly double[][] Unmoved = { new[] { 1.0, 0, 0 }, new[] { 0.0, 1, 0 }, new[] { 0.0, 0, 1 }, new[] { 0.0, 0, 0 } };

        private static double[] Turned(double[][] motion, double[] v)
        {
            return new[] { Geo.Dot(motion[0], v), Geo.Dot(motion[1], v), Geo.Dot(motion[2], v) };
        }

        private static double[] Moved(double[][] motion, double[] p)
        {
            double[] v = Turned(motion, p);
            return new[] { v[0] + motion[3][0], v[1] + motion[3][1], v[2] + motion[3][2] };
        }

        private static bool Carries(double[][] motion, IList<FaceRecord> old, IList<FaceRecord> now)
        {
            if (old.Count != now.Count) return false;
            var used = new HashSet<FaceRecord>();
            foreach (FaceRecord face in old)
            {
                var moved = new FaceRecord { Kind = face.Kind, Radius = face.Radius, Second = face.Second,
                    Point = face.Point == null ? null : Moved(motion, face.Point),
                    Direction = face.Direction == null ? null : Turned(motion, face.Direction) };
                foreach (double[] corner in face.Corners) moved.Corners.Add(Moved(motion, corner));
                FaceRecord match = null;
                foreach (FaceRecord other in now)
                    if (!used.Contains(other) && FaceChanges.Same(moved, other) && Equal(face.Area, other.Area) && SameCorners(moved.Corners, other.Corners)) { match = other; break; }
                if (match == null) return false;
                used.Add(match);
            }
            return true;
        }

        private static bool SameCorners(IList<double[]> a, IList<double[]> b)
        {
            if (a.Count != b.Count) return false;
            foreach (double[] corner in a)
            {
                bool found = false;
                foreach (double[] other in b) if (Geo.Close(corner, other, Length)) { found = true; break; }
                if (!found) return false;
            }
            return true;
        }

        // The corners are taken in the order the faces list them; the caller's check of all faces catches any other order.
        private static double[][] Motion(IList<FaceRecord> old, IList<FaceRecord> now)
        {
            var from = new List<double[]>();
            var to = new List<double[]>();
            for (int i = 0; i < old.Count; i++)
            {
                if (old[i].Corners.Count != now[i].Corners.Count) return null;
                from.AddRange(old[i].Corners);
                to.AddRange(now[i].Corners);
            }
            if (from.Count == 0) return null;
            var shift = new[] { Unmoved[0], Unmoved[1], Unmoved[2], Less(to[0], from[0]) };
            if (Carries(shift, old, now)) return shift;
            // The two corners that give the longest base and the widest triangle.
            int second = 0, third = 0;
            for (int i = 1; i < from.Count; i++) if (Size(Less(from[i], from[0])) > Size(Less(from[second], from[0]))) second = i;
            double[] along = Less(from[second], from[0]);
            for (int i = 1; i < from.Count; i++)
                if (Size(Geo.Cross(Less(from[i], from[0]), along)) > Size(Geo.Cross(Less(from[third], from[0]), along))) third = i;
            double[][] a = Frame(from[0], from[second], from[third]), b = Frame(to[0], to[second], to[third]);
            if (a == null || b == null) return null;
            var motion = new double[4][];
            for (int i = 0; i < 3; i++)
            {
                motion[i] = new double[3];
                for (int j = 0; j < 3; j++) motion[i][j] = b[0][i] * a[0][j] + b[1][i] * a[1][j] + b[2][i] * a[2][j];
            }
            motion[3] = Less(to[0], Turned(motion, from[0]));
            return Carries(motion, old, now) ? motion : null;
        }

        private static double[][] Frame(double[] p, double[] q, double[] r)
        {
            double[] x = Less(q, p);
            if (Size(x) <= Length) return null;
            x = Geo.Normalize(x);
            double[] z = Geo.Cross(x, Less(r, p));
            if (Size(z) <= Length) return null;
            z = Geo.Normalize(z);
            return new[] { x, Geo.Normalize(Geo.Cross(z, x)), z };
        }
    }
}
