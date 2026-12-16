using System;
using System.Collections.Generic;
using System.IO;

namespace Dutchman.Export
{
    /// <summary>Where an exported design is saved, and where SolidCraft's installer puts its command-line program.</summary>
    public static class DesignFiles
    {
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

        /// <summary>The first installed solidcraft-cli.exe under the given base folders, or null.</summary>
        public static string InstalledCli(IEnumerable<string> bases)
        {
            foreach (string b in bases)
            {
                if (string.IsNullOrEmpty(b)) continue;
                string p = Path.Combine(Path.Combine(b, "SolidCraft"), "solidcraft-cli.exe");
                if (File.Exists(p)) return p;
            }
            return null;
        }
    }
}
