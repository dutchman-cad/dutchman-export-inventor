using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace Dutchman.Export
{
    public sealed class ReleaseNotice
    {
        public string Tag { get; private set; }
        public string Page { get; private set; }
        public ReleaseVersion Version { get; private set; }
        private ReleaseNotice(string tag, string page, ReleaseVersion version) { Tag = tag; Page = page; Version = version; }

        internal static ReleaseNotice Read(object value, bool allowPreview)
        {
            var o = value as Dictionary<string, object>;
            if (o == null) return null;
            object tag, page, draft, preview;
            if (!o.TryGetValue("tag_name", out tag) || !o.TryGetValue("html_url", out page) ||
                !o.TryGetValue("draft", out draft) || !(draft is bool) || (bool)draft ||
                !o.TryGetValue("prerelease", out preview) || !(preview is bool)) return null;
            ReleaseVersion version = ReleaseVersion.Parse(tag as string);
            if (version == null || version.IsPreview != (bool)preview || (!allowPreview && version.IsPreview)) return null;
            string expected = AddinInfo.ProjectPage + "/releases/tag/" + Uri.EscapeDataString((string)tag);
            if (!string.Equals(page as string, expected, StringComparison.Ordinal)) return null;
            return new ReleaseNotice((string)tag, expected, version);
        }

        internal JObj JsonValue()
        {
            return new JObj().Add("tag_name", Tag).Add("html_url", Page).Add("draft", false).Add("prerelease", Version.IsPreview);
        }

        public string Line(string installed)
        {
            return "New version " + Tag.TrimStart('v') + " is available (installed: " + installed + ").";
        }
    }

    public static class ReleaseAnswer
    {
        public const int Limit = 65536;
        internal static object ReadJson(string text)
        {
            if (text == null || text.Length > Limit) return null;
            try { return new JavaScriptSerializer { MaxJsonLength = Limit, RecursionLimit = 16 }.DeserializeObject(text); }
            catch (Exception) { return null; }
        }

        /// <summary>Stable installs read /latest; preview installs read one bounded page of releases.</summary>
        public static ReleaseNotice Read(string text, bool allowPreview)
        {
            object value = ReadJson(text);
            if (!allowPreview) return ReleaseNotice.Read(value, false);
            var rows = value as object[];
            if (rows == null) return null;
            ReleaseNotice best = null;
            foreach (object row in rows)
            {
                ReleaseNotice release = ReleaseNotice.Read(row, true);
                if (release != null && (best == null || release.Version.CompareTo(best.Version) > 0)) best = release;
            }
            return best;
        }
    }
}
