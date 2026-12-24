using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Dutchman.Export
{
    /// <summary>Where an exported design is saved, and where SolidCraft's installer puts its command-line program.</summary>
    public static class DesignFiles
    {
        /// <summary>
        /// The name Inventor shows for a document. 2024: Document_DisplayName.htm. 2026: Document_FullDisplayName.htm, new
        /// in Inventor 2026.1. It is only a label. Where the library has neither, the fallback stands in for it, and
        /// missing is told why; any other error is thrown.
        /// </summary>
        public static string DocumentName(Type type, object document, string fallback, Action<string> missing)
        {
            try { return (string)InteropMember.ReadFirst(type, document, "DisplayName", "FullDisplayName"); }
            catch (MissingInteropMemberException ex)
            {
                if (missing != null) missing("the document's name could not be read: " + ex.Message);
                return fallback;
            }
        }

        /// <summary>The script path for the .sc name the user chose: the same name, or the next free "name (2)", so that
        /// neither the design nor the two files beside it replace anything.</summary>
        public static string FreeScriptPath(string chosen)
        {
            string b = chosen;
            foreach (string suffix in new string[] { ".sc", ".solidcraft.json" })
                if (b.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) { b = b.Substring(0, b.Length - suffix.Length); break; }
            string free = b;
            for (int n = 2; Taken(free); n++) free = b + " (" + n + ")";
            return free + ".solidcraft.json";
        }

        private static bool Taken(string b)
        {
            foreach (string suffix in new string[] { ".sc", ".solidcraft.json", ".model.json" })
                if (File.Exists(b + suffix) || Directory.Exists(b + suffix)) return true;
            return false;
        }

        /// <summary>"base.sc", or the next free "base (2).sc": never a file that exists.</summary>
        public static string FreeDesignPath(string basePath)
        {
            string path = basePath + ".sc";
            for (int n = 2; File.Exists(path) || Directory.Exists(path); n++) path = basePath + " (" + n + ").sc";
            return path;
        }

        /// <summary>Why "solidcraft-cli --version" ended with this code, or null when it ran. Windows gives the first two codes
        /// (0xC0000139 and 0xC0000135) when it lacks something the program needs, as before Windows 10.</summary>
        public static string StartProblem(int code)
        {
            if (code == 0) return null;
            if (code == unchecked((int)0xC0000139) || code == unchecked((int)0xC0000135))
                return "SolidCraft did not start. It needs Windows 10 or newer.";
            return "SolidCraft did not start (exit code " + code + "). Open SolidCraft once to see why, then export again.";
        }

        /// <summary>The oldest SolidCraft that builds everything this exporter writes.</summary>
        public static readonly Version OldestSolidCraft = new Version(0, 61, 0);

        /// <summary>The version in "solidcraft-cli 0.66.0", or null.</summary>
        public static Version ParseVersion(string printed)
        {
            Match m = Regex.Match(printed ?? "", @"(\d{1,6})\.(\d{1,6})\.(\d{1,6})");
            return m.Success ? new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)) : null;
        }

        /// <summary>The place of the newest version in the list, the first one on a tie; -1 when no version is known.</summary>
        public static int Newest(IList<Version> versions)
        {
            int best = -1;
            for (int i = 0; i < versions.Count; i++)
                if (versions[i] != null && (best < 0 || versions[i] > versions[best])) best = i;
            return best;
        }

        /// <summary>What to tell the user when this SolidCraft is too old, or null when it is new enough.</summary>
        public static string VersionProblem(Version version)
        {
            if (version == null || version >= OldestSolidCraft) return null;
            return "SolidCraft " + version + " is too old for this exporter. Install SolidCraft " + OldestSolidCraft.ToString(2) + " or newer and export again.";
        }

        /// <summary>The first installed solidcraft-cli.exe under the given base folders, or null.</summary>
        public static string InstalledCli(IEnumerable<string> bases)
        {
            List<string> all = InstalledClis(bases);
            return all.Count > 0 ? all[0] : null;
        }

        /// <summary>Every installed solidcraft-cli.exe under the given base folders.</summary>
        public static List<string> InstalledClis(IEnumerable<string> bases)
        {
            List<string> found = new List<string>();
            foreach (string b in bases)
            {
                if (string.IsNullOrEmpty(b)) continue;
                string p = Path.Combine(Path.Combine(b, "SolidCraft"), "solidcraft-cli.exe");
                if (File.Exists(p) && !found.Contains(p)) found.Add(p);
            }
            return found;
        }
    }
}
