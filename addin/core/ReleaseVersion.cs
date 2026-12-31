using System;
using System.Text.RegularExpressions;

namespace Dutchman.Export
{
    /// <summary>SemVer ordering, including numeric preview identifiers. Build metadata is ignored.</summary>
    public sealed class ReleaseVersion : IComparable<ReleaseVersion>
    {
        private static readonly Regex Pattern = new Regex(@"\Av?(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?\z");
        private readonly string[] _numbers;
        private readonly string[] _preview;
        public bool IsPreview { get { return _preview != null; } }

        private ReleaseVersion(string[] numbers, string[] preview) { _numbers = numbers; _preview = preview; }

        public static ReleaseVersion Parse(string text)
        {
            if (text == null || text.Length > 256) return null;
            Match m = Pattern.Match(text);
            if (!m.Success) return null;
            string[] preview = m.Groups[4].Success ? m.Groups[4].Value.Split('.') : null;
            if (preview != null)
                foreach (string p in preview)
                    if (Numeric(p) && p.Length > 1 && p[0] == '0') return null;
            return new ReleaseVersion(new[] { m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value }, preview);
        }

        private static bool Numeric(string s)
        {
            foreach (char c in s) if (c < '0' || c > '9') return false;
            return true;
        }

        private static int NumberCompare(string a, string b)
        {
            return a.Length == b.Length ? string.CompareOrdinal(a, b) : a.Length.CompareTo(b.Length);
        }

        public int CompareTo(ReleaseVersion other)
        {
            if (other == null) return 1;
            for (int i = 0; i < 3; i++)
            {
                int c = NumberCompare(_numbers[i], other._numbers[i]);
                if (c != 0) return c;
            }
            if (_preview == null) return other._preview == null ? 0 : 1;
            if (other._preview == null) return -1;
            for (int i = 0; i < Math.Min(_preview.Length, other._preview.Length); i++)
            {
                string a = _preview[i], b = other._preview[i];
                bool an = Numeric(a), bn = Numeric(b);
                int c = an && bn ? NumberCompare(a, b) : an != bn ? (an ? -1 : 1) : string.CompareOrdinal(a, b);
                if (c != 0) return c;
            }
            return _preview.Length.CompareTo(other._preview.Length);
        }
    }
}
