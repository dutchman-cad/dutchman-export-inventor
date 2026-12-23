using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Dutchman.Export
{
    /// <summary>An ordered JSON object. Keys keep the order they were added in.</summary>
    public sealed class JObj
    {
        private readonly List<KeyValuePair<string, object>> _items = new List<KeyValuePair<string, object>>();

        public JObj Add(string key, object value)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Key == key)
                {
                    _items[i] = new KeyValuePair<string, object>(key, value);
                    return this;
                }
            }
            _items.Add(new KeyValuePair<string, object>(key, value));
            return this;
        }

        /// <summary>Take a key out again, if it is there.</summary>
        public void Remove(string key)
        {
            _items.RemoveAll(delegate(KeyValuePair<string, object> item) { return item.Key == key; });
        }

        public object Get(string key)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Key == key) return _items[i].Value;
            }
            return null;
        }

        public bool Has(string key)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Key == key) return true;
            }
            return false;
        }

        public IList<KeyValuePair<string, object>> Items { get { return _items; } }
    }

    /// <summary>A JSON array.</summary>
    public sealed class JArr : List<object>
    {
        public JArr() { }

        public JArr(params object[] values)
        {
            AddRange(values);
        }
    }

    /// <summary>A small JSON writer. No dependencies, so it runs inside Inventor and in CI alike.</summary>
    public static class Json
    {
        public static string Write(object value, bool indent)
        {
            StringBuilder sb = new StringBuilder();
            WriteValue(sb, value, indent, 0);
            return sb.ToString();
        }

        private static void NewLine(StringBuilder sb, bool indent, int level)
        {
            if (!indent) return;
            sb.Append('\n');
            sb.Append(' ', level * 2);
        }

        private static void WriteValue(StringBuilder sb, object value, bool indent, int level)
        {
            if (value == null)
            {
                sb.Append("null");
            }
            else if (value is string)
            {
                WriteString(sb, (string)value);
            }
            else if (value is bool)
            {
                sb.Append((bool)value ? "true" : "false");
            }
            else if (value is double)
            {
                sb.Append(Number((double)value));
            }
            else if (value is float)
            {
                sb.Append(Number((double)(float)value));
            }
            else if (value is int || value is long || value is short || value is byte)
            {
                sb.Append(Convert.ToInt64(value).ToString(CultureInfo.InvariantCulture));
            }
            else if (value is JObj)
            {
                JObj o = (JObj)value;
                if (o.Items.Count == 0)
                {
                    sb.Append("{}");
                    return;
                }
                sb.Append('{');
                for (int i = 0; i < o.Items.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    NewLine(sb, indent, level + 1);
                    WriteString(sb, o.Items[i].Key);
                    sb.Append(indent ? ": " : ":");
                    WriteValue(sb, o.Items[i].Value, indent, level + 1);
                }
                NewLine(sb, indent, level);
                sb.Append('}');
            }
            else if (value is System.Collections.IEnumerable)
            {
                List<object> list = new List<object>();
                foreach (object x in (System.Collections.IEnumerable)value) list.Add(x);
                if (list.Count == 0)
                {
                    sb.Append("[]");
                    return;
                }
                bool flat = true;
                foreach (object x in list)
                {
                    if (x is JObj || x is System.Collections.IEnumerable && !(x is string)) flat = false;
                }
                sb.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(flat ? (indent ? ", " : ",") : ",");
                    if (!flat) NewLine(sb, indent, level + 1);
                    WriteValue(sb, list[i], indent, level + 1);
                }
                if (!flat) NewLine(sb, indent, level);
                sb.Append(']');
            }
            else
            {
                throw new ArgumentException("cannot write a " + value.GetType().Name + " as JSON");
            }
        }

        /// <summary>A number in the shortest form that reads back exactly. NaN and infinity are errors.</summary>
        public static string Number(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d))
            {
                throw new ArgumentException("a number is not finite");
            }
            if (d == Math.Floor(d) && Math.Abs(d) < 1e15)
            {
                return ((long)d).ToString(CultureInfo.InvariantCulture);
            }
            return d.ToString("R", CultureInfo.InvariantCulture);
        }

        private static void WriteString(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
