using System;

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

        public void Read(string field, Func<object> read)
        {
            try
            {
                object value = read();
                if (value == null) throw new InvalidOperationException("value is null");
                _values.Add(field, value);
            }
            catch (Exception ex) { _unread.Add(field + ": " + ex.Message); }
        }

        public JObj Build() { return _values.Add("unread", _unread); }
    }
}
