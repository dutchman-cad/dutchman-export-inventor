using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>How two readings of one item are compared.</summary>
    public enum StateRule
    {
        /// <summary>Names, counts, orders, and switches: any change counts.</summary>
        Exact,
        /// <summary>Volumes and areas: relative tolerance.</summary>
        Relative,
        /// <summary>Points in centimeters and placement matrices: absolute tolerance on every number.</summary>
        Position,
        /// <summary>A flag an export could only set. When it was set before the export, it shows nothing.</summary>
        Flag
    }

    /// <summary>One value read from a design, or the reason there is none.</summary>
    public sealed class StateReading
    {
        public string Item;
        public StateRule Rule;
        public string Unit;
        /// <summary>A string, bool, int, double, double[], or string[]. Null when Reason is set.</summary>
        public object Value;
        public string Reason;
        /// <summary>True when this Inventor release has no such member, false when a read that should work failed.</summary>
        public bool MissingMember;
    }

    /// <summary>What the developer-only state check reads from a design, once before an export and once after it.</summary>
    public sealed class DesignState
    {
        private readonly List<StateReading> _readings = new List<StateReading>();
        private readonly Dictionary<string, StateReading> _byItem = new Dictionary<string, StateReading>(StringComparer.Ordinal);

        public IList<StateReading> Readings { get { return _readings; } }

        public StateReading Find(string item)
        {
            StateReading found;
            return _byItem.TryGetValue(item, out found) ? found : null;
        }

        public void Add(string item, object value, StateRule rule = StateRule.Exact, string unit = null)
        {
            if (value == null || !Finite(value))
            {
                AddMissing(item, value == null ? "Inventor returned nothing" : "Inventor returned a number that is not finite", false);
                return;
            }
            Put(new StateReading { Item = item, Value = value, Rule = rule, Unit = unit });
        }

        public void AddMissing(string item, string reason, bool missingMember)
        {
            Put(new StateReading { Item = item, Reason = reason, MissingMember = missingMember });
        }

        // Two things with one name stay two items.
        private void Put(StateReading reading)
        {
            string item = reading.Item;
            for (int n = 2; _byItem.ContainsKey(reading.Item); n++) reading.Item = item + " (" + n + ")";
            _byItem.Add(reading.Item, reading);
            _readings.Add(reading);
        }

        private static bool Finite(object value)
        {
            double[] numbers = value is double ? new[] { (double)value } : value as double[];
            if (numbers == null) return true;
            foreach (double d in numbers) if (double.IsNaN(d) || double.IsInfinity(d)) return false;
            return true;
        }
    }

    /// <summary>Whether an export left a design as it was, and what differs when it did not.</summary>
    public sealed class StateResult
    {
        /// <summary>True only when nothing differs and no read that should work failed.</summary>
        public bool Unchanged;
        public int Compared;
        public readonly JArr Differences = new JArr();
        /// <summary>Items that show nothing on this design or Inventor release, each with its reason.</summary>
        public readonly JArr NotChecked = new JArr();
        public bool Complete { get { return NotChecked.Count == 0; } }
    }

    public static class StateComparison
    {
        public const double RelativeTolerance = 1e-6;
        public const double PositionToleranceCm = 1e-6;

        public static StateResult Compare(DesignState before, DesignState after)
        {
            StateResult result = new StateResult();
            foreach (StateReading b in before.Readings) CompareItem(b.Item, b, after.Find(b.Item), result);
            foreach (StateReading a in after.Readings)
                if (before.Find(a.Item) == null) CompareItem(a.Item, null, a, result);
            // An empty reading proves nothing.
            result.Unchanged = result.Differences.Count == 0 && result.Compared > 0;
            return result;
        }

        private static void CompareItem(string item, StateReading b, StateReading a, StateResult result)
        {
            bool hasBefore = b != null && b.Reason == null, hasAfter = a != null && a.Reason == null;
            if (!hasBefore && !hasAfter && (b == null || b.MissingMember) && (a == null || a.MissingMember))
            {
                result.NotChecked.Add(new JObj().Add("item", item).Add("reason", (b ?? a).Reason));
                return;
            }
            if (!hasBefore || !hasAfter)
            {
                JObj gap = new JObj().Add("item", item);
                AddSide(gap, "before", b);
                AddSide(gap, "after", a);
                result.Differences.Add(gap);
                return;
            }
            result.Compared++;
            if (!Same(b.Value, a.Value, b.Rule))
            {
                JObj difference = new JObj().Add("item", item).Add("before", b.Value).Add("after", a.Value);
                if (b.Unit != null) difference.Add("unit", b.Unit);
                result.Differences.Add(difference);
            }
            else if (b.Rule == StateRule.Flag && (bool)b.Value)
                result.NotChecked.Add(new JObj().Add("item", item)
                    .Add("reason", "it was already set before the export, so it cannot show whether the export sets it"));
        }

        private static void AddSide(JObj to, string side, StateReading reading)
        {
            to.Add(side, reading == null ? null : reading.Value);
            if (reading == null) to.Add(side + "_reason", "not in the design");
            else if (reading.Reason != null) to.Add(side + "_reason", reading.Reason);
        }

        private static bool Same(object b, object a, StateRule rule)
        {
            if (b is double && a is double) return Near((double)b, (double)a, rule);
            double[] bn = b as double[], an = a as double[];
            if (bn != null && an != null)
            {
                if (bn.Length != an.Length) return false;
                for (int i = 0; i < bn.Length; i++) if (!Near(bn[i], an[i], rule)) return false;
                return true;
            }
            string[] bs = b as string[], names = a as string[];
            if (bs != null && names != null)
            {
                if (bs.Length != names.Length) return false;
                for (int i = 0; i < bs.Length; i++) if (!string.Equals(bs[i], names[i], StringComparison.Ordinal)) return false;
                return true;
            }
            return Equals(b, a);
        }

        private static bool Near(double b, double a, StateRule rule)
        {
            double off = Math.Abs(b - a);
            if (rule == StateRule.Relative) return off <= RelativeTolerance * Math.Max(Math.Abs(b), Math.Abs(a));
            if (rule == StateRule.Position) return off <= PositionToleranceCm;
            return b == a;
        }

        /// <summary>The JSON file of one design.</summary>
        public static JObj Report(string design, string inventor, string exporterBuild, string exportError,
            StateResult result, IEnumerable<string> notes)
        {
            JArr noteList = new JArr();
            foreach (string note in notes) noteList.Add(note);
            return new JObj().Add("design", design).Add("unchanged", result.Unchanged).Add("complete", result.Complete)
                .Add("inventor", inventor).Add("exporter_build", exporterBuild).Add("export_error", exportError)
                .Add("tolerances", new JObj().Add("volume_area_relative", RelativeTolerance).Add("position_cm", PositionToleranceCm))
                .Add("compared", result.Compared).Add("differences", result.Differences)
                .Add("not_checked", result.NotChecked).Add("notes", noteList);
        }
    }
}
