using System;
using System.Collections.Generic;
using System.Globalization;
namespace Dutchman.Export
{
    public static class AssemblyPlacement
    {
        public static double[] Identity() { return new double[] { 1,0,0,0, 0,1,0,0, 0,0,1,0 }; }

        public static double[] Compose(double[] parent, double[] child)
        {
            var result = new double[12];
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                {
                    for (int k = 0; k < 3; k++) result[r*4+c] += parent[r*4+k] * child[k*4+c];
                    if (c == 3) result[r*4+c] += parent[r*4+3];
                }
            return result;
        }

        // Proxy geometry is in the owning definition's space. Only points translate.
        public static void ConstraintWorld(ConstraintEntity entity, double[] world, string path)
        {
            if (entity == null) return;
            entity.Point = Transform(world, entity.Point, true);
            entity.Dir = Transform(world, entity.Dir, false);
            Qualify(entity, path);
        }

        private static void Qualify(ConstraintEntity entity, string path)
        {
            if (entity.Occurrence == null || path.Length == 0) return;
            entity.Occurrence = entity.Occurrence == ConstraintEntity.Design ? path : path + "/" + entity.Occurrence;
        }

        /// <summary>
        /// Moves geometry read in a subassembly's own document to where one flexible placement has it: into the
        /// part it is on, and out again where that part stands. <paramref name="stands"/> gives an occurrence's
        /// placement in the whole assembly, or null. Without the part's placement the operand becomes unknown.
        /// </summary>
        public static void Relocate(ConstraintEntity entity, string path, Func<string, double[]> stands)
        {
            if (entity == null || entity.Occurrence == null) return;
            bool own = entity.Occurrence == ConstraintEntity.Design;
            double[] from = own ? Identity() : entity.Placement;
            Qualify(entity, path);
            double[] to = entity.Occurrence == ConstraintEntity.Design ? Identity() : stands(entity.Occurrence);
            if (from == null || to == null) { entity.Occurrence = null; return; }
            double[] move = Compose(to, Inverse(from));
            entity.Point = Transform(move, entity.Point, true);
            entity.Dir = Transform(move, entity.Dir, false);
        }

        /// <summary>The inverse of a rigid row-major 3x4 placement.</summary>
        public static double[] Inverse(double[] rows)
        {
            var inverse = new double[12];
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++) inverse[r*4+c] = rows[c*4+r];
                for (int k = 0; k < 3; k++) inverse[r*4+3] -= inverse[r*4+k] * rows[k*4+3];
            }
            return inverse;
        }

        /// <summary>Where a placement puts its part, for a note: "at (10, 0, 25) mm".</summary>
        public static string Place(double[] rows)
        {
            if (rows == null) return "at an unknown place";
            return String.Format(CultureInfo.InvariantCulture, "at ({0:0.###}, {1:0.###}, {2:0.###}) mm", rows[3], rows[7], rows[11]);
        }

        private static double[] Transform(double[] matrix, double[] value, bool point)
        {
            if (value == null) return null;
            var result = new double[3];
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++) result[r] += matrix[r*4+c] * value[c];
                if (point) result[r] += matrix[r*4+3];
            }
            return result;
        }

        // Inventor Matrix.Cell is one-based row,column. Only translation is in cm.
        public static double[] Rows(Func<int, int, double> cell)
        {
            var rows = new double[12];
            for (int r = 1; r <= 3; r++)
                for (int c = 1; c <= 4; c++)
                {
                    double v = cell(r, c);
                    if (Double.IsNaN(v) || Double.IsInfinity(v)) throw new ArgumentException("non-finite occurrence matrix");
                    rows[(r-1)*4+c-1] = c == 4 ? v*10 : v;
                }
            double det = rows[0]*(rows[5]*rows[10]-rows[6]*rows[9])
                - rows[1]*(rows[4]*rows[10]-rows[6]*rows[8])
                + rows[2]*(rows[4]*rows[9]-rows[5]*rows[8]);
            if (det < 0) throw new InvalidOperationException("mirrored occurrence matrix requires body reflection; only resolved mirrored documents with rigid placements are supported");
            for (int a = 0; a < 3; a++)
                for (int b = 0; b < 3; b++)
                {
                    double dot = 0;
                    for (int c = 0; c < 3; c++) dot += rows[a*4+c] * rows[b*4+c];
                    if (Math.Abs(dot - (a == b ? 1 : 0)) > 1e-8)
                        throw new InvalidOperationException("non-rigid occurrence matrix (scale, shear, or singular placement)");
                }
            return rows;
        }
    }
}

namespace Dutchman.Export
{
    /// <summary>
    /// The placed parts of an assembly, and which of them move as one. SolidCraft gets the parts without their
    /// subassemblies, so what a subassembly holds together is held by rigid joints there.
    /// </summary>
    public sealed class AssemblyMembers
    {
        private sealed class Tie { public string Name; public string One; public string Two; }

        private readonly Func<string, bool> flexible;
        private readonly Dictionary<string, double[]> worlds = new Dictionary<string, double[]>();
        private readonly Dictionary<string, List<string>> bodies = new Dictionary<string, List<string>>();
        private readonly HashSet<string> absent = new HashSet<string>();
        private readonly HashSet<string> still = new HashSet<string>();
        private readonly Dictionary<string, JObj> parts = new Dictionary<string, JObj>();
        private readonly List<Tie> ties = new List<Tie>();
        private readonly Dictionary<string, string> groups = new Dictionary<string, string>(); // part to the first part of its rigid group

        /// <summary>
        /// Reads the occurrence tree of the model. It also sets "grounded" on every part to whether the part is
        /// fixed in the whole assembly: a part grounded in a subassembly that itself moves is not.
        /// </summary>
        public AssemblyMembers(JArr occurrences, Func<string, bool> isFlexible)
        {
            flexible = isFlexible;
            foreach (string part in Walk(occurrences, "", AssemblyPlacement.Identity(), false)) still.Add(part);
            foreach (KeyValuePair<string, JObj> part in parts) part.Value.Add("grounded", still.Contains(part.Key));
        }

        // Returns the parts that are fixed to the frame these occurrences are placed in.
        private List<string> Walk(JArr items, string path, double[] world, bool rigid)
        {
            var held = new List<string>();
            foreach (JObj item in items)
            {
                string name = path.Length == 0 ? (string)item.Get("name") : path + "/" + (string)item.Get("name");
                var local = item.Get("matrix_mm") as double[];
                if (Object.Equals(item.Get("suppressed"), true) || local == null) { absent.Add(name); continue; }
                double[] stands = AssemblyPlacement.Compose(world, local);
                worlds[name] = stands;
                var children = item.Get("children") as JArr;
                List<string> body;
                if (children != null) body = Walk(children, name, stands, rigid || !flexible(name));
                else
                {
                    body = new List<string>();
                    if (item.Get("document") != null) { body.Add(name); parts[name] = item; }
                    else absent.Add(name);
                }
                bodies[name] = body;
                if (rigid || Object.Equals(item.Get("grounded"), true)) { held.AddRange(body); continue; }
                for (int i = 0; i < body.Count; i++)
                {
                    groups[body[i]] = body[0];
                    if (i > 0) ties.Add(new Tie { Name = name + (i == 1 ? " (rigid)" : " (rigid " + i + ")"), One = body[0], Two = body[i] });
                }
            }
            return held;
        }

        /// <summary>Whether a part is fixed in the whole assembly.</summary>
        public bool Fixed(string part) { return still.Contains(part); }

        /// <summary>Where an occurrence stands in the whole assembly, or null.</summary>
        public double[] Stands(string path)
        {
            double[] world;
            return worlds.TryGetValue(path, out world) ? world : null;
        }

        /// <summary>
        /// Names the placed part an operand moves with, in place of a subassembly. Returns why there is none, or null.
        /// </summary>
        public string Resolve(ConstraintEntity entity)
        {
            if (entity == null || String.IsNullOrEmpty(entity.Occurrence)) return null; // the mapper names an unread one
            string name = entity.Occurrence;
            if (entity.PathUnread)
                foreach (string other in worlds.Keys)
                    if (other.EndsWith("/" + name, StringComparison.Ordinal))
                        return "is on " + name + ", and which of several components of that name could not be read";
            List<string> body;
            if (bodies.TryGetValue(name, out body) && body.Count > 0) { entity.Occurrence = body[0]; return null; }
            if (absent.Contains(name)) return "is on " + name + ", which is suppressed or was not exported";
            foreach (string gone in absent)
                if (name.StartsWith(gone + "/", StringComparison.Ordinal)) return "is on " + name + ", whose subassembly is suppressed or was not exported";
            if (body != null) return "is on the subassembly " + name + " itself, which has no part fixed to it";
            return "is on " + name + ", which is not among the exported components";
        }

        /// <summary>Holds a pattern's copy to the component it was made from.</summary>
        public void Follow(string pattern, string seed, string copy)
        {
            List<string> one, two;
            if (!bodies.TryGetValue(seed, out one) || !bodies.TryGetValue(copy, out two) || one.Count == 0 || two.Count == 0) return;
            string first, second;
            if (groups.TryGetValue(one[0], out first) && groups.TryGetValue(two[0], out second) && first == second) return;
            ties.Add(new Tie { Name = pattern + " (" + copy + ")", One = one[0], Two = two[0] });
        }

        /// <summary>Adds the rigid joints that hold parts together. Two parts that are both fixed need none.</summary>
        public void AddTies(JArr joints)
        {
            foreach (Tie tie in ties)
            {
                if (tie.One == tie.Two || (still.Contains(tie.One) && still.Contains(tie.Two))) continue;
                double[] m = worlds[tie.One];
                joints.Add(new JObj().Add("name", tie.Name).Add("type", "rigid").Add("as_built", true)
                    .Add("a", Frame(tie.One, m)).Add("b", Frame(tie.Two, m)));
            }
        }

        private static JObj Frame(string part, double[] m)
        {
            return new JObj().Add("occurrence", part).Add("point", new JArr(m[3], m[7], m[11]))
                .Add("x", new JArr(m[0], m[4], m[8])).Add("z", new JArr(m[2], m[6], m[10]));
        }
    }

    public static class AssemblyRepresentation
    {
        /// <summary>
        /// Says which representation was exported and names the others. <paramref name="kind"/> is "design view",
        /// "positional", or "level of detail". Null when there is nothing to choose between.
        /// </summary>
        public static string Note(string kind, string active, IEnumerable<string> all)
        {
            var others = new List<string>();
            foreach (string name in all)
                if (!String.Equals(name, active, StringComparison.OrdinalIgnoreCase)) others.Add(name);
            if (others.Count == 0) return null;
            return "Exported with the active " + kind + " representation, " + (String.IsNullOrEmpty(active) ? "(name unreadable)" : active)
                + "; not exported: " + String.Join(", ", others.ToArray());
        }
    }

    public static class AssemblyFeature
    {
        /// <summary>A hole, cut, or other feature made in the assembly itself shapes placed parts, not their files,
        /// so the parts arrive without it. Name it, so the difference has a cause.</summary>
        public static string Refusal(string path, string name, IList<string> cut = null)
        {
            return (path.Length == 0 ? name : path + "/" + name)
                + ": assembly feature is not translated; the parts arrive without it"
                + (cut == null || cut.Count == 0 ? "" : ": " + String.Join(", ", new List<string>(cut).ToArray()));
        }
    }

    public static class AssemblyVolume
    {
        // Same relative tolerance as the part mass validator. Rigid placement preserves volume.
        // Inventor leaves reference components out of an assembly's mass; excluded holds their paths.
        public static void Validate(JObj documents, JArr occurrences, double expectedMm3, ICollection<string> excluded = null)
        {
            double actual = Total(documents, occurrences, "", excluded ?? new string[0]);
            if (Double.IsNaN(expectedMm3) || Double.IsInfinity(expectedMm3) || expectedMm3 < 0 ||
                Math.Abs(actual - expectedMm3) > 1e-4 * Math.Max(Math.Abs(expectedMm3), 1e-12))
                throw new InvalidOperationException(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "assembly volume mismatch: exported {0:F6} mm3, Inventor {1:F6} mm3 (relative tolerance 0.0001)", actual, expectedMm3));
        }

        private static double Total(JObj documents, JArr occurrences, string path, ICollection<string> excluded)
        {
            double total = 0;
            foreach (JObj item in occurrences)
            {
                if (Object.Equals(item.Get("suppressed"), true)) continue;
                string name = (path.Length == 0 ? "" : path + "/") + (string)item.Get("name");
                if (excluded.Contains(name)) continue;
                var children = item.Get("children") as JArr;
                if (children != null) { total += Total(documents, children, name, excluded); continue; }
                var document = documents.Get((string)item.Get("document")) as JObj;
                if (document == null) throw new InvalidOperationException("assembly volume: missing referenced document");
                var bodies = document.Get("bodies") as JArr;
                if (bodies == null) throw new InvalidOperationException("assembly volume: missing part bodies");
                foreach (JObj body in bodies)
                {
                    if (!(body.Get("volume_mm3") is double)) throw new InvalidOperationException("assembly volume: missing numeric part volume");
                    double volume = (double)body.Get("volume_mm3");
                    if (Double.IsNaN(volume) || Double.IsInfinity(volume) || volume < 0)
                        throw new InvalidOperationException("assembly volume: invalid part volume");
                    total += volume;
                }
            }
            if (Double.IsNaN(total) || Double.IsInfinity(total)) throw new InvalidOperationException("assembly volume: non-finite total");
            return total;
        }
    }
}
