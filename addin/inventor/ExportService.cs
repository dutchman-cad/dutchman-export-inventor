using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using Inventor;
using Path = System.IO.Path;
using File = System.IO.File;
using Environment = System.Environment;

namespace Dutchman.Export.Inv
{
    /// <summary>What an export wrote and what it has to say about it.</summary>
    public sealed class ExportResult
    {
        public string ModelPath;
        public string ScriptPath;
        public bool Emitted;
        public bool? Validated;
        public List<string> Messages = new List<string>();
        public JObj Model;
    }

    /// <summary>Writes the neutral model, then runs the module program to emit and check the SolidCraft script.</summary>
    public static class ExportService
    {
        public const string ProgramName = "dutchman-export-inventor";
        public const string ScriptSuffix = ".solidcraft.json";

        /// <summary>The script path for a name picked in the Save dialog: exactly one ".solidcraft.json" suffix.</summary>
        public static string ScriptPathFor(string chosen)
        {
            string p = chosen;
            while (p.EndsWith(ScriptSuffix + ScriptSuffix, StringComparison.OrdinalIgnoreCase))
                p = p.Substring(0, p.Length - ScriptSuffix.Length);
            if (p.EndsWith(ScriptSuffix, StringComparison.OrdinalIgnoreCase)) return p;
            if (p.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) p = p.Substring(0, p.Length - ".json".Length);
            return p + ScriptSuffix;
        }

        public static string ModelPathFor(string scriptPath)
        {
            string b = scriptPath.EndsWith(ScriptSuffix, StringComparison.OrdinalIgnoreCase)
                ? scriptPath.Substring(0, scriptPath.Length - ScriptSuffix.Length)
                : Path.Combine(Path.GetDirectoryName(scriptPath) ?? "", Path.GetFileNameWithoutExtension(scriptPath));
            return b + ".model.json";
        }

        public static string AssemblyFolder()
        {
            return Path.GetDirectoryName(typeof(ExportService).Assembly.Location) ?? "";
        }

        /// <summary>DUTCHMAN_EXPORT_INVENTOR, then beside the add-in, then PATH.</summary>
        public static string FindProgram()
        {
            string env = Environment.GetEnvironmentVariable("DUTCHMAN_EXPORT_INVENTOR");
            if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
            string beside = Path.Combine(AssemblyFolder(), ProgramName + ".exe");
            if (File.Exists(beside)) return beside;
            return FindOnPath(ProgramName + ".exe");
        }

        public static string FindSolidCraftCli()
        {
            string env = Environment.GetEnvironmentVariable("SOLIDCRAFT_CLI");
            if (!string.IsNullOrEmpty(env) && File.Exists(env)) return env;
            string found = FindOnPath("solidcraft-cli.exe");
            return found ?? FindOnPath("solidcraft-cli") ?? DesignFiles.InstalledCli(new string[] {
                Environment.GetEnvironmentVariable("ProgramFiles"),
                Environment.GetEnvironmentVariable("ProgramW6432"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs") });
        }

        /// <summary>Build the script in SolidCraft and save the design beside it. Returns the sentence to show first.</summary>
        public static string SaveDesign(string scriptPath)
        {
            string cli = FindSolidCraftCli();
            if (cli == null)
                return "SolidCraft was not found, so there is no .sc design yet. Install SolidCraft and export again, "
                    + "or set SOLIDCRAFT_CLI to the full path of solidcraft-cli.exe.";
            string model = ModelPathFor(scriptPath);
            string design = DesignFiles.FreeDesignPath(model.Substring(0, model.Length - ".model.json".Length));
            string err;
            int code = Run(cli, new string[] { "run", scriptPath, "--save", design, "--quiet" }, out err, 600000);
            if (code == 0 && File.Exists(design)) return "Open this design in SolidCraft: " + design;
            string[] why = err.Trim().Split('\n');
            string last = why[why.Length - 1].Trim();
            return "SolidCraft could not build the design: " + (last.Length > 0 ? last : "it gave no reason");
        }

        private static string FindOnPath(string file)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in path.Split(Path.PathSeparator))
            {
                try
                {
                    if (dir.Length == 0) continue;
                    string p = Path.Combine(dir.Trim('"'), file);
                    if (File.Exists(p)) return p;
                }
                catch (ArgumentException) { }
            }
            return null;
        }

        /// <summary>Read the part and write only the model file.</summary>
        public static ExportResult ExportModel(Inventor.Application app, Document doc, string scriptPath)
        {
            ExportResult r = new ExportResult();
            r.ScriptPath = scriptPath;
            r.ModelPath = ModelPathFor(scriptPath);
            Extractor x = new Extractor(app, Path.GetDirectoryName(Path.GetFullPath(r.ModelPath)));
            r.Model = doc.DocumentType == DocumentTypeEnum.kAssemblyDocumentObject
                ? new AssemblyExtractor(app, Path.GetDirectoryName(Path.GetFullPath(r.ModelPath))).Extract((AssemblyDocument)doc)
                : x.Extract((PartDocument)doc);
            File.WriteAllText(r.ModelPath, Json.Write(r.Model, true) + "\n", new UTF8Encoding(false));
            return r;
        }

        /// <summary>Read the part, write the model, emit the script and, when solidcraft-cli is found, check it.</summary>
        public static ExportResult Export(Inventor.Application app, Document doc, string scriptPath)
        {
            ExportResult r = ExportModel(app, doc, scriptPath);
            string program = FindProgram();
            if (program == null)
            {
                r.Messages.Add("The model was written, but " + ProgramName + " was not found, so no SolidCraft script was made. "
                    + "Install the module in Dutchman (Settings > Modules) or put " + ProgramName + " on PATH.");
                return r;
            }
            string err;
            int code = Run(program, new string[] { "emit", r.ModelPath, "-o", r.ScriptPath }, out err, 120000);
            if (code != 0)
            {
                r.Messages.Add("emit failed: " + err.Trim());
                return r;
            }
            r.Emitted = true;
            foreach (string line in err.Split('\n'))
            {
                if (line.Trim().Length > 0) r.Messages.Add(line.Trim());
            }
            string cli = FindSolidCraftCli();
            if (cli == null)
            {
                r.Messages.Add("solidcraft-cli was not found, so the script was not checked.");
                return r;
            }
            string verr;
            int vcode = Run(program, new string[] { "validate", r.ModelPath, r.ScriptPath, "--solidcraft-cli", cli }, out verr, 600000);
            r.Validated = vcode == 0;
            if (vcode != 0) r.Messages.Add("The script built in SolidCraft does not match the Inventor body; see validate output.");
            return r;
        }

        private static string Quote(string a)
        {
            return "\"" + a.Replace("\"", "\\\"") + "\"";
        }

        public static int Run(string exe, string[] args, out string stderr, int timeoutMs)
        {
            List<string> q = new List<string>();
            foreach (string a in args) q.Add(Quote(a));
            ProcessStartInfo psi = new ProcessStartInfo(exe, string.Join(" ", q.ToArray()));
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardError = true;
            psi.RedirectStandardOutput = true;
            using (Process p = Process.Start(psi))
            {
                StringBuilder e = new StringBuilder();
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs d) { if (d.Data != null) e.AppendLine(d.Data); };
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs d) { };
                p.BeginErrorReadLine();
                p.BeginOutputReadLine();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch (Exception) { }
                    stderr = "timed out";
                    return 124;
                }
                p.WaitForExit();
                stderr = e.ToString();
                return p.ExitCode;
            }
        }
    }
}
