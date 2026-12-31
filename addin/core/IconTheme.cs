using System;

namespace Dutchman.Export
{
    /// <summary>The Inventor-facing adapter reads the UI theme only on the UI thread.</summary>
    public interface IIconTheme
    {
        string ActiveTheme { get; }
    }

    public sealed class IconTheme
    {
        private readonly IIconTheme _host;
        private bool? _dark;
        public IconTheme(IIconTheme host) { _host = host; }
        public bool Dark { get { return _dark ?? false; } }
        public bool Refresh()
        {
            string name;
            try { name = _host.ActiveTheme; }
            catch (Exception) { name = null; }
            // Older Inventor releases have no UI theme API. Retain the last usable value.
            if (string.IsNullOrEmpty(name)) return false;
            bool dark;
            if (name.IndexOf("dark", StringComparison.OrdinalIgnoreCase) >= 0) dark = true;
            else if (name.IndexOf("light", StringComparison.OrdinalIgnoreCase) >= 0) dark = false;
            else return false;
            if (_dark == dark) return false;
            _dark = dark;
            return true;
        }
    }
}
