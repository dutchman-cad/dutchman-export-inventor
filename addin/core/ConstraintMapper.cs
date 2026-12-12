using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>One geometric operand of an assembly constraint, already in assembly space (mm).</summary>
    public sealed class ConstraintEntity
    {
        /// <summary>"plane", "axis" (line, cylinder axis or circle normal through its centre), "point", or a description of anything else.</summary>
        public string Kind;
        public double[] Point;
        public double[] Dir;
        /// <summary>Top-level occurrence that owns the entity; null when it belongs to the assembly itself.</summary>
        public string Occurrence;
        public string Description;
    }

    /// <summary>One active assembly constraint: Inventor type name plus its two operands.</summary>
    public sealed class ConstraintRecord
    {
        public string Name;
        /// <summary>Mate, Flush, Insert, Angle, Tangent, or any other Inventor constraint type name.</summary>
        public string Type;
        /// <summary>Inventor AngleConstraint.SolutionType, or null when it could not be read.</summary>
        public string AngleSolutionType;
        public ConstraintEntity A;
        public ConstraintEntity B;
    }

    /// <summary>
    /// Maps Inventor assembly constraints onto the shared "joint" kind. Joints are emitted as-built:
    /// the occurrence placement already carries the offset and solution, so the joint only records
    /// the remaining freedom. Anything not mapped exactly is refused by constraint name.
    /// </summary>
    public static class ConstraintMapper
    {
        private const double Tol = 1e-4;

        public static void Map(IList<ConstraintRecord> records, JArr joints, IList<string> refusals)
        {
            var pairs = new List<string>();
            var groups = new Dictionary<string, List<ConstraintRecord>>();
            foreach (ConstraintRecord r in records)
            {
                string unsupported = UnsupportedType(r);
                if (unsupported != null) { refusals.Add(unsupported); continue; }
                string why = Operands(r);
                if (why != null) { refusals.Add(r.Name + ": " + r.Type + " constraint " + why); continue; }
                string a = r.A.Occurrence, b = r.B.Occurrence;
                string key = String.CompareOrdinal(a, b) <= 0 ? a + "\n" + b : b + "\n" + a;
                List<ConstraintRecord> list;
                if (!groups.TryGetValue(key, out list)) { list = new List<ConstraintRecord>(); groups.Add(key, list); pairs.Add(key); }
                list.Add(r);
            }
            foreach (string key in pairs)
            {
                List<ConstraintRecord> list = groups[key];
                string refusal;
                JObj joint = list.Count == 1 ? Single(list[0], out refusal) : Combine(list, out refusal);
                if (joint != null) joints.Add(joint);
                else refusals.Add(refusal);
            }
        }

        private static string UnsupportedType(ConstraintRecord r)
        {
            switch (r.Type)
            {
                case "Mate": case "Flush": case "Insert": return null;
                case "Angle": return AngleRefusal(r);
                case "Tangent": return r.Name + ": Tangent assembly constraint requires surface contact with inside/outside tangency; SolidCraft 0.61 has no tangent joint relation and is not replaced by a rigid joint; suppress this constraint in an export copy with the desired stored placements";
                default: return r.Name + ": " + r.Type + " assembly constraint is not supported";
            }
        }

        private static string AngleRefusal(ConstraintRecord r)
        {
            string solution = String.IsNullOrEmpty(r.AngleSolutionType) ? "unreadable SolutionType" : r.AngleSolutionType;
            return r.Name + ": Angle constraint (solution type: " + solution
                + ") has no exact angle mate mapping; SolidCraft 0.61 exposes only a tilt from mated origins, without a directed/undirected mode, or reference vector; suppress this constraint in an export copy with the desired stored placements";
        }

        private static string Operands(ConstraintRecord r)
        {
            if (r.A == null || r.B == null) return "has an operand that could not be read";
            if (r.A.Occurrence == null || r.B.Occurrence == null)
                return "is not between two top-level occurrences (assembly origin or nested component operand)";
            if (r.A.Occurrence == r.B.Occurrence) return "joins an occurrence to itself";
            return null;
        }

        private static string KindsOf(ConstraintRecord r)
        {
            return (r.A.Description ?? r.A.Kind) + " / " + (r.B.Description ?? r.B.Kind);
        }

        private static JObj Single(ConstraintRecord r, out string refusal)
        {
            refusal = null;
            string type = JointType(r, out refusal);
            if (type == null) return null;
            return Joint(r.Name, type, r.A, r.B);
        }

        /// <summary>The joint type one constraint leaves, or null with a refusal text.</summary>
        private static string JointType(ConstraintRecord r, out string refusal)
        {
            refusal = null;
            string kinds = r.A.Kind + "/" + r.B.Kind;
            switch (r.Type)
            {
                case "Mate":
                case "Flush":
                    if (r.A.Kind == "plane" && r.B.Kind == "plane")
                    {
                        if (!Parallel(r.A.Dir, r.B.Dir)) { refusal = r.Name + ": " + r.Type + " between non-parallel planes (" + KindsOf(r) + ") is not a planar joint"; return null; }
                        return "planar";
                    }
                    if (r.A.Kind == "axis" && r.B.Kind == "axis")
                    {
                        if (!Coaxial(r.A, r.B)) { refusal = r.Name + ": " + r.Type + " between axes that are not coaxial (" + KindsOf(r) + ") has no joint mapping"; return null; }
                        return "cylindrical";
                    }
                    if (r.A.Kind == "point" && r.B.Kind == "point")
                    {
                        if (Dist(r.A.Point, r.B.Point) > Tol) { refusal = r.Name + ": " + r.Type + " between points with an offset has no joint mapping"; return null; }
                        return "ball";
                    }
                    refusal = r.Name + ": " + r.Type + " between " + kinds + " (" + KindsOf(r) + ") has no joint mapping";
                    return null;
                case "Insert":
                    if (r.A.Kind == "axis" && r.B.Kind == "axis" && Coaxial(r.A, r.B)) return "revolute";
                    refusal = r.Name + ": Insert operands are not coaxial circular edges (" + KindsOf(r) + ")";
                    return null;
                case "Angle":
                    refusal = AngleRefusal(r);
                    return null;
                case "Tangent":
                    refusal = r.Name + ": Tangent assembly constraint requires surface contact with inside/outside tangency; SolidCraft 0.61 has no tangent joint relation and is not replaced by a rigid joint; suppress this constraint in an export copy with the desired stored placements";
                    return null;
                default:
                    refusal = r.Name + ": " + r.Type + " assembly constraint is not supported";
                    return null;
            }
        }

        private static JObj Combine(List<ConstraintRecord> list, out string refusal)
        {
            refusal = null;
            var names = new List<string>();
            foreach (ConstraintRecord r in list) names.Add(r.Name);
            string all = String.Join(", ", names.ToArray());
            if (list.Count == 2)
            {
                string r1, r2;
                string t1 = JointType(list[0], out r1), t2 = JointType(list[1], out r2);
                if (t1 == null) { refusal = r1; return null; }
                if (t2 == null) { refusal = r2; return null; }
                // Coaxial cylinder plus a planar mate square to its axis leaves only rotation.
                ConstraintRecord cyl = t1 == "cylindrical" ? list[0] : (t2 == "cylindrical" ? list[1] : null);
                ConstraintRecord pln = t1 == "planar" ? list[0] : (t2 == "planar" ? list[1] : null);
                if (cyl != null && pln != null && Parallel(cyl.A.Dir, pln.A.Dir))
                    return Joint(cyl.Name + "+" + pln.Name, "revolute", cyl.A, cyl.B);
            }
            refusal = all + ": " + list.Count + " constraints between " + list[0].A.Occurrence + " and " + list[0].B.Occurrence
                + " do not combine into one supported joint; refused so no restriction is dropped";
            return null;
        }

        private static JObj Joint(string name, string type, ConstraintEntity a, ConstraintEntity b)
        {
            // Point mates leave rotations free and have no operand direction.
            double[] z = type == "ball" ? new[] { 0.0, 0, 1 } : Unit(a.Dir);
            double[] x = Perpendicular(z);
            return new JObj().Add("name", name).Add("type", type).Add("as_built", true)
                .Add("a", Frame(a.Occurrence, a.Point, x, z)).Add("b", Frame(b.Occurrence, a.Point, x, z));
        }

        private static JObj Frame(string occurrence, double[] p, double[] x, double[] z)
        {
            return new JObj().Add("occurrence", occurrence)
                .Add("point", new JArr(p[0], p[1], p[2])).Add("x", new JArr(x[0], x[1], x[2])).Add("z", new JArr(z[0], z[1], z[2]));
        }

        public static double[] Unit(double[] v)
        {
            double n = Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
            if (n < 1e-12 || Double.IsNaN(n) || Double.IsInfinity(n)) throw new ArgumentException("zero or non-finite constraint direction");
            return new[] { v[0] / n, v[1] / n, v[2] / n };
        }

        public static double[] Perpendicular(double[] z)
        {
            double ax = Math.Abs(z[0]), ay = Math.Abs(z[1]), az = Math.Abs(z[2]);
            double[] h = ax <= ay && ax <= az ? new[] { 1.0, 0, 0 } : (ay <= az ? new[] { 0, 1.0, 0 } : new[] { 0, 0, 1.0 });
            double[] c = { z[1] * h[2] - z[2] * h[1], z[2] * h[0] - z[0] * h[2], z[0] * h[1] - z[1] * h[0] };
            return Unit(c);
        }

        private static bool Parallel(double[] u, double[] v)
        {
            double[] a = Unit(u), b = Unit(v);
            return Math.Abs(Math.Abs(a[0] * b[0] + a[1] * b[1] + a[2] * b[2]) - 1) < 1e-6;
        }

        private static bool Coaxial(ConstraintEntity a, ConstraintEntity b)
        {
            if (!Parallel(a.Dir, b.Dir)) return false;
            double[] d = Unit(a.Dir);
            double[] w = { b.Point[0] - a.Point[0], b.Point[1] - a.Point[1], b.Point[2] - a.Point[2] };
            double t = w[0] * d[0] + w[1] * d[1] + w[2] * d[2];
            double[] perp = { w[0] - t * d[0], w[1] - t * d[1], w[2] - t * d[2] };
            return Math.Sqrt(perp[0] * perp[0] + perp[1] * perp[1] + perp[2] * perp[2]) < Tol;
        }

        private static double Dist(double[] p, double[] q)
        {
            double s = 0;
            for (int i = 0; i < 3; i++) s += (p[i] - q[i]) * (p[i] - q[i]);
            return Math.Sqrt(s);
        }
    }
}
