using System;

namespace Dutchman.Export
{
    // Observations only: never use these values to decide replay support.
    public sealed class SourceValues
    {
        private readonly JArr _unread = new JArr();
        private readonly JObj _values = new JObj().Add("replayable", false);

        public void Read(string field, Func<object> read) { Keep(field, read, false); }

        // For a value that Inventor may rightly not have: null leaves the field out without a diagnostic.
        public void ReadIfPresent(string field, Func<object> read) { Keep(field, read, true); }

        public void Unread(string field, string why) { _unread.Add(field + ": " + why); }

        private void Keep(string field, Func<object> read, bool mayBeAbsent)
        {
            try
            {
                object value = read();
                if (value == null && mayBeAbsent) return;
                if (value == null) throw new InvalidOperationException("value is null");
                // The writer refuses such a number, which would lose the whole export.
                if (value is double && (Double.IsNaN((double)value) || Double.IsInfinity((double)value)))
                    throw new InvalidOperationException("value is not a finite number");
                _values.Add(field, value);
            }
            catch (Exception ex) { Unread(field, ex.Message); }
        }

        public JObj Build() { return _values.Add("unread", _unread); }
    }
}
