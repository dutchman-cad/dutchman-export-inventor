using System;

namespace Dutchman.Export
{
    // Observations only: never use these values to decide replay support.
    public sealed class SourceValues
    {
        private readonly JArr _unread = new JArr();
        private readonly JObj _values = new JObj().Add("replayable", false);

        public void Read(string field, Func<object> read)
        {
            object value = Observe(field, read);
            if (value != null) _values.Add(field, value);
        }

        // For a value that belongs inside another one: the caller places it, a failure is still listed here.
        // Returns null when the value could not be read.
        public object Observe(string field, Func<object> read)
        {
            try
            {
                object value = read();
                if (value == null) throw new InvalidOperationException("value is null");
                return value;
            }
            catch (Exception ex) { _unread.Add(field + ": " + ex.Message); return null; }
        }

        public JObj Build() { return _values.Add("unread", _unread); }
    }
}
