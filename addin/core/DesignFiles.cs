using System;
using System.Collections.Generic;
using System.IO;

namespace Dutchman.Export
{
    /// <summary>Where an exported design is saved, and where SolidCraft's installer puts its command-line program.</summary>
    public static class DesignFiles
    {
        /// <summary>"base.sc", or the next free "base (2).sc": never a file that exists.</summary>
        public static string FreeDesignPath(string basePath)
        {
            string path = basePath + ".sc";
            for (int n = 2; File.Exists(path) || Directory.Exists(path); n++) path = basePath + " (" + n + ").sc";
            return path;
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
