using System;
using System.Collections.Generic;
using System.Globalization;

namespace Dutchman.Export
{
    /// <summary>One geometric operand of an assembly constraint, already in assembly space (mm).</summary>
    public sealed class ConstraintEntity
    {
        /// <summary>The Occurrence of geometry that belongs to the assembly itself, such as its origin planes.</summary>
        public const string Design = "";

        /// <summary>"plane", "axis" (line, cylinder axis or circle normal through its centre), "point", "sphere", or a description of anything else.</summary>
        public string Kind;
        public double[] Point;
        public double[] Dir;
        /// <summary>Radius in mm of a cylinder or sphere; 0 for anything without one.</summary>
        public double Radius;
        /// <summary>The occurrence that owns the entity, with its path; Design when the assembly itself owns it; null when unknown.</summary>
        public string Occurrence;
        /// <summary>True when only the occurrence's own name could be read, not the subassemblies above it.</summary>
        public bool PathUnread;
        /// <summary>Where the owning occurrence stands in the space Point and Dir were read in; null when not read.</summary>
        public double[] Placement;
        public string Description;
    }

    /// <summary>The limits of a constraint, in mm or degrees. An end that is switched off is null.</summary>
    public sealed class RelationLimits
    {
        public double? Min;
        public double? Max;
        public double? Rest;

        /// <summary>
        /// Reads a ConstraintLimits object. Null when nothing is switched on. Throws when the object can't be
        /// read, so an unknown limit is never taken for none.
        /// </summary>
        public static RelationLimits Read(object source, bool angular)
        {
            double scale = angular ? 180 / Math.PI : 10;
            var limits = new RelationLimits {
                Min = End(source, scale, "Minimum"),
                Max = End(source, scale, "Maximum"),
                Rest = End(source, scale, "RestingPosition") };
            return limits.Min == null && limits.Max == null && limits.Rest == null ? null : limits;
        }

        private static double? End(object source, double scale, string name)
        {
            object on = ThreadChamferCompatibility.Read("limits", source, name + "Enabled", name + "LimitEnabled", "Is" + name + "Enabled");
            if (!Convert.ToBoolean(on)) return null;
            object value = ThreadChamferCompatibility.Read("limits", source, name, name + "Limit", name + "Value");
            if (!(value is double)) value = EdgeCompatibility.Property(value, "Value");
            double number = Convert.ToDouble(value) * scale;
            if (Double.IsNaN(number) || Double.IsInfinity(number)) throw new InvalidOperationException("limits: " + name + " is not a number");
            return number;
        }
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
        /// <summary>The constraint's current offset in mm or angle in degrees; null when it could not be read.</summary>
        public double? Value;
        public RelationLimits Limits;
        /// <summary>An Insert whose rotation is locked.</summary>
        public bool LockRotation;
        /// <summary>
        /// A rotation constraint's number: turns of the second part for each turn of the first, or mm of travel for
        /// each turn. Null when it could not be read.
        /// </summary>
        public double? Ratio;
        /// <summary>
        /// Whether both parts of a rotation constraint move along the directions of their operands, or one of them
        /// against. Null while that is not known; the constraint is then named, not guessed.
        /// </summary>
        public bool? SameWay;
    }

    /// <summary>Which way Inventor's number counts, told from where the parts stand.</summary>
    public struct Sense
    {
        /// <summary>1 when Inventor counts along our axis, -1 against it, 0 when the parts don't show it.</summary>
        public int Sign;
        /// <summary>The measured value in our count, moved by whole turns into the limits.</summary>
        public double Value;

        /// <summary>
        /// <paramref name="at"/> is measured along our axis, the limits and <paramref name="stated"/> are Inventor's.
        /// <paramref name="period"/> is 360 for an angle and 0 for a length.
        /// </summary>
        public static Sense Of(double at, double low, double high, double? stated, double period, double tolerance)
        {
            double plus, minus;
            bool plusFits = Fit(at, low, high, period, tolerance, out plus);
            bool minusFits = Fit(-at, low, high, period, tolerance, out minus);
            var along = new Sense { Sign = 1, Value = plus };
            var against = new Sense { Sign = -1, Value = -minus };
            var unknown = new Sense { Sign = 0, Value = at };
            if (plusFits != minusFits) return plusFits ? along : against;
            if (!plusFits) return unknown;
            if (Math.Abs(low + high) <= tolerance) return along; // both directions have the same limits
            if (stated == null) return unknown;
            bool same = Close(at, stated.Value, period, tolerance), opposite = Close(-at, stated.Value, period, tolerance);
            if (same == opposite) return unknown;
            return same ? along : against;
        }

        private static bool Fit(double value, double low, double high, double period, double tolerance, out double inside)
        {
            inside = period > 0 ? value + period * Math.Ceiling((low - tolerance - value) / period) : value;
            return inside >= low - tolerance && inside <= high + tolerance;
        }

        /// <summary>Whether two values are equal, whole turns aside.</summary>
        public static bool Close(double a, double b, double period, double tolerance)
        {
            double apart = a - b;
            if (period > 0) apart -= period * Math.Round(apart / period);
            return Math.Abs(apart) <= tolerance;
        }

        /// <summary>Inventor's limits in our count. The value the part stands at is always inside.</summary>
        public JArr Limits(double low, double high)
        {
            double a = Sign < 0 ? -high : low, b = Sign < 0 ? -low : high;
            return new JArr(Math.Min(a, Value), Math.Max(b, Value));
        }
    }

    /// <summary>
    /// Maps Inventor assembly constraints onto the shared "joint" kind. Every joint is built from where the
    /// two parts stand: its two frames already meet, with the measured gap or angle as the joint's own
    /// number, so solving it moves nothing. Anything not mapped exactly is refused by constraint name.
    /// </summary>
    public static class ConstraintMapper
    {
        private const double Tol = 1e-4;        // mm
        private const double AngleTol = 1e-3;   // degrees

        public static void Map(IList<ConstraintRecord> records, JArr joints, IList<string> refusals, IList<string> notes = null)
        {
            if (notes == null) notes = new List<string>();
            var pairs = new List<string>();
            var groups = new Dictionary<string, List<ConstraintRecord>>();
            foreach (ConstraintRecord r in records)
            {
                if (MotionLinks.Handles(r)) continue; // they tie joints, which have to be there first
                string why = UnsupportedType(r) ?? Operands(r);
                if (why != null) { refusals.Add(r.Name + ": " + r.Type + " constraint " + why); continue; }
                string a = r.A.Occurrence, b = r.B.Occurrence;
                string key = String.CompareOrdinal(a, b) <= 0 ? a + "\n" + b : b + "\n" + a;
                List<ConstraintRecord> list;
                if (!groups.TryGetValue(key, out list)) { list = new List<ConstraintRecord>(); groups.Add(key, list); pairs.Add(key); }
                list.Add(r);
            }
            foreach (string key in pairs) Pair(groups[key], joints, refusals, notes);
        }

        /// <summary>Why a kind has no counterpart, or null for one that is mapped from its operands.</summary>
        private static string UnsupportedType(ConstraintRecord r)
        {
            switch (r.Type)
            {
                case "Mate": case "Flush": case "Insert": case "Angle": case "Tangent": return null;
                case "Transitional":
                    return "is not supported: SolidCraft has no relation that keeps a face in contact with a chain of faces";
            }
            if (r.Type != null && r.Type.IndexOf("Symmetr", StringComparison.OrdinalIgnoreCase) >= 0)
                return "is not supported: SolidCraft has no relation that mirrors one part's place across a plane";
            return "is not supported";
        }

        private static string Operands(ConstraintRecord r)
        {
            if (r.A == null || r.B == null) return "has an operand that could not be read";
            if (r.A.Occurrence == null || r.B.Occurrence == null)
                return "is not between two known occurrences (top-level or nested)";
            if (r.A.Occurrence == r.B.Occurrence) return "joins an occurrence to itself, or to a subassembly it moves with";
            return null;
        }

        private static string KindsOf(ConstraintRecord r)
        {
            return (r.A.Description ?? r.A.Kind) + " / " + (r.B.Description ?? r.B.Kind);
        }

        private static void Pair(List<ConstraintRecord> list, JArr joints, IList<string> refusals, IList<string> notes)
        {
            string first = list[0].A.Occurrence;
            var left = new List<ConstraintRecord>();
            foreach (ConstraintRecord r in list)
            {
                // The same part on side A throughout, so gaps and turns of several constraints add up.
                if (r.A.Occurrence != first) { ConstraintEntity swap = r.A; r.A = r.B; r.B = swap; }
                string why = Misfit(r);
                if (why != null) refusals.Add(r.Name + ": " + r.Type + " constraint " + why);
                else left.Add(r);
            }
            // A hinge first: an Insert, or a coaxial mate with a face mate square to it.
            ConstraintRecord axis = left.Find(IsInsert) ?? left.Find(IsCoaxial);
            if (axis != null)
            {
                left.Remove(axis);
                ConstraintRecord face = IsInsert(axis) ? axis : left.Find(r => IsFaces(r) && Parallel(r.A.Dir, axis.A.Dir));
                if (face != null) left.Remove(face);
                ConstraintRecord turn = axis.LockRotation ? null : left.Find(r => r.Type == "Angle" && Ranged(r)
                    && Square(r.A.Dir, axis.A.Dir) && Square(r.B.Dir, axis.A.Dir));
                if (turn != null) left.Remove(turn);
                joints.Add(Hinge(axis, face, turn, notes));
            }
            foreach (ConstraintRecord r in left)
            {
                if (IsInsert(r) || IsCoaxial(r)) { joints.Add(Hinge(r, IsInsert(r) ? r : null, null, notes)); continue; }
                string why;
                JObj joint = One(r, notes, out why);
                if (joint != null) joints.Add(joint);
                else refusals.Add(r.Name + ": " + r.Type + " constraint " + why);
            }
        }

        private static bool IsInsert(ConstraintRecord r) { return r.Type == "Insert"; }
        private static bool IsMate(ConstraintRecord r) { return r.Type == "Mate" || r.Type == "Flush"; }
        private static bool IsCoaxial(ConstraintRecord r) { return IsMate(r) && r.A.Kind == "axis" && r.B.Kind == "axis"; }
        private static bool IsFaces(ConstraintRecord r) { return IsMate(r) && r.A.Kind == "plane" && r.B.Kind == "plane"; }
        private static bool IsPoint(ConstraintEntity e) { return e.Kind == "point" || e.Kind == "sphere"; }
        private static bool Ranged(ConstraintRecord r) { return r.Limits != null && (r.Limits.Min != null || r.Limits.Max != null); }

        /// <summary>
        /// Why a constraint can't come over, or null. This is also where a constraint is compared with the parts:
        /// one that says something else than where they stand would move them.
        /// </summary>
        private static string Misfit(ConstraintRecord r)
        {
            ConstraintEntity a = r.A, b = r.B;
            string kinds = " (" + KindsOf(r) + ")";
            foreach (ConstraintEntity e in new[] { a, b })
            {
                bool directed = e.Kind == "plane" || e.Kind == "axis";
                if (!directed && !IsPoint(e)) return "on " + (e.Description ?? e.Kind) + " has no joint mapping" + kinds;
                if (!Finite(e.Point) || (directed && !Directed(e.Dir))) return "has an operand without a usable position or direction" + kinds;
            }
            if (Ranged(r) && (r.Limits.Min == null || r.Limits.Max == null))
                return "has a limit on one side only, " + Ends(r.Limits, r.Type == "Angle") + "; SolidCraft's limits need both";
            if (Ranged(r) && r.Limits.Min > r.Limits.Max) return "has limits that end before they start";

            if (r.Type == "Insert")
            {
                if (a.Kind != "axis" || b.Kind != "axis" || !Coaxial(a, b)) return "operands are not coaxial circular edges" + kinds;
                return Stands(r, Along(a.Point, b.Point, Unit(a.Dir)));
            }
            if (r.Type == "Angle") return AngleMisfit(r, kinds);
            if (r.Type == "Tangent") return TangentMisfit(r, kinds);

            // Mate and Flush.
            if (IsFaces(r))
            {
                if (!Parallel(a.Dir, b.Dir)) return "between non-parallel planes" + kinds + " is not a planar joint";
                return Stands(r, Along(a.Point, b.Point, Unit(a.Dir)));
            }
            if (Ranged(r)) return "has limits that SolidCraft can't hold between these two" + kinds;
            if (a.Kind == "axis" && b.Kind == "axis")
                return Coaxial(a, b) ? null : "between axes that are not coaxial" + kinds + " has no joint mapping";
            if (IsPoint(a) && IsPoint(b))
                return Dist(a.Point, b.Point) > Tol ? "between points with an offset has no joint mapping" : null;
            ConstraintEntity plane = a.Kind == "plane" ? a : (b.Kind == "plane" ? b : null), other = plane == a ? b : a;
            if (plane != null)
            {
                if (other.Kind == "axis" && !Square(plane.Dir, other.Dir)) return "between a plane and a line that isn't parallel to it" + kinds + " has no joint mapping";
                return Stands(r, Along(plane.Point, other.Point, Unit(plane.Dir)));
            }
            ConstraintEntity line = a.Kind == "axis" ? a : b, point = line == a ? b : a;
            return FromLine(line, point.Point) > Tol ? "between a line and a point off it" + kinds + " has no joint mapping" : null;
        }

        private static string Stands(ConstraintRecord r, double gap)
        {
            // A limited constraint may stand anywhere inside its limits.
            if (r.Value == null || Ranged(r) || Math.Abs(Math.Abs(gap) - Math.Abs(r.Value.Value)) <= Tol) return null;
            return "says " + Number(r.Value.Value) + " mm, but its parts stand " + Number(Math.Abs(gap)) + " mm apart; left out so that nothing moves";
        }

        private static string AngleMisfit(ConstraintRecord r, string kinds)
        {
            if (IsPoint(r.A) || IsPoint(r.B)) return "needs two directions" + kinds;
            if (r.Value == null || Ranged(r)) return null;
            double angle = Between(r.A.Dir, r.B.Dir), stated = Folded(r.Value.Value);
            if (Math.Abs(angle - stated) <= AngleTol || Math.Abs(180 - angle - stated) <= AngleTol) return null;
            return "says " + Number(r.Value.Value) + " degrees, but its parts stand at " + Number(angle) + "; left out so that nothing moves";
        }

        private static string TangentMisfit(ConstraintRecord r, string kinds)
        {
            ConstraintEntity plane = r.A.Kind == "plane" ? r.A : (r.B.Kind == "plane" ? r.B : null), round = plane == r.A ? r.B : r.A;
            if (plane == null || round.Radius <= 0 || round.Kind == "plane")
                return "requires surface contact with inside/outside tangency" + kinds
                    + "; SolidCraft has no tangent joint relation for these, only a cylinder or a sphere on a plane";
            if (Ranged(r)) return "has limits that SolidCraft can't hold between these two" + kinds;
            if (round.Kind == "axis" && !Square(plane.Dir, round.Dir)) return "has a cylinder that isn't parallel to its plane" + kinds;
            double gap = Math.Abs(Along(plane.Point, round.Point, Unit(plane.Dir))), offset = r.Value == null ? 0 : r.Value.Value;
            if (Math.Abs(gap - Math.Abs(round.Radius + offset)) <= Tol || Math.Abs(gap - Math.Abs(round.Radius - offset)) <= Tol) return null;
            return "has surfaces that don't touch where the parts stand" + kinds + "; left out so that nothing moves";
        }

        /// <summary>
        /// The joint about one axis: a cylinder alone, or a hinge when a face fixes the travel. Limits of the face
        /// become limits of the travel, limits of an angle square to the axis become limits of the turn.
        /// </summary>
        private static JObj Hinge(ConstraintRecord axis, ConstraintRecord face, ConstraintRecord turn, IList<string> notes)
        {
            double[] z = Unit(axis.A.Dir), pa = axis.A.Point;
            double gap = 0;
            bool along = Dot(axis.A.Dir, axis.B.Dir) > 0;
            string name = axis.Name;
            if (face == axis) gap = Along(axis.A.Point, axis.B.Point, z);
            else if (face != null)
            {
                name += "+" + face.Name;
                if (Dot(z, face.A.Dir) < 0) z = Times(z, -1);
                pa = Plus(pa, z, Along(axis.A.Point, face.A.Point, z));
                gap = Along(face.A.Point, face.B.Point, z);
                along = Dot(face.A.Dir, face.B.Dir) > 0;
            }
            double[] zb = along ? z : Times(z, -1), pb = Plus(pa, z, gap);
            double[] xa = Perpendicular(z), xb = xa;
            bool travels = face == null || Ranged(face);
            string type = travels ? (axis.LockRotation ? "slider" : "cylindrical") : (axis.LockRotation ? "rigid" : "revolute");

            object turnLimits = null, travelLimits = null;
            double angle = 0;
            if (turn != null)
            {
                name += "+" + turn.Name;
                xa = Flat(turn.A.Dir, z);
                xb = Flat(turn.B.Dir, z);
                Sense sense = Range(turn, Math.Atan2(Dot(Cross(xa, xb), z), Dot(xa, xb)) * 180 / Math.PI, true, notes);
                angle = sense.Value;
                if (sense.Sign != 0) turnLimits = sense.Limits(turn.Limits.Min.Value, turn.Limits.Max.Value);
            }
            if (face != null && Ranged(face))
            {
                Sense sense = Range(face, gap, false, notes);
                if (sense.Sign != 0) travelLimits = sense.Limits(face.Limits.Min.Value, face.Limits.Max.Value);
            }
            Rested(axis, notes);
            if (face != axis && face != null) Rested(face, notes);
            if (turn != null) Rested(turn, notes);

            JObj joint = Joint(name, type, axis.A.Occurrence, pa, xa, z, axis.B.Occurrence, pb, xb, zb, travels ? 0 : gap, 0, along);
            if (type == "revolute") joint.Add("values", new JArr(new object[] { angle })).Add("limits", new JArr(new object[] { turnLimits }));
            if (type == "slider") joint.Add("values", new JArr(new object[] { gap })).Add("limits", new JArr(new object[] { travelLimits }));
            if (type == "cylindrical") joint.Add("values", new JArr(angle, gap)).Add("limits", new JArr(turnLimits, travelLimits));
            return joint;
        }

        /// <summary>The joint of a constraint that stands on its own, or null with the reason.</summary>
        private static JObj One(ConstraintRecord r, IList<string> notes, out string why)
        {
            why = null;
            ConstraintEntity a = r.A, b = r.B;
            if (r.Type == "Angle") return Tilt(r, notes, out why);
            if (IsFaces(r))
            {
                double[] z = Unit(a.Dir), x = Perpendicular(z);
                bool along = Dot(a.Dir, b.Dir) > 0;
                double gap = Along(a.Point, b.Point, z);
                if (!Ranged(r))
                {
                    Rested(r, notes);
                    return Joint(r.Name, "planar", a.Occurrence, Plus(b.Point, z, -gap), x, z, b.Occurrence, b.Point, x, along ? z : Times(z, -1), gap, 0, along);
                }
                // The gap moves inside its limits, and nothing else about two parallel faces changes.
                Sense sense = Range(r, gap, false, notes);
                Rested(r, notes);
                object limits = sense.Sign == 0 ? null : sense.Limits(r.Limits.Min.Value, r.Limits.Max.Value);
                return Joint(r.Name, "parallel", a.Occurrence, Plus(b.Point, z, -gap), x, z, b.Occurrence, b.Point, x, along ? z : Times(z, -1), 0, 0, along)
                    .Add("values", new JArr(0.0, 0.0, gap, 0.0)).Add("limits", new JArr(null, null, limits, null));
            }
            Rested(r, notes);
            if (IsPoint(a) && IsPoint(b)) return Held(r.Name, "ball", a, b, a.Point, new[] { 0.0, 0, 1 });
            // SolidCraft keeps the plane, or else the line, on side a.
            if (b.Kind == "plane" || (a.Kind != "plane" && b.Kind == "axis")) { ConstraintEntity swap = a; a = b; b = swap; }
            if (a.Kind == "axis") return Held(r.Name, "point_on_line", a, b, b.Point, Unit(a.Dir));
            double[] n = Unit(a.Dir);
            double height = Along(a.Point, b.Point, n);
            double[] foot = Plus(b.Point, n, -height);
            if (IsPoint(b))
            {
                double[] x = Perpendicular(n);
                return Joint(r.Name, "point_on_plane", a.Occurrence, foot, x, n, b.Occurrence, b.Point, x, n, height, 0, true);
            }
            // The line lies along the plane frame's x, and its own frame's x points into the plane.
            double[] d = Flat(b.Dir, n);
            return Joint(r.Name, "line_on_plane", a.Occurrence, foot, d, n, b.Occurrence, b.Point, Times(n, -1), d, height, 0, true);
        }

        private static JObj Tilt(ConstraintRecord r, IList<string> notes, out string why)
        {
            why = null;
            if (Ranged(r))
            {
                why = "has limits, " + Ends(r.Limits, true) + ", and there is no hinge between its two parts that could hold them";
                return null;
            }
            double[] za = Unit(r.A.Dir), zb = Unit(r.B.Dir);
            double angle = Between(za, zb);
            // Inventor may measure from the back of a face. The same line, turned round, gives Inventor's number.
            if (r.Value != null && Math.Abs(angle - Folded(r.Value.Value)) > AngleTol) { zb = Times(zb, -1); angle = 180 - angle; }
            Rested(r, notes);
            string solution = r.AngleSolutionType ?? "";
            if (solution.IndexOf("Directed", StringComparison.OrdinalIgnoreCase) < 0) // also in "Undirected"
                notes.Add(r.Name + ": Angle constraint kept at its angle; its solution ("
                    + (solution.Length == 0 ? "unreadable SolutionType" : solution)
                    + ") and the reference vector that picks the side are not in SolidCraft");
            if (angle <= AngleTol || angle >= 180 - AngleTol) return Held(r.Name, "parallel", r.A, r.B, r.B.Point, za);
            // SolidCraft tilts side b's z from side a's about the x they share.
            double[] x = Unit(Cross(za, zb));
            return Joint(r.Name, "angle", r.A.Occurrence, r.B.Point, x, za, r.B.Occurrence, r.B.Point, x, zb, 0, angle, true);
        }

        /// <summary>The direction of a constraint's limits, with a note when the parts don't show it.</summary>
        private static Sense Range(ConstraintRecord r, double at, bool angular, IList<string> notes)
        {
            Sense sense = Sense.Of(at, r.Limits.Min.Value, r.Limits.Max.Value, r.Value, angular ? 360 : 0, angular ? AngleTol : Tol);
            if (sense.Sign == 0)
                notes.Add(r.Name + ": " + r.Type + " constraint exported without its limits, " + Ends(r.Limits, angular)
                    + ": where the parts stand doesn't show which way they count");
            return sense;
        }

        private static void Rested(ConstraintRecord r, IList<string> notes)
        {
            if (r.Limits == null || r.Limits.Rest == null) return;
            bool angular = r.Type == "Angle";
            if (r.Value != null && Math.Abs(r.Value.Value - r.Limits.Rest.Value) <= (angular ? AngleTol : Tol)) return;
            notes.Add(r.Name + ": " + r.Type + " constraint's rest position, " + Number(r.Limits.Rest.Value) + (angular ? " degrees" : " mm")
                + ", is not in SolidCraft; the part stays where it stands now");
        }

        private static string Ends(RelationLimits limits, bool angular)
        {
            string unit = angular ? " degrees" : " mm";
            if (limits.Min != null && limits.Max != null) return Number(limits.Min.Value) + " to " + Number(limits.Max.Value) + unit;
            return limits.Min != null ? "at least " + Number(limits.Min.Value) + unit : "at most " + Number(limits.Max.Value) + unit;
        }

        private static string Number(double value) { return value.ToString("0.####", CultureInfo.InvariantCulture); }

        /// <summary>A joint whose two frames are one frame, where the parts stand.</summary>
        private static JObj Held(string name, string type, ConstraintEntity a, ConstraintEntity b, double[] point, double[] z)
        {
            double[] x = Perpendicular(z);
            return new JObj().Add("name", name).Add("type", type).Add("as_built", true)
                .Add("a", Frame(a.Occurrence, point, x, z)).Add("b", Frame(b.Occurrence, point, x, z));
        }

        private static JObj Joint(string name, string type, string a, double[] pa, double[] xa, double[] za,
            string b, double[] pb, double[] xb, double[] zb, double offset, double angle, bool flip)
        {
            return new JObj().Add("name", name).Add("type", type).Add("as_built", false)
                .Add("a", Frame(a, pa, xa, za)).Add("b", Frame(b, pb, xb, zb))
                .Add("offset", offset).Add("angle", angle).Add("flip", flip);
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
            return Unit(Cross(z, h));
        }

        private static bool Finite(double[] v)
        {
            if (v == null || v.Length != 3) return false;
            foreach (double n in v) if (Double.IsNaN(n) || Double.IsInfinity(n)) return false;
            return true;
        }

        private static bool Directed(double[] v)
        {
            return Finite(v) && Dot(v, v) > 1e-24;
        }

        public static double Dot(double[] u, double[] v) { return u[0] * v[0] + u[1] * v[1] + u[2] * v[2]; }

        public static double[] Cross(double[] u, double[] v)
        {
            return new[] { u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0] };
        }

        private static double[] Times(double[] v, double s) { return new[] { v[0] * s, v[1] * s, v[2] * s }; }

        private static double[] Plus(double[] p, double[] v, double s) { return new[] { p[0] + v[0] * s, p[1] + v[1] * s, p[2] + v[2] * s }; }

        /// <summary>The part of a direction that is square to z, one long.</summary>
        private static double[] Flat(double[] v, double[] z) { return Unit(Plus(v, z, -Dot(v, z))); }

        /// <summary>How far q lies beyond p along the unit direction d.</summary>
        public static double Along(double[] p, double[] q, double[] d)
        {
            return (q[0] - p[0]) * d[0] + (q[1] - p[1]) * d[1] + (q[2] - p[2]) * d[2];
        }

        /// <summary>The angle between two directions, 0 to 180 degrees.</summary>
        private static double Between(double[] u, double[] v)
        {
            double[] c = Cross(u, v);
            return Math.Atan2(Math.Sqrt(Dot(c, c)), Dot(u, v)) * 180 / Math.PI;
        }

        /// <summary>An angle of any size as the one between two directions, 0 to 180 degrees.</summary>
        private static double Folded(double angle)
        {
            double turn = Math.Abs(angle) % 360;
            return turn > 180 ? 360 - turn : turn;
        }

        /// <summary>Parallel or opposite, to a thousandth of a degree.</summary>
        public static bool Parallel(double[] u, double[] v)
        {
            double angle = Between(u, v);
            return angle <= AngleTol || angle >= 180 - AngleTol;
        }

        private static bool Square(double[] u, double[] v) { return Math.Abs(Between(u, v) - 90) <= AngleTol; }

        private static bool Coaxial(ConstraintEntity a, ConstraintEntity b)
        {
            return Parallel(a.Dir, b.Dir) && FromLine(a, b.Point) < Tol;
        }

        private static double FromLine(ConstraintEntity line, double[] point)
        {
            double[] d = Unit(line.Dir);
            return Dist(point, Plus(line.Point, d, Along(line.Point, point, d)));
        }

        private static double Dist(double[] p, double[] q)
        {
            double s = 0;
            for (int i = 0; i < 3; i++) s += (p[i] - q[i]) * (p[i] - q[i]);
            return Math.Sqrt(s);
        }
    }

    /// <summary>
    /// Rotation and rotation-translation constraints. They hold no part in place: they tie the turn of one part to
    /// the turn or travel of another. SolidCraft ties the values of two joints instead (joint.motion_link), so each
    /// part needs one exported joint about the constraint's axis.
    /// </summary>
    public static class MotionLinks
    {
        private sealed class Channel
        {
            public string Joint;
            public int Index;
            public double Value;
            public int Sign; // 1 when the part moves along its operand's direction as the value grows
        }

        public static bool Handles(ConstraintRecord r) { return r.Type == "RotateRotate" || r.Type == "RotateTranslate"; }

        /// <summary><paramref name="isFixed"/> says whether a part stands still in the whole assembly.</summary>
        public static void Map(IList<ConstraintRecord> records, JArr joints, Func<string, bool> isFixed, JArr links, IList<string> refusals)
        {
            foreach (ConstraintRecord r in records)
            {
                if (!Handles(r)) continue;
                string why;
                JObj link = One(r, joints, isFixed, out why);
                if (link != null) links.Add(link);
                else refusals.Add(r.Name + ": " + r.Type + " constraint " + why);
            }
        }

        private static JObj One(ConstraintRecord r, JArr joints, Func<string, bool> isFixed, out string why)
        {
            bool travels = r.Type == "RotateTranslate";
            string number = r.Ratio == null ? "its ratio could not be read"
                : r.Ratio.Value.ToString("0.####", CultureInfo.InvariantCulture) + (travels ? " mm for each turn" : " turns for each turn");
            if (r.A == null || r.B == null || r.A.Occurrence == null || r.B.Occurrence == null || r.A.Dir == null || r.B.Dir == null)
            {
                why = "has an operand without a readable axis (" + number + ")";
                return null;
            }
            Channel a = Find(r.A, false, joints, isFixed, out why);
            Channel b = a == null ? null : Find(r.B, travels, joints, isFixed, out why);
            if (b == null) { why += " (" + number + ")"; return null; }
            if (r.Ratio == null) { why = "is left out: " + number; return null; }
            if (a.Joint == b.Joint) { why = "ties a joint to itself (" + number + ")"; return null; }
            if (r.SameWay == null)
            {
                why = "is left out, because which way the second part moves is not known here (" + number
                    + "); in SolidCraft, add a motion link from " + a.Joint + " to " + b.Joint;
                return null;
            }
            why = null;
            // SolidCraft takes b's units for each of a's, and a turn is counted in degrees.
            double ratio = (travels ? r.Ratio.Value / 360 : r.Ratio.Value) * a.Sign * b.Sign * (r.SameWay.Value ? 1 : -1);
            return new JObj().Add("name", r.Name).Add("a", a.Joint).Add("ia", a.Index).Add("b", b.Joint).Add("ib", b.Index)
                .Add("ratio", ratio).Add("offset", b.Value - ratio * a.Value);
        }

        private static Channel Find(ConstraintEntity part, bool travels, JArr joints, Func<string, bool> isFixed, out string why)
        {
            Channel found = null;
            var names = new HashSet<string>();
            var twice = new HashSet<string>();
            foreach (JObj joint in joints)
            {
                string name = (string)joint.Get("name"), type = (string)joint.Get("type");
                if (!names.Add(name)) twice.Add(name);
                bool one = type == (travels ? "slider" : "revolute");
                if (!one && type != "cylindrical") continue;
                JObj a = (JObj)joint.Get("a"), b = (JObj)joint.Get("b");
                bool onA = (string)a.Get("occurrence") == part.Occurrence, onB = (string)b.Get("occurrence") == part.Occurrence;
                if (!onA && !onB) continue;
                string other = (string)(onA ? b : a).Get("occurrence");
                if (other != ConstraintEntity.Design && !isFixed(other)) continue; // its value is not the part's own motion
                double[] z = Three(a.Get("z")), p = Three(a.Get("point"));
                if (!ConstraintMapper.Parallel(z, part.Dir)) continue;
                if (!travels && !OnAxis(p, z, part.Point)) continue;
                if (found != null) { why = "is on " + part.Occurrence + ", which has more than one joint about that axis"; return null; }
                int index = !one && travels ? 1 : 0;
                JArr values = joint.Get("values") as JArr;
                found = new Channel { Joint = name, Index = index, Value = values == null ? 0 : Convert.ToDouble(values[index]),
                    Sign = (ConstraintMapper.Dot(z, part.Dir) > 0 ? 1 : -1) * (onB ? 1 : -1) };
            }
            why = null;
            if (found == null)
                why = "needs " + part.Occurrence + " to have an exported joint to a fixed part, " + (travels ? "sliding along" : "turning about") + " that axis";
            else if (twice.Contains(found.Joint)) { why = "is on the joint " + found.Joint + ", whose name another joint has as well"; found = null; }
            return found;
        }

        private static bool OnAxis(double[] p, double[] z, double[] point)
        {
            if (point == null) return false;
            double along = ConstraintMapper.Along(p, point, z), sum = 0;
            for (int i = 0; i < 3; i++) { double d = point[i] - p[i] - along * z[i]; sum += d * d; }
            return Math.Sqrt(sum) <= 1e-4;
        }

        private static double[] Three(object value)
        {
            var numbers = value as double[];
            if (numbers != null) return numbers;
            var list = (JArr)value;
            return new[] { Convert.ToDouble(list[0]), Convert.ToDouble(list[1]), Convert.ToDouble(list[2]) };
        }
    }
}
