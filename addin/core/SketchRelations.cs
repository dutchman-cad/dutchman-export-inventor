using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>What a constraint or dimension refers to: a point where it is drawn, or a curve by its key.</summary>
    public sealed class SketchOperand
    {
        public bool IsPoint;
        public double X, Y;   // cm, for a point
        public string Key;    // the key of SketchBuilder, for a curve
        public string What;   // how the notes name it

        public static SketchOperand Point(double x, double y) { return new SketchOperand { IsPoint = true, X = x, Y = y }; }
        public static SketchOperand Curve(string key, string what) { return new SketchOperand { Key = key, What = what }; }
    }

    /// <summary>One geometric constraint or dimension as Inventor states it.</summary>
    public sealed class SketchRelation
    {
        /// <summary>Inventor's type without "Constraint": Tangent, EqualLength, TwoPointDistanceDim.</summary>
        public string Type;
        public readonly List<SketchOperand> Operands = new List<SketchOperand>();
        public bool Dimension, Driven;
        /// <summary>The direction of a distance, or "diameter" for one measured across a center line.</summary>
        public string Detail = "";
        public double Value;          // mm or degrees
        public string Quantity = "";  // "length" or "angle"
        public string Parameter, Expression;
        public double[] Text;         // cm, where the dimension's text is
        /// <summary>Why it couldn't be read, or null.</summary>
        public string Unread;
    }

    /// <summary>
    /// Decides which constraints and dimensions SolidCraft gets. It gets only those it has with the same meaning,
    /// that hold where the curves are drawn, and that hold something new. So a sketch solves in place and no
    /// curve moves. The rest are named, and their curves stay where they are.
    /// </summary>
    public static class SketchRelations
    {
        private const string NoMeaning = "SolidCraft has none with the same meaning";
        private const string OnSpline = "it is on a spline or ellipse, which comes over as an exact curve without one";
        private const string Repeats = "the ones before it hold the same already";
        private const string Apart = "it doesn't hold where the curves are drawn";

        private sealed class Written
        {
            public JObj Solve;
            public readonly List<Func<double[], double>> Equations = new List<Func<double[], double>>();
            public readonly List<int> Coordinates = new List<int>();
            public bool Drawn;      // the drawn curves share the point, so nothing is left to say
            public string LeftOut;

            public Written Say(Func<double[], double> equation) { Equations.Add(equation); return this; }
            public Written On(params int[] points)
            {
                foreach (int p in points) { Coordinates.Add(p); Coordinates.Add(p + 1); }
                return this;
            }
            public Written On(params SketchSystem.Shape[] shapes)
            {
                foreach (SketchSystem.Shape shape in shapes) Coordinates.AddRange(shape.Coordinates());
                return this;
            }
        }

        // The order they are written in. When two hold the same, the later one is left out.
        private static readonly string[] Order = { "ground", "coincident", "concentric", "midpoint", "collinear",
            "horizontal", "vertical", "horizontalalign", "verticalalign", "parallel", "perpendicular", "tangent",
            "equallength", "equalradius", "symmetry" };

        /// <summary>Inventor's type in lower case, without the words that say it is a sketch's.</summary>
        public static string Kind(string type)
        {
            string kind = (type ?? "").ToLowerInvariant();
            if (kind.EndsWith("constraint", StringComparison.Ordinal)) kind = kind.Substring(0, kind.Length - 10);
            if (kind.EndsWith("sketch", StringComparison.Ordinal)) kind = kind.Substring(0, kind.Length - 6);
            return kind == "symmetric" ? "symmetry" : kind;
        }

        /// <summary>
        /// The members that hold a type's operands, in order, each with the names it can have. Null for a type
        /// that isn't written, whose operands don't matter.
        /// </summary>
        public static string[][] Members(string type)
        {
            string[] one = { "EntityOne", "LineOne", "CurveOne" }, two = { "EntityTwo", "LineTwo", "CurveTwo" };
            string[] first = { "PointOne" }, second = { "PointTwo" };
            switch (Kind(type))
            {
                case "coincident": case "concentric": case "collinear": case "parallel": case "perpendicular":
                case "tangent": case "equallength": case "equalradius":
                    return new[] { one, two };
                case "symmetry": return new[] { one, two, new[] { "SymmetryAxis", "SymmetryLine", "Axis" } };
                case "midpoint": return new[] { new[] { "Point" }, new[] { "Line", "Entity" } };
                case "ground": case "horizontal": case "vertical": return new[] { new[] { "Entity", "Line" } };
                case "horizontalalign": case "verticalalign": case "twopointdistancedim": return new[] { first, second };
                case "radiusdim": case "diameterdim": return new[] { new[] { "Entity" } };
                case "arclengthdim": return new[] { new[] { "Arc", "Entity" } };
                case "twolineangledim": return new[] { new[] { "LineOne" }, new[] { "LineTwo" } };
                case "offsetdim": return new[] { new[] { "Line" }, new[] { "Entity" } };
                default: return null;
            }
        }

        /// <summary>
        /// Write the relations to the sketch and note the ones left out. Constraints come first, by kind, then
        /// dimensions as Inventor lists them.
        /// </summary>
        public static void Apply(SketchBuilder sketch, IEnumerable<SketchRelation> read, Action<string> note)
        {
            List<SketchRelation> relations = Sorted(read);
            // A dimension can measure from a projected point that no curve uses.
            foreach (SketchRelation relation in relations)
                foreach (SketchOperand operand in relation.Operands)
                    if (operand.IsPoint && Members(relation.Type) != null) sketch.PointFor(operand.X, operand.Y);

            SketchSystem system = new SketchSystem(sketch);
            foreach (double[] point in sketch.ProjectedPoints()) system.Hold(system.Find(point[0], point[1]));
            List<KeyValuePair<string, List<string>>> left = new List<KeyValuePair<string, List<string>>>();
            List<string> measured = new List<string>();
            foreach (SketchRelation relation in relations)
            {
                List<string> references = new List<string>();
                foreach (SketchOperand operand in relation.Operands) references.Add(Reference(sketch, operand));
                Written written;
                if (relation.Unread != null) written = Without("it can't be read: " + relation.Unread);
                else if (Members(relation.Type) == null) written = Without(NoMeaning);
                else written = relation.Dimension ? Dimension(system, relation, references) : Constraint(system, relation, references);

                bool reference = relation.Driven;
                if (written.Solve != null && !relation.Driven)
                {
                    Func<double[], double>[] equations = written.Equations.ToArray();
                    if (!(system.Miss(equations) <= SketchSystem.Holds)) written = Without(relation.Dimension
                        ? "its value isn't what the curves measure" : Apart);
                    else if (!system.Write(equations, written.Coordinates.ToArray()))
                    {
                        if (relation.Dimension) reference = true;
                        else written = Without(Repeats);
                    }
                }
                string label = Label(relation, references);
                if (written.LeftOut != null) Group(left, written.LeftOut).Add(label);
                if (written.Solve != null && reference && !relation.Driven) measured.Add(label);
                JObj record = relation.Dimension ? DimensionRecord(relation, references, reference)
                    : new JObj().Add("type", Kind(relation.Type)).Add("entities", Present(references));
                if (written.Solve != null) record.Add("solve", written.Solve);
                if (written.Drawn) record.Add("drawn", true);
                if (written.LeftOut != null) record.Add("left_out", written.LeftOut);
                if (relation.Dimension) sketch.AddDimension(record); else sketch.AddConstraint(record);
            }
            foreach (KeyValuePair<string, List<string>> group in left)
                note("Info: " + sketch.Name + ": left out " + String.Join(", ", group.Value.ToArray()) + ": " + group.Key
                    + "; the curves stay where they are");
            if (measured.Count > 0)
                note("Info: " + sketch.Name + ": " + String.Join(", ", measured.ToArray())
                    + " only measure in SolidCraft: the constraints before them hold the same already");
        }

        private static List<SketchRelation> Sorted(IEnumerable<SketchRelation> read)
        {
            List<SketchRelation> constraints = new List<SketchRelation>(), dimensions = new List<SketchRelation>(), rest = new List<SketchRelation>();
            foreach (SketchRelation relation in read) (relation.Dimension ? dimensions : rest).Add(relation);
            foreach (string kind in Order)
                foreach (SketchRelation relation in rest)
                    if (Kind(relation.Type) == kind) constraints.Add(relation);
            foreach (SketchRelation relation in rest)
                if (Array.IndexOf(Order, Kind(relation.Type)) < 0) constraints.Add(relation);
            constraints.AddRange(dimensions);
            return constraints;
        }

        private static Written Without(string why) { return new Written { LeftOut = why }; }

        private static List<string> Group(List<KeyValuePair<string, List<string>>> groups, string why)
        {
            foreach (KeyValuePair<string, List<string>> group in groups)
                if (group.Key == why) return group.Value;
            List<string> names = new List<string>();
            groups.Add(new KeyValuePair<string, List<string>>(why, names));
            return names;
        }

        private static string Reference(SketchBuilder sketch, SketchOperand operand)
        {
            if (operand.IsPoint) return sketch.PointReference(Units.CmToMm(operand.X), Units.CmToMm(operand.Y));
            return operand.Key == null ? null : sketch.Find(operand.Key);
        }

        private static JArr Present(IEnumerable<string> references)
        {
            JArr all = new JArr();
            foreach (string reference in references)
                if (reference != null) all.Add(reference);
            return all;
        }

        private static string Label(SketchRelation relation, IList<string> references)
        {
            string label = Kind(relation.Type);
            if (relation.Dimension && !String.IsNullOrEmpty(relation.Parameter)) label += " " + relation.Parameter;
            List<string> names = new List<string>();
            for (int i = 0; i < relation.Operands.Count; i++)
                names.Add(references[i] ?? relation.Operands[i].What ?? "?");
            return names.Count == 0 ? label : label + " (" + String.Join(" and ", names.ToArray()) + ")";
        }

        private static JObj DimensionRecord(SketchRelation relation, IList<string> references, bool reference)
        {
            string type = relation.Type ?? "";
            if (type.EndsWith("Constraint", StringComparison.Ordinal)) type = type.Substring(0, type.Length - 10);
            JObj record = new JObj().Add("type", type).Add("entities", Present(references))
                .Add("value", Units.Clean(relation.Value)).Add("expression", relation.Expression ?? "");
            if (relation.Quantity != "") record.Add("quantity", relation.Quantity);
            if (!String.IsNullOrEmpty(relation.Parameter)) record.Add("parameter", relation.Parameter);
            record.Add("driven", reference);
            if (relation.Text != null) record.Add("text_at", Units.Point2Mm(relation.Text[0], relation.Text[1]));
            return record;
        }

        private static JObj Pair(string relation, string a, string b)
        {
            return new JObj().Add("relation", relation).Add("a", a).Add("b", b);
        }

        // ---- constraints ----

        private static Written Constraint(SketchSystem s, SketchRelation relation, IList<string> names)
        {
            IList<SketchOperand> operands = relation.Operands;
            string kind = Kind(relation.Type);
            int count = operands.Count;
            int[] points = new int[count];
            SketchSystem.Shape[] shapes = new SketchSystem.Shape[count];
            for (int i = 0; i < count; i++)
            {
                points[i] = -1;
                if (operands[i].IsPoint) points[i] = s.Find(Units.CmToMm(operands[i].X), Units.CmToMm(operands[i].Y));
                else shapes[i] = s.ShapeOf(names[i]);
                if (names[i] == null || (points[i] < 0 && shapes[i] == null))
                    return Without(operands[i].IsPoint ? "its point isn't in the exported sketch" : OnSpline);
            }
            string a = names[0], b = count > 1 ? names[1] : null;
            int p = points[0], q = count > 1 ? points[1] : -1;
            SketchSystem.Shape one = shapes[0], two = count > 1 ? shapes[1] : null;
            foreach (SketchSystem.Shape shape in shapes)
                if (shape != null && shape.Kind == "spline" && kind != "coincident" && kind != "ground") return Without(OnSpline);
            bool lines = one != null && one.Kind == "line" && two != null && two.Kind == "line";
            bool rounds = one != null && one.Round && two != null && two.Round;
            if (one != null && two != null && one.Id == two.Id) return Without("both of its curves are the same one here");

            switch (kind)
            {
                case "ground": return Ground(s, a, p, one);
                case "coincident":
                    if (p >= 0 && q >= 0) return p == q ? new Written { Drawn = true } : Without(Apart);
                    if (p >= 0 && two != null) return PointOn(p, a, two, b);
                    if (q >= 0 && one != null) return PointOn(q, b, one, a);
                    return Without(NoMeaning);
                case "concentric":
                    int c1 = one == null ? p : one.C, c2 = two == null ? q : two.C;
                    if (c1 < 0 || c2 < 0) return Without(NoMeaning);
                    return c1 == c2 ? new Written { Drawn = true } : Without(Apart);
                case "midpoint":
                    if (p < 0 || two == null || two.Kind != "line") return Without(NoMeaning);
                    return Middle(new Written { Solve = new JObj().Add("relation", "midpoint").Add("point", a).Add("line", b) }, p, two);
                case "horizontal":
                case "vertical":
                    if (one == null || one.Kind != "line") return Without(NoMeaning);
                    return Level(new JObj().Add("relation", kind).Add("line", a), one.A, one.B, kind == "horizontal");
                case "horizontalalign":
                case "verticalalign":
                    if (p < 0 || q < 0) return Without(NoMeaning);
                    if (p == q) return new Written { Drawn = true };
                    bool level = kind == "horizontalalign";
                    return Level(new JObj().Add("relation", level ? "horizontal" : "vertical").Add("points", new JArr(a, b)), p, q, level);
                case "parallel":
                case "perpendicular":
                    if (!lines) return Without(NoMeaning);
                    bool cross = kind == "parallel";
                    return new Written { Solve = Pair(kind, a, b) }.Say(x => SketchSystem.Turn(x, one, two, cross)).On(one, two);
                case "collinear":
                    if (!lines) return Without(NoMeaning);
                    return new Written { Solve = Pair(kind, a, b) }.Say(x => SketchSystem.Side(x, one.A, one.B, two.A))
                        .Say(x => SketchSystem.Side(x, one.A, one.B, two.B)).On(one, two);
                case "equallength":
                    if (!lines) return Without(NoMeaning);
                    return new Written { Solve = Pair("equal", a, b) }.Say(x => SketchSystem.Distance(x, one.A, one.B)
                        - SketchSystem.Distance(x, two.A, two.B)).On(one, two);
                case "equalradius":
                    if (!rounds) return Without(NoMeaning);
                    return new Written { Solve = Pair("equal", a, b) }.Say(x => x[one.R] - x[two.R]).On(one, two);
                case "tangent":
                    if (rounds) return RoundsTouch(s, one, two);
                    if (one != null && one.Round && two != null && two.Kind == "line") return LineTouches(s, two, one);
                    if (two != null && two.Round && one != null && one.Kind == "line") return LineTouches(s, one, two);
                    return Without(NoMeaning);
                case "symmetry":
                    if (count < 3 || shapes[2] == null || shapes[2].Kind != "line") return Without(NoMeaning);
                    return Symmetry(names, p, q, one, two, shapes[2], lines, rounds);
                default: return Without(NoMeaning);
            }
        }

        private static Written Ground(SketchSystem s, string name, int point, SketchSystem.Shape shape)
        {
            Written written = new Written { Solve = new JObj().Add("relation", "fix").Add("entities", new JArr(name)).Add("fixed", true) };
            foreach (int coordinate in shape == null ? new[] { point, point + 1 } : shape.Coordinates())
            {
                int c = coordinate;
                double at = s.Value(x => x[c]);
                written.Say(x => x[c] - at).Coordinates.Add(c);
            }
            return written;
        }

        private static Written PointOn(int point, string name, SketchSystem.Shape curve, string curveName)
        {
            if (point == curve.A || point == curve.B) return new Written { Drawn = true };
            if (curve.Kind == "spline") return Without(OnSpline);
            Written written = new Written { Solve = Pair("coincident", name, curveName) }.On(point).On(curve);
            return curve.Round ? written.Say(x => SketchSystem.Distance(x, point, curve.C) - x[curve.R])
                : written.Say(x => SketchSystem.Side(x, curve.A, curve.B, point));
        }

        private static Written Middle(Written written, int point, SketchSystem.Shape line)
        {
            return written.Say(x => x[point] - (x[line.A] + x[line.B]) / 2)
                .Say(x => x[point + 1] - (x[line.A + 1] + x[line.B + 1]) / 2).On(point).On(line);
        }

        private static Written Level(JObj solve, int p, int q, bool horizontal)
        {
            int along = horizontal ? 1 : 0;
            return new Written { Solve = solve }.Say(x => x[q + along] - x[p + along]).On(p, q);
        }

        // Where the curves touch at an end of either, the distance form says nothing to first order: turning the
        // line about that end leaves it unchanged. There the line is square to the radius instead.
        private static Written LineTouches(SketchSystem s, SketchSystem.Shape line, SketchSystem.Shape round)
        {
            Written written = new Written { Solve = Pair("tangent", line.Id, round.Id) }.On(line, round);
            foreach (int end in new[] { line.A, line.B, round.A, round.B })
            {
                int e = end;
                if (e < 0 || Math.Abs(s.Value(x => SketchSystem.Distance(x, e, round.C) - x[round.R])) > SketchSystem.Holds
                    || Math.Abs(s.Value(x => SketchSystem.Side(x, line.A, line.B, e))) > SketchSystem.Holds) continue;
                return written.Say(x => ((x[line.B] - x[line.A]) * (x[e] - x[round.C])
                    + (x[line.B + 1] - x[line.A + 1]) * (x[e + 1] - x[round.C + 1]))
                    / (SketchSystem.Distance(x, line.A, line.B) * x[round.R]));
            }
            double side = s.Value(x => SketchSystem.Side(x, line.A, line.B, round.C)) < 0 ? -1 : 1;
            return written.Say(x => side * SketchSystem.Side(x, line.A, line.B, round.C) - x[round.R]);
        }

        private static Written RoundsTouch(SketchSystem s, SketchSystem.Shape one, SketchSystem.Shape two)
        {
            Written written = new Written { Solve = Pair("tangent", one.Id, two.Id) }.On(one, two);
            if (one.C == two.C) return Without(Apart);
            foreach (int end in new[] { one.A, one.B, two.A, two.B })
            {
                int e = end;
                if (e < 0 || Math.Abs(s.Value(x => SketchSystem.Distance(x, e, one.C) - x[one.R])) > SketchSystem.Holds
                    || Math.Abs(s.Value(x => SketchSystem.Distance(x, e, two.C) - x[two.R])) > SketchSystem.Holds) continue;
                return written.Say(x => ((x[e] - x[one.C]) * (x[e + 1] - x[two.C + 1])
                    - (x[e + 1] - x[one.C + 1]) * (x[e] - x[two.C])) / (x[one.R] * x[two.R])).On(e);
            }
            Func<double[], double> outside = x => SketchSystem.Distance(x, one.C, two.C) - x[one.R] - x[two.R];
            if (Math.Abs(s.Value(outside)) <= SketchSystem.Holds) return written.Say(outside);
            double sign = s.Value(x => x[one.R] - x[two.R]) < 0 ? -1 : 1;
            return written.Say(x => SketchSystem.Distance(x, one.C, two.C) - sign * (x[one.R] - x[two.R]));
        }

        private static Written Symmetry(IList<string> names, int p, int q, SketchSystem.Shape one, SketchSystem.Shape two,
            SketchSystem.Shape axis, bool lines, bool rounds)
        {
            JObj solve = Pair("symmetry", names[0], names[1]).Add("line", names[2]);
            Written written = new Written { Solve = solve }.On(axis);
            if (lines)
            {
                // Only the lines mirror. Whether Inventor mirrors their ends too isn't settled, and this holds no
                // more than it does.
                solve.Add("mode", "lines");
                foreach (int end in new[] { one.A, one.B })
                {
                    int e = end;
                    written.Say(x => MirroredSide(x, axis, e, two));
                }
                return written.On(one, two);
            }
            if (rounds) { p = one.C; q = two.C; written.Say(x => x[one.R] - x[two.R]).On(one, two); }
            if (p < 0 || q < 0) return Without(NoMeaning);
            if (p == q) return Without("both of its points are the same one here");
            return written.Say(x => SketchSystem.Side(x, axis.A, axis.B, p) + SketchSystem.Side(x, axis.A, axis.B, q))
                .Say(x => ((x[q] - x[p]) * (x[axis.B] - x[axis.A]) + (x[q + 1] - x[p + 1]) * (x[axis.B + 1] - x[axis.A + 1]))
                    / SketchSystem.Distance(x, axis.A, axis.B)).On(p, q);
        }

        // How far the mirror image of a point is from a line.
        private static double MirroredSide(double[] x, SketchSystem.Shape axis, int point, SketchSystem.Shape line)
        {
            double side = SketchSystem.Side(x, axis.A, axis.B, point), size = SketchSystem.Distance(x, axis.A, axis.B);
            double nx = -(x[axis.B + 1] - x[axis.A + 1]) / size, ny = (x[axis.B] - x[axis.A]) / size;
            double mx = x[point] - 2 * side * nx, my = x[point + 1] - 2 * side * ny;
            double ux = x[line.B] - x[line.A], uy = x[line.B + 1] - x[line.A + 1];
            return (ux * (my - x[line.A + 1]) - uy * (mx - x[line.A])) / Math.Sqrt(ux * ux + uy * uy);
        }

        // ---- dimensions ----

        private static Written Dimension(SketchSystem s, SketchRelation relation, IList<string> names)
        {
            IList<SketchOperand> operands = relation.Operands;
            double value = relation.Value;
            if (Double.IsNaN(value) || Double.IsInfinity(value)) return Without("its value isn't a number");
            if (!relation.Driven && !(value > SketchSystem.Holds)) return Without("SolidCraft takes only values above zero");
            SketchSystem.Shape[] shapes = new SketchSystem.Shape[operands.Count];
            int[] points = new int[operands.Count];
            for (int i = 0; i < operands.Count; i++)
            {
                points[i] = operands[i].IsPoint ? s.Find(Units.CmToMm(operands[i].X), Units.CmToMm(operands[i].Y)) : -1;
                shapes[i] = operands[i].IsPoint ? null : s.ShapeOf(names[i]);
                if (names[i] == null || (points[i] < 0 && shapes[i] == null))
                    return Without(operands[i].IsPoint ? "its point isn't in the exported sketch" : OnSpline);
                if (shapes[i] != null && shapes[i].Kind == "spline") return Without(OnSpline);
            }
            SketchSystem.Shape one = shapes[0];
            string kind = Kind(relation.Type), wanted = kind == "twolineangledim" ? "angle" : "length";
            if (relation.Quantity != wanted) return Without("its unit isn't one of " + (wanted == "angle" ? "an angle" : "a length"));
            switch (kind)
            {
                case "radiusdim":
                case "diameterdim":
                    if (one == null || !one.Round) return Without(NoMeaning);
                    double times = kind == "radiusdim" ? 1 : 2;
                    return new Written { Solve = Measure(kind == "radiusdim" ? "radius" : "diameter", names[0]) }
                        .Say(x => times * x[one.R] - value).On(one);
                case "arclengthdim":
                    if (one == null || one.Kind != "arc") return Without(NoMeaning);
                    return new Written { Solve = Measure("arc_length", names[0]) }
                        .Say(x => x[one.R] * Geo.CcwSweepRad(x[one.C], x[one.C + 1], x[one.A], x[one.A + 1], x[one.B], x[one.B + 1]) - value).On(one);
                case "twopointdistancedim": return Apart2(relation.Detail, names, points[0], points[1], value);
                case "offsetdim": return Offset(s, relation.Detail, names, points[1], one, shapes[1], value);
                case "twolineangledim": return Angle(s, names, one, shapes[1], value * Math.PI / 180);
                default: return Without(NoMeaning);
            }
        }

        private static JObj Measure(string type, params string[] entities)
        {
            JArr all = new JArr();
            foreach (string entity in entities) all.Add(entity);
            return new JObj().Add("relation", "dimension").Add("type", type).Add("entities", all);
        }

        private static Written Apart2(string direction, IList<string> names, int p, int q, double value)
        {
            if (p < 0 || q < 0) return Without(NoMeaning);
            if (p == q) return Without("both of its points are the same one here");
            string way = (direction ?? "").ToLowerInvariant();
            if (way.Contains("horizontal") || way.Contains("vertical"))
            {
                bool level = way.Contains("horizontal");
                int along = level ? 0 : 1;
                return new Written { Solve = Measure(level ? "horizontal" : "vertical", names[0], names[1]) }
                    .Say(x => Math.Abs(x[q + along] - x[p + along]) - value).On(p, q);
            }
            if (!way.Contains("aligned")) return Without("its direction can't be read");
            return new Written { Solve = Measure("distance", names[0], names[1]) }.Say(x => SketchSystem.Distance(x, p, q) - value).On(p, q);
        }

        private static Written Offset(SketchSystem s, string detail, IList<string> names, int point, SketchSystem.Shape line,
            SketchSystem.Shape other, double value)
        {
            if (line == null || line.Kind != "line") return Without(NoMeaning);
            if (other != null)
            {
                if (other.Kind != "line") return Without("it measures from a line to a circle or arc, and which edge it takes isn't settled");
                if (Math.Abs(s.Value(x => SketchSystem.Turn(x, line, other, true))) > SketchSystem.Holds)
                    return Without("its lines aren't parallel");
                point = other.A;
            }
            double times = detail == "diameter" ? 2 : 1;
            // The line it measures from comes last, so SolidCraft measures the other one's first end from it.
            return new Written { Solve = Measure(times == 2 ? "diameter" : "distance", names[1], names[0]) }
                .Say(x => times * Math.Abs(SketchSystem.Side(x, line.A, line.B, point)) - value).On(line).On(point);
        }

        private static Written Angle(SketchSystem s, IList<string> names, SketchSystem.Shape one, SketchSystem.Shape two, double value)
        {
            if (one == null || two == null || one.Kind != "line" || two.Kind != "line") return Without(NoMeaning);
            if (Math.Abs(s.Value(x => SketchSystem.Turn(x, one, two, true))) <= SketchSystem.Holds)
                return Without("its lines are parallel, and SolidCraft measures no angle between those");
            Func<double[], double> between = x => Math.Atan2(Math.Abs(SketchSystem.Turn(x, one, two, true)), SketchSystem.Turn(x, one, two, false));
            // Two lines have two angles. SolidCraft takes the one nearer to the value.
            double drawn = s.Value(between);
            bool rest = Math.Abs(Math.PI - drawn - value) < Math.Abs(drawn - value);
            return new Written { Solve = Measure("angle", names[0], names[1]) }
                .Say(x => (rest ? Math.PI - between(x) : between(x)) - value).On(one, two);
        }
    }
}
