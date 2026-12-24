using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Dutchman.Export
{
    /// <summary>
    /// The parameters of a part, and the formulas that the sizes of its steps have through them. Add every parameter,
    /// then <see cref="Settle"/>, then ask for the formula of a size.
    /// </summary>
    public sealed class PartParameters
    {
        private enum Source { User, Model, Linked, Reference }

        private sealed class Entry
        {
            public string Name, Expression, UnitName, Comment;
            public Source Source;
            public double Raw;
            public Quantity? Own;   // one of its unit; null for a unit that no size has
            public Formula Formula; // null: it is a plain number for the model
            public bool Named, Lost;

            public Quantity Size
            {
                get
                {
                    Quantity own = Own.Value;
                    // Inventor's own units are centimeters and radians.
                    return new Quantity(own.Length == 1 ? Raw * Units.CmToMmFactor : Raw, own.Length, own.Angle);
                }
            }
        }

        // The name that Inventor gives a dimension: d0, d1, ...
        private static readonly Regex Automatic = new Regex("^d[0-9]+$", RegexOptions.CultureInvariant);

        private readonly List<Entry> _entries = new List<Entry>();
        private readonly Dictionary<string, Entry> _byName = new Dictionary<string, Entry>();
        private readonly List<string> _lists = new List<string>(), _other = new List<string>();

        /// <summary>A parameter that the person made.</summary>
        public void AddUser(string name, string expression, string unit, double raw, string comment)
        {
            Add(Source.User, name, expression, unit, raw, comment);
        }

        /// <summary>A parameter that a feature or a sketch dimension made.</summary>
        public void AddModel(string name, string expression, string unit, double raw, string comment)
        {
            Add(Source.Model, name, expression, unit, raw, comment);
        }

        /// <summary>A parameter from a spreadsheet or another part. It is exported as the number that it is now.</summary>
        public void AddLinked(string name, string unit, double raw, string comment)
        {
            Add(Source.Linked, name, "", unit, raw, comment);
        }

        /// <summary>
        /// A parameter that measures the part. It follows the shape, and not the other way around, so it isn't exported,
        /// and a formula that uses it is a number.
        /// </summary>
        public void AddReference(string name, string unit, double raw)
        {
            Add(Source.Reference, name, "", unit, raw, "");
        }

        /// <summary>A parameter with a list of values to choose from. Its current one is exported.</summary>
        public void HasList(string name) { _lists.Add(name); }

        /// <summary>A parameter that is a text or a yes or no.</summary>
        public void NotANumber(string name) { if (!_other.Contains(name)) _other.Add(name); }

        public bool Has(string name) { return _byName.ContainsKey(name); }

        private void Add(Source source, string name, string expression, string unit, double raw, string comment)
        {
            if (String.IsNullOrEmpty(name) || _byName.ContainsKey(name)) return;
            Entry entry = new Entry { Source = source, Name = name, Expression = expression ?? "", UnitName = unit ?? "",
                Raw = raw, Comment = comment, Own = Formula.Unit(unit) };
            if (Double.IsNaN(raw) || Double.IsInfinity(raw)) { NotANumber(name); return; }
            _entries.Add(entry);
            _byName.Add(name, entry);
        }

        /// <summary>
        /// Translate every formula and write the parameters. What can't be kept goes into notes. They start with "Info:"
        /// because no shape changes through it.
        /// </summary>
        public void Settle(JArr parameters, Action<string> note)
        {
            foreach (Entry entry in _entries)
                if (entry.Source == Source.User || entry.Source == Source.Model) Translate(entry);
            foreach (Entry entry in _entries)
                entry.Named = entry.Source == Source.User || entry.Source == Source.Linked
                    || entry.Source == Source.Model && !Automatic.IsMatch(entry.Name);
            foreach (Entry entry in _entries)
                if (entry.Formula != null)
                    foreach (string name in entry.Formula.Names) _byName[name].Named = true;

            List<string> lost = new List<string>(), linked = new List<string>();
            foreach (Entry entry in _entries)
            {
                if (entry.Source == Source.Reference) continue;
                if (entry.Source == Source.Linked) linked.Add(entry.Name);
                else if (entry.Lost && entry.Named) lost.Add(entry.Name);
                parameters.Add(Write(entry));
            }
            Note(note, lost, "formulas that SolidCraft can't take over, so these parameters are plain numbers");
            Note(note, linked, "parameters linked from a spreadsheet or another part, exported as plain numbers");
            Note(note, _lists, "parameters with a list of values, exported with their current value only");
            Note(note, _other, "parameters that aren't a number, left out");
        }

        private static void Note(Action<string> note, List<string> names, string what)
        {
            if (names.Count == 0) return;
            List<string> shown = names.GetRange(0, Math.Min(5, names.Count));
            string more = names.Count > shown.Count
                ? " + " + (names.Count - shown.Count).ToString(CultureInfo.InvariantCulture) + " more" : "";
            note("Info: " + what + ": " + names.Count.ToString(CultureInfo.InvariantCulture)
                + " (" + String.Join(", ", shown.ToArray()) + more + ")");
        }

        private void Translate(Entry entry)
        {
            if (entry.Own != null) entry.Formula = Formula.Read(entry.Expression, entry.Own.Value, entry.Size, ValueOf);
            // A plain number that can't be read, such as 5' 3", loses nothing: the value is the same.
            if (entry.Formula != null) return;
            // A name that nobody knows is still something that the value follows.
            foreach (string name in Formula.NamesIn(entry.Expression))
                if (name != "PI") entry.Lost = true;
        }

        private Quantity? ValueOf(string name)
        {
            Entry entry;
            if (!_byName.TryGetValue(name, out entry) || entry.Own == null || entry.Source == Source.Reference) return null;
            return entry.Size;
        }

        /// <summary>
        /// As <see cref="TextOf"/>, for what Inventor has in the place of a size: a parameter, whose name
        /// <paramref name="name"/> reads, a number, or an expression.
        /// </summary>
        public string TextOfSize(Func<object> read, Func<object, string> name)
        {
            try
            {
                object size = read();
                string expression = size as string;
                if (expression != null)
                {
                    if (_byName.ContainsKey(expression.Trim())) return TextOf(expression.Trim());
                    foreach (string used in Formula.NamesIn(expression))
                        if (_byName.ContainsKey(used)) return "";
                    return null;
                }
                return size == null || size is IConvertible ? null : TextOf(name(size));
            }
            catch (Exception) { return ""; } // the number was read, and only its formula is unknown
        }

        /// <summary>Whether this parameter measures the part instead of driving it.</summary>
        public bool Measures(string name)
        {
            Entry entry;
            return name != null && _byName.TryGetValue(name, out entry) && entry.Source == Source.Reference;
        }

        /// <summary>
        /// A note for sketches and extrude ends that Inventor places on the part and the export at a fixed place. It only
        /// matters when a size follows a parameter.
        /// </summary>
        public static void FixedNote(Action<string> note, List<string> steps, bool follows)
        {
            if (follows) Note(note, steps, "steps that stay where they are when a parameter changes, though Inventor moves them with the part");
        }

        /// <summary>The formula of the parameter with this name, or null when it has none.</summary>
        public string FormulaOf(string name)
        {
            Entry entry;
            return _byName.TryGetValue(name, out entry) && entry.Formula != null ? entry.Formula.Text : null;
        }

        private static JObj Write(Entry entry)
        {
            // A unit that no size has keeps its own text, as before. No formula of a step uses it.
            string expression = entry.Formula != null ? entry.Formula.Text : entry.Own == null ? entry.Expression : NumberText(entry);
            JObj written = ModelBuilder.Parameter(entry.Name, entry.Source == Source.Model ? "model" : "user",
                expression, entry.UnitName.Trim(), entry.Raw, entry.Comment);
            if (entry.Source == Source.Model && entry.Named) written.Add("named", true);
            return written;
        }

        private static string NumberText(Entry entry)
        {
            Quantity size = entry.Size;
            return size.Length == 1 ? Json.Number(size.Value) + " mm"
                : size.Angle == 1 ? Json.Number(size.Value * 180 / Math.PI) + " deg" : Json.Number(size.Value);
        }

        /// <summary>
        /// The formula of a size that is this parameter: null for a plain number, and empty for a formula that can't
        /// be stated.
        /// </summary>
        public string TextOf(string name)
        {
            Entry entry;
            if (name == null || !_byName.TryGetValue(name, out entry)) return "";
            // A parameter that SolidCraft gets too is the clearest link: a change there reaches the step.
            if (entry.Source == Source.Reference || entry.Own == null) return "";
            if (entry.Named) return entry.Name;
            if (entry.Lost) return "";
            return entry.Formula == null || entry.Formula.Names.Count == 0 ? null : entry.Formula.Text;
        }
    }

    /// <summary>
    /// Collects the formulas of one step's sizes. Each size keeps its number. Where the exporter changes a value on the
    /// way, the text changes the same way.
    /// </summary>
    public sealed class StepFormulas
    {
        private readonly PartParameters _parameters;
        private readonly JObj _texts = new JObj();

        public StepFormulas(PartParameters parameters) { _parameters = parameters; }

        /// <summary>The size at <paramref name="path"/> has this formula. Null adds nothing.</summary>
        public StepFormulas Add(string path, string text)
        {
            if (text != null) _texts.Add(path, text);
            return this;
        }

        /// <summary>Whether a size of the step can follow a parameter.</summary>
        public bool Follows
        {
            get
            {
                foreach (KeyValuePair<string, object> text in _texts.Items)
                    if ((string)text.Value != "") return true;
                return false;
            }
        }

        /// <summary>Put the formulas into the step. Without any the step stays as it is.</summary>
        public JObj Write(JObj item)
        {
            if (_texts.Items.Count > 0) item.Add("formulas", _texts);
            return item;
        }

        /// <summary>The same size on the other side of its start.</summary>
        public static string Turned(string text) { return Wrapped(text, "-({0})"); }

        public static string Half(string text) { return Wrapped(text, "({0}) / 2"); }

        /// <summary>The text of a value that can come over with the other sign.</summary>
        public static string Signed(string text, bool turned) { return turned ? Turned(text) : text; }

        private static string Wrapped(string text, string form)
        {
            return String.IsNullOrEmpty(text) ? text : String.Format(CultureInfo.InvariantCulture, form, text);
        }

        /// <summary>
        /// The quotient of two sizes, such as the pitch of a coil that states its height and turns. A plain size needs
        /// its number. Null when both are plain.
        /// </summary>
        public static string Quotient(string over, string overNumber, string under, string underNumber)
        {
            if (over == null && under == null) return null;
            if (over == "" || under == "") return "";
            return "(" + (over ?? overNumber) + ") / (" + (under ?? underNumber) + ")";
        }

        public static string Millimeters(double cm) { return Json.Number(cm * Units.CmToMmFactor) + " mm"; }

        public static string Plain(double value) { return Json.Number(value); }

        /// <summary>
        /// The formulas of a circular pattern. SolidCraft takes the angle of the whole pattern. Inventor states either
        /// that, or with <paramref name="fit"/> false the angle from one copy to the next.
        /// </summary>
        public StepFormulas Circular(string count, int countNumber, string angle, double angleDeg, bool fit, bool full)
        {
            const string countPath = "parameters.count", anglePath = "parameters.angle";
            if (count == null && angle == null) return this;
            if (fit) return Add(countPath, count).Add(anglePath, angle);
            string step = angle ?? Json.Number(angleDeg) + " deg";
            string number = count ?? countNumber.ToString(CultureInfo.InvariantCulture);
            if (count == "" || angle == "") return Add(countPath, count == null ? null : "").Add(anglePath, "");
            if (!full) return Add(countPath, count).Add(anglePath, "(" + step + ") * ((" + number + ") - 1)");
            // A full turn is written as 360 degrees, without a copy on top of the first one. It stays one only when the
            // step is stated as the turn divided by the count.
            if (count != null && angle != null && IsFullTurn(angle, count)) return Add(countPath, count);
            return Add(countPath, count == null ? null : "").Add(anglePath, "");
        }

        private bool IsFullTurn(string angle, string count)
        {
            string text = angle;
            for (int i = 0; i < 2; i++)
            {
                string bare = text.Replace(" ", "");
                string counted = count.Replace(" ", "");
                if (bare == "360deg/" + counted || bare == "360deg/(" + counted + ")") return true;
                // The angle or the count can be a parameter of its own: then what that one says counts.
                string inner = _parameters.FormulaOf(text), innerCount = _parameters.FormulaOf(count);
                if (innerCount != null)
                {
                    string other = innerCount.Replace(" ", "");
                    if (bare == "360deg/" + other || bare == "360deg/(" + other + ")") return true;
                }
                if (inner == null) return false;
                text = inner;
            }
            return false;
        }
    }
}
