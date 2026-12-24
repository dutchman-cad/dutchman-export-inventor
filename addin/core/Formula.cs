using System;
using System.Collections.Generic;
using System.Globalization;

namespace Dutchman.Export
{
    /// <summary>A value in millimeters and radians, with the powers of length and angle in it.</summary>
    public struct Quantity
    {
        public readonly double Value;
        public readonly int Length, Angle;

        public Quantity(double value, int length, int angle) { Value = value; Length = length; Angle = angle; }

        public bool IsNumber { get { return Length == 0 && Angle == 0; } }

        public bool SameKind(Quantity other) { return Length == other.Length && Angle == other.Angle; }
    }

    /// <summary>
    /// Translates an expression of Inventor into the text of the neutral model, and calculates it on the way. The text
    /// is only given when it is worth what Inventor says it is, so a rule read wrongly can't change a size.
    /// </summary>
    public sealed class Formula
    {
        /// <summary>How far the calculated value may be from Inventor's, as a share of it.</summary>
        public const double Same = 1e-9;
        private const int Longest = 1000, Deepest = 40;

        /// <summary>The expression with every unit stated, in units and functions that the model has.</summary>
        public string Text { get; private set; }
        /// <summary>The parameters it uses, each once.</summary>
        public IList<string> Names { get; private set; }

        private Formula(string text, IList<string> names) { Text = text; Names = names; }

        private sealed class NotReadable : Exception { }

        // A part of the expression: its text, and what it is worth.
        private sealed class Term
        {
            public string Text;
            public Quantity Size;
            public bool Literal; // a plain number, so that a unit can follow it
            public bool Single;  // needs no parentheses beside another operator
        }

        private readonly string _source;
        private readonly Quantity _own; // one of the parameter's own unit
        private readonly Func<string, Quantity?> _lookup;
        private readonly List<string> _names = new List<string>();
        private int _at, _depth;

        private Formula(string source, Quantity own, Func<string, Quantity?> lookup)
        {
            _source = source;
            _own = own;
            _lookup = lookup;
        }

        public static bool Near(double a, double b)
        {
            // The second part is only for a difference of two sizes that should be nothing.
            return Math.Abs(a - b) <= Math.Max(Same * Math.Max(Math.Abs(a), Math.Abs(b)), 1e-12);
        }

        /// <summary>
        /// The formula, or null when it can't be read surely or is worth something else than <paramref name="expected"/>.
        /// </summary>
        /// <param name="expression">Inventor's text.</param>
        /// <param name="own">One of the parameter's own unit: what a number without a unit is worth.</param>
        /// <param name="expected">What Inventor says that the parameter is worth.</param>
        /// <param name="lookup">The value of a parameter, or null for one that no formula can use.</param>
        public static Formula Read(string expression, Quantity own, Quantity expected, Func<string, Quantity?> lookup)
        {
            if (String.IsNullOrEmpty(expression) || expression.Length > Longest) return null;
            Formula reader = new Formula(expression, own, lookup);
            Term found;
            try
            {
                found = reader.Sum();
                if (reader.Next() != '\0') return null;
                found = reader.As(found, own);
            }
            catch (NotReadable) { return null; }
            if (!found.Size.SameKind(expected) || Double.IsNaN(found.Size.Value) || Double.IsInfinity(found.Size.Value)
                || !Near(found.Size.Value, expected.Value) || found.Text.Length > Longest) return null;
            return new Formula(found.Text, reader._names);
        }

        /// <summary>
        /// The names in an expression that aren't units or functions. Also of one that can't be translated.
        /// </summary>
        public static IList<string> NamesIn(string expression)
        {
            List<string> names = new List<string>();
            string text = expression ?? "";
            int at = 0;
            bool afterNumber = false;
            while (at < text.Length)
            {
                char c = text[at];
                if (Char.IsDigit(c) || c == '.')
                {
                    at = NumberEnd(text, at);
                    afterNumber = true;
                }
                else if (IsNameStart(c))
                {
                    int end = NameEnd(text, at), next = end;
                    while (next < text.Length && Char.IsWhiteSpace(text[next])) next++;
                    bool called = next < text.Length && text[next] == '(';
                    string name = text.Substring(at, end - at);
                    if (!afterNumber && !called && !names.Contains(name)) names.Add(name);
                    at = end;
                    afterNumber = false;
                }
                else
                {
                    if (!Char.IsWhiteSpace(c)) afterNumber = false;
                    at++;
                }
            }
            return names;
        }

        /// <summary>
        /// One of a unit, or null for a unit that no size of a step has, such as a mass or an area. An empty text and
        /// "ul" are a plain number.
        /// </summary>
        public static Quantity? Unit(string name)
        {
            const double degree = Math.PI / 180;
            switch ((name ?? "").Trim())
            {
                case "": case "ul": return new Quantity(1, 0, 0);
                case "nm": return new Quantity(1e-6, 1, 0);
                case "um": case "micron": return new Quantity(0.001, 1, 0);
                case "mm": return new Quantity(1, 1, 0);
                case "cm": return new Quantity(10, 1, 0);
                case "m": return new Quantity(1000, 1, 0);
                case "km": return new Quantity(1000000, 1, 0);
                case "mil": return new Quantity(0.0254, 1, 0);
                case "in": case "inch": return new Quantity(25.4, 1, 0);
                case "ft": case "foot": return new Quantity(304.8, 1, 0);
                case "yd": return new Quantity(914.4, 1, 0);
                case "deg": return new Quantity(degree, 0, 1);
                case "grad": return new Quantity(degree * 0.9, 0, 1);
                case "rad": return new Quantity(1, 0, 1);
                default: return null;
            }
        }

        // The model has these units. Any other one is written as a share of one of them.
        private static string UnitText(string name)
        {
            switch (name)
            {
                case "inch": return "in";
                case "foot": return "ft";
                case "nm": return "0.000001 mm";
                case "um": case "micron": return "0.001 mm";
                case "km": return "1000 m";
                case "mil": return "0.0254 mm";
                case "yd": return "3 ft";
                case "grad": return "0.9 deg";
                default: return name;
            }
        }

        private static bool IsNameStart(char c) { return Char.IsLetter(c) || c == '_'; }

        private static int NameEnd(string text, int at)
        {
            while (at < text.Length && (IsNameStart(text[at]) || Char.IsDigit(text[at]))) at++;
            return at;
        }

        private static bool DigitAt(string text, int at) { return at < text.Length && text[at] >= '0' && text[at] <= '9'; }

        private static int NumberEnd(string text, int at)
        {
            int start = at;
            // "1,5" is one and a half where Windows writes it so. Inventor separates the values of a function with ";".
            while (DigitAt(text, at) || at < text.Length && (text[at] == '.' || text[at] == ',' && at > start && DigitAt(text, at + 1))) at++;
            // An exponent, but not the start of a name.
            if (at > start && at < text.Length && (text[at] == 'e' || text[at] == 'E'))
            {
                int first = at + 1;
                if (first < text.Length && (text[first] == '+' || text[first] == '-')) first++;
                if (DigitAt(text, first))
                {
                    at = first;
                    while (DigitAt(text, at)) at++;
                }
            }
            return at > start ? at : start + 1; // a digit of another script is no number here
        }

        // The next character that counts, without taking it. '\0' at the end.
        private char Next()
        {
            while (_at < _source.Length && Char.IsWhiteSpace(_source[_at])) _at++;
            return _at < _source.Length ? _source[_at] : '\0';
        }

        private bool Take(char c)
        {
            if (Next() != c) return false;
            _at++;
            return true;
        }

        private Term Sum()
        {
            if (++_depth > Deepest) throw new NotReadable();
            Term total = Product();
            while (Next() == '+' || Next() == '-')
            {
                char sign = Next();
                _at++;
                Term next = Product();
                Quantity kind = total.Size.IsNumber ? next.Size : total.Size;
                total = As(total, kind);
                next = As(next, kind);
                double value = sign == '+' ? total.Size.Value + next.Size.Value : total.Size.Value - next.Size.Value;
                total = new Term { Text = total.Text + " " + sign + " " + next.Text,
                    Size = new Quantity(value, kind.Length, kind.Angle) };
            }
            _depth--;
            return total;
        }

        // Inventor adds a number without a unit to a length or an angle in the parameter's own unit. The unit is written
        // out. If that is not what Inventor does, the value differs, and the formula isn't used.
        private Term As(Term term, Quantity kind)
        {
            if (term.Size.SameKind(kind)) return term;
            bool length = kind.Length == 1 && kind.Angle == 0, angle = kind.Length == 0 && kind.Angle == 1;
            if (!term.Size.IsNumber || !(length || angle)) throw new NotReadable();
            string unit = length ? "mm" : "deg";
            double worth = length ? 1 : Math.PI / 180;
            if (_own.SameKind(kind))
            {
                worth = _own.Value;
                unit = OwnUnit();
            }
            bool plain = term.Literal && unit.IndexOf(' ') < 0;
            string text = plain ? term.Text + " " + unit
                : (term.Single ? term.Text : "(" + term.Text + ")") + " * " + (unit.IndexOf(' ') < 0 ? "1 " + unit : "(" + unit + ")");
            return new Term { Text = text, Size = new Quantity(term.Size.Value * worth, kind.Length, kind.Angle), Single = plain };
        }

        private string OwnUnit()
        {
            foreach (string name in new[] { "mm", "cm", "m", "in", "ft", "deg", "rad", "nm", "um", "km", "mil", "yd", "grad" })
            {
                Quantity unit = Unit(name).Value;
                if (unit.SameKind(_own) && unit.Value == _own.Value) return UnitText(name);
            }
            throw new NotReadable();
        }

        private Term Product()
        {
            Term total = Signed();
            while (Next() == '*' || Next() == '/')
            {
                char sign = Next();
                _at++;
                Term next = Signed();
                Quantity a = total.Size, b = next.Size;
                if (sign == '/' && b.Value == 0) throw new NotReadable();
                // "1 / 2 in" is half an inch in SolidCraft, and one over two inches here.
                string right = next.Single ? next.Text : "(" + next.Text + ")";
                total = new Term { Text = total.Text + " " + sign + " " + right,
                    Size = sign == '*' ? new Quantity(a.Value * b.Value, a.Length + b.Length, a.Angle + b.Angle)
                        : new Quantity(a.Value / b.Value, a.Length - b.Length, a.Angle - b.Angle) };
            }
            return total;
        }

        private Term Signed()
        {
            bool turned = false;
            while (Next() == '+' || Next() == '-')
            {
                turned ^= Next() == '-';
                _at++;
            }
            Term found = Power();
            if (!turned) return found;
            return new Term { Text = "-" + (found.Single ? found.Text : "(" + found.Text + ")"),
                Size = new Quantity(-found.Size.Value, found.Size.Length, found.Size.Angle) };
        }

        private Term Power()
        {
            Term found = Atom();
            if (!Take('^')) return found;
            bool turned = Take('-');
            Term size = Atom();
            // Whole powers only, and not "a^2^3", where programs differ in which one comes first.
            if (!size.Literal || !size.Size.IsNumber || size.Size.Value != Math.Floor(size.Size.Value)
                || size.Size.Value >= 16 || Next() == '^') throw new NotReadable();
            int power = (int)size.Size.Value * (turned ? -1 : 1);
            if (power < 0 && found.Size.Value == 0) throw new NotReadable();
            return new Term { Text = (found.Single ? found.Text : "(" + found.Text + ")") + " ^ "
                    + power.ToString(CultureInfo.InvariantCulture),
                Size = new Quantity(Math.Pow(found.Size.Value, power), found.Size.Length * power, found.Size.Angle * power) };
        }

        private Term Atom()
        {
            char c = Next();
            if (Take('('))
            {
                Term inner = Sum();
                if (!Take(')')) throw new NotReadable();
                return new Term { Text = "(" + inner.Text + ")", Size = inner.Size, Single = true };
            }
            if (c >= '0' && c <= '9' || c == '.') return Number();
            if (!IsNameStart(c)) throw new NotReadable();
            string name = Name();
            if (Take('('))
            {
                Term inner = Sum();
                if (!Take(')')) throw new NotReadable(); // a function of two values, such as max(a;b)
                return new Term { Text = name + "(" + inner.Text + ")", Size = Call(name, inner.Size), Single = true };
            }
            Quantity? value = _lookup(name);
            if (value == null)
            {
                if (name == "PI") return new Term { Text = name, Size = new Quantity(Math.PI, 0, 0), Single = true };
                throw new NotReadable();
            }
            // A number, a unit, and a name can't follow a name.
            if (!_names.Contains(name)) _names.Add(name);
            return new Term { Text = name, Size = value.Value, Single = true };
        }

        private string Name()
        {
            int start = _at;
            _at = NameEnd(_source, _at);
            return _source.Substring(start, _at - start);
        }

        private Term Number()
        {
            int start = _at;
            _at = NumberEnd(_source, _at);
            string digits = _source.Substring(start, _at - start).Replace(',', '.');
            double value;
            if (!Double.TryParse(digits, NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent, CultureInfo.InvariantCulture, out value)
                || Double.IsInfinity(value)) throw new NotReadable();
            if (digits[0] == '.') digits = "0" + digits;
            if (!IsNameStart(Next())) return new Term { Text = digits, Size = new Quantity(value, 0, 0), Literal = true, Single = true };
            string name = Name();
            Quantity? unit = Unit(name);
            if (unit == null) throw new NotReadable();
            Quantity size = new Quantity(value * unit.Value.Value, unit.Value.Length, unit.Value.Angle);
            if (size.IsNumber) return new Term { Text = digits, Size = size, Literal = true, Single = true };
            string text = UnitText(name);
            // Not single: behind "/" or before "^" it isn't sure that a unit belongs to its number alone.
            return new Term { Text = text.IndexOf(' ') < 0 ? digits + " " + text : "(" + digits + " * " + text + ")", Size = size };
        }

        // The functions that surely mean the same in SolidCraft.
        private static Quantity Call(string name, Quantity a)
        {
            switch (name)
            {
                case "sin": case "cos": case "tan":
                    // A plain number would leave open whether it is in degrees or radians.
                    if (a.Length != 0 || a.Angle != 1) throw new NotReadable();
                    double turned = name == "sin" ? Math.Sin(a.Value) : name == "cos" ? Math.Cos(a.Value) : Math.Tan(a.Value);
                    return new Quantity(Math.Abs(turned) < 1e-15 ? 0 : turned, 0, 0);
                case "floor": case "ceil":
                    // A length would be rounded in one program's unit.
                    if (!a.IsNumber) throw new NotReadable();
                    double whole = Math.Round(a.Value);
                    if (Near(a.Value, whole)) return new Quantity(whole, 0, 0);
                    return new Quantity(name == "floor" ? Math.Floor(a.Value) : Math.Ceiling(a.Value), 0, 0);
                case "exp":
                    if (!a.IsNumber) throw new NotReadable();
                    return new Quantity(Math.Exp(a.Value), 0, 0);
                case "abs": return new Quantity(Math.Abs(a.Value), a.Length, a.Angle);
                case "sqrt":
                    if (a.Value < 0 || a.Length % 2 != 0 || a.Angle % 2 != 0) throw new NotReadable();
                    return new Quantity(Math.Sqrt(a.Value), a.Length / 2, a.Angle / 2);
                default: throw new NotReadable();
            }
        }
    }
}
