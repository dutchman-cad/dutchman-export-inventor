using System;
using System.IO;

namespace Dutchman.Export.Runner
{
    /// <summary>What install.ps1 wrote. A job can't change any of it.</summary>
    public sealed class Settings
    {
        /// <summary>The folder of the jobs, the answers, and everything that is written.</summary>
        public string Base;
        /// <summary>The folder with the person's designs. Only read. Null: only made-up parts.</summary>
        public string Source;
        /// <summary>dutchman-export-inventor-batch.exe of the installed exporter.</summary>
        public string Exporter;
        /// <summary>Inventor.exe, and the file that names Inventor's constants.</summary>
        public string Inventor, Interop;
        /// <summary>Whether the runner may start Inventor by itself.</summary>
        public bool Start;

        public static Settings Read(string path)
        {
            JObj given = Folders.ReadJson(path);
            Fields.Only(given, "settings.json", "base", "source", "exporter", "inventor", "interop", "start");
            Settings found = new Settings();
            found.Base = Full(Fields.Text(given, "base"), "base");
            string source = Fields.Text(given, "source", null);
            found.Source = source == null ? null : Full(source, "source");
            found.Exporter = Fields.Text(given, "exporter");
            found.Inventor = Fields.Text(given, "inventor", null);
            found.Interop = Fields.Text(given, "interop", null);
            found.Start = Fields.Flag(given, "start");
            if (found.Source != null && (Same(found.Base, found.Source) || Folders.Below(found.Base, found.Source) != null
                || Folders.Below(found.Source, found.Base) != null))
                throw new Refused("the base folder and the folder of the designs have to be two separate folders");
            return found;
        }

        private static string Full(string path, string what)
        {
            if (!Path.IsPathRooted(path)) throw new Refused("settings.json needs a full path as " + what);
            string full = Path.GetFullPath(path);
            return full.Length > 3 ? full.TrimEnd('\\', '/') : full;
        }

        private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    }
}
