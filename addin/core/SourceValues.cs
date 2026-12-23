using System;
using System.Reflection;

namespace Dutchman.Export
{
    // Observations only: never use these values to decide replay support.
    public sealed class SourceValues
    {
        private readonly JArr _unread = new JArr();
        private readonly JObj _values = new JObj();

        public SourceValues() { _values.Add("replayable", false); }

        private SourceValues(bool refused) { if (refused) _values.Add("replayable", false); }

        /// <summary>Observations beside a feature that does replay, so they say nothing about replay.</summary>
        public static SourceValues OnReplayedFeature() { return new SourceValues(false); }

        public void Read(string field, Func<object> read) { Keep(field, read, false); }

        // For a value that Inventor may rightly not have: null leaves the field out without a diagnostic.
        public void ReadIfPresent(string field, Func<object> read) { Keep(field, read, true); }

        /// <summary>Reads one value into a nested object. A failure is listed at the top level under its path.</summary>
        public void Read(JObj target, string key, string path, Func<object> read)
        {
            object value = Observe(path, read);
            if (value != null) target.Add(key, value);
        }

        // For a value that belongs inside another one: the caller places it, a failure is still listed here.
        // Returns null when the value could not be read.
        public object Observe(string field, Func<object> read) { return Observe(field, read, false); }

        public void Unread(string field, string why) { _unread.Add(field + ": " + why); }

        public void Unread(string field, Exception why)
        {
            // Late-bound calls wrap the reason Inventor gave.
            while (why is TargetInvocationException && why.InnerException != null) why = why.InnerException;
            Unread(field, why.Message);
        }

        private void Keep(string field, Func<object> read, bool mayBeAbsent)
        {
            object value = Observe(field, read, mayBeAbsent);
            if (value != null) _values.Add(field, value);
        }

        private object Observe(string field, Func<object> read, bool mayBeAbsent)
        {
            try
            {
                object value = read();
                if (value == null && mayBeAbsent) return null;
                if (value == null) throw new InvalidOperationException("value is null");
                // The writer refuses such a number, which would lose the whole export.
                if (value is double && (Double.IsNaN((double)value) || Double.IsInfinity((double)value)))
                    throw new InvalidOperationException("value is not a finite number");
                return value;
            }
            catch (Exception ex) { Unread(field, ex); return null; }
        }

        public JObj Build() { return _values.Add("unread", _unread); }
    }
}
