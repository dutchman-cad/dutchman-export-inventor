using System;
using System.Reflection;

namespace Dutchman.Export
{
    // Observations only: never use these values to decide replay support.
    public sealed class SourceValues
    {
        private readonly JArr _unread = new JArr();
        private readonly JObj _values = new JObj().Add("replayable", false);

        public void Read(string field, Func<object> read)
        {
            Read(_values, field, field, read);
        }

        /// <summary>Reads one value into a nested object. A failure is listed at the top level under its path.</summary>
        public void Read(JObj target, string key, string path, Func<object> read)
        {
            try
            {
                object value = read();
                if (value == null) throw new InvalidOperationException("value is null");
                target.Add(key, value);
            }
            catch (Exception ex) { Unread(path, ex); }
        }

        public void Unread(string path, Exception why)
        {
            // Late-bound calls wrap the reason Inventor gave.
            while (why is TargetInvocationException && why.InnerException != null) why = why.InnerException;
            _unread.Add(path + ": " + why.Message);
        }

        public JObj Build() { return _values.Add("unread", _unread); }
    }
}
