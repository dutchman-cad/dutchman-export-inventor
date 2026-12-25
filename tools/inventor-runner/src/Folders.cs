using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Dutchman.Export.Runner
{
    /// <summary>Paths that stay in their folder, and files that are written whole.</summary>
    public static class Folders
    {
        private static readonly string[] Devices = { "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$" };

        /// <summary>A path below `folder`, from a job. Refused when it could lead anywhere else, also through a link.
        /// The folder itself comes from the settings, so it may be a link or on another computer.</summary>
        public static string Inside(string folder, string path)
        {
            if (string.IsNullOrEmpty(folder)) throw new Refused("the settings have no source folder");
            if (string.IsNullOrEmpty(path)) throw new Refused("a path is missing");
            foreach (char c in path)
                if (c < 0x20 || "<>:\"|?*".IndexOf(c) >= 0) throw new Refused("a path is given from the folder of the settings on, without a drive and without the signs < > : \" | ? *");
            string[] parts = path.Replace('\\', '/').Split('/');
            if (parts[0].Length == 0) throw new Refused("a path is given from the folder of the settings on: it can't start with / or \\");
            string at = folder;
            foreach (string part in parts)
            {
                if (part.Length == 0 || part == ".") continue;
                if (part == "..") throw new Refused("a path can't have .. in it");
                // Windows drops these at the end, so the file would be another one than the one that was checked.
                if (part.EndsWith(" ", StringComparison.Ordinal) || part.EndsWith(".", StringComparison.Ordinal))
                    throw new Refused("no part of a path can end with a space or a dot");
                if (IsDevice(part)) throw new Refused("a path can't have the name of a device in it: " + part);
                at = Path.Combine(at, part);
                if (IsLink(at)) throw new Refused("this path goes through a link, which can lead out of the folder of the settings: " + part);
            }
            return at;
        }

        public static bool IsDevice(string name)
        {
            string stem = name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
            if (Array.IndexOf(Devices, stem) >= 0) return true;
            return stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) || stem.StartsWith("LPT", StringComparison.Ordinal))
                && stem[3] >= '0' && stem[3] <= '9';
        }

        /// <summary>`path` as it is seen from `folder`, with forward slashes, or null when it isn't below it.</summary>
        public static string Below(string folder, string path)
        {
            if (string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(path)) return null;
            string start = folder.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return path.StartsWith(start, StringComparison.OrdinalIgnoreCase) && path.Length > start.Length
                ? path.Substring(start.Length).Replace('\\', '/') : null;
        }

        /// <summary>Whether a file or folder is a link to another place. A file that OneDrive keeps online is none.</summary>
        public static bool IsLink(string path)
        {
            FileAttributes attributes;
            try { attributes = File.GetAttributes(path); }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
            if ((attributes & FileAttributes.ReparsePoint) == 0) return false;
            if (Path.DirectorySeparatorChar != '\\') return true;
            FindData data;
            IntPtr found = FindFirstFile(path, out data);
            if (found == new IntPtr(-1)) return true;
            FindClose(found);
            return (data.Tag & 0x20000000) != 0; // the bit of a tag that stands for another file or folder
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FindData
        {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME Created, Read, Written;
            public uint SizeHigh, SizeLow, Tag, Reserved;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string ShortName;
        }

        [DllImport("kernel32.dll", EntryPoint = "FindFirstFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr FindFirstFile(string path, out FindData data);
        [DllImport("kernel32.dll")]
        private static extern bool FindClose(IntPtr found);

        /// <summary>Replace a file in one step, so that a reader never sees half of it.</summary>
        public static void WriteJson(string path, JObj value)
        {
            string fresh = path + ".new";
            File.WriteAllText(fresh, Json.Write(value, true) + "\n", new UTF8Encoding(false));
            int[] waits = { 50, 200, 500, 1000 };
            for (int i = 0; ; i++)
            {
                try
                {
                    if (File.Exists(path)) File.Replace(fresh, path, null); else File.Move(fresh, path);
                    return;
                }
                catch (IOException) { if (i >= waits.Length) throw; } // somebody reads the old file
                catch (UnauthorizedAccessException) { if (i >= waits.Length) throw; }
                Thread.Sleep(waits[i]);
            }
        }

        public static JObj ReadJson(string path)
        {
            JObj found = JsonText.Read(File.ReadAllText(path, Encoding.UTF8)) as JObj;
            if (found == null) throw new FormatException("the file has no JSON object");
            return found;
        }

        /// <summary>Add one line, and come back when it is on the disk.</summary>
        public static void AppendLine(string path, JObj line)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(Json.Write(line, false) + "\n");
            using (FileStream file = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
            {
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }
        }

        /// <summary>Wait until every file of an export is on the disk. Only then may its line say `exported`.
        /// `named` are the files that the line will name.</summary>
        public static void OnDisk(string folder, string stem, IEnumerable<string> named)
        {
            foreach (string name in named)
            {
                FileInfo file = new FileInfo(Path.Combine(folder, name));
                if (!file.Exists || file.Length == 0) throw new IOException("the export left no file " + name + ", or an empty one");
            }
            foreach (string path in Directory.GetFiles(folder))
            {
                if (!Path.GetFileName(path).StartsWith(stem + ".", StringComparison.OrdinalIgnoreCase)) continue;
                int[] waits = { 200, 1000, 3000 };
                for (int i = 0; ; i++)
                {
                    try
                    {
                        using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) file.Flush(true);
                        break;
                    }
                    catch (IOException) { if (i >= waits.Length) throw; } // a virus scanner can hold a new file for a moment
                    Thread.Sleep(waits[i]);
                }
            }
        }

        /// <summary>A file name that Windows takes, made of the name of a design.</summary>
        public static string SafeName(string name)
        {
            StringBuilder safe = new StringBuilder();
            foreach (char c in name ?? "") safe.Append(c < 0x20 || "<>:\"/\\|?*".IndexOf(c) >= 0 ? '_' : c);
            string found = safe.ToString().Trim(' ', '.');
            if (found.Length > 100) found = found.Substring(0, 100).Trim(' ', '.');
            if (found.Length == 0) return "design";
            return IsDevice(found) ? "_" + found : found;
        }
    }
}
