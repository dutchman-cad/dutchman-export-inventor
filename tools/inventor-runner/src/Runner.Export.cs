using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Dutchman.Export.Runner
{
    public sealed partial class Runner
    {
        /// <summary>One design to export.</summary>
        private sealed class Design
        {
            /// <summary>What the record calls it: "file:" and the path in the folder of the designs.</summary>
            public string Key;
            /// <summary>Changes when the file does. Null: always exported.</summary>
            public string Version;
            public string Name, Path;
            /// <summary>Whether it is meant as it is open now.</summary>
            public bool IsOpen;
        }

        private static bool IsDesign(string path)
        {
            return path.EndsWith(".ipt", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".iam", StringComparison.OrdinalIgnoreCase);
        }

        private Design DesignFile(string given)
        {
            string path = Folders.Inside(_settings.Source, given);
            if (!File.Exists(path)) throw new Refused("the folder of the designs has no such file");
            if (!IsDesign(path)) throw new Refused("only parts (.ipt) and assemblies (.iam) can be exported");
            return DesignAt(path);
        }

        private Design DesignAt(string path)
        {
            FileInfo file = new FileInfo(path);
            Design found = new Design();
            found.Key = "file:" + Folders.Below(_settings.Source, path);
            found.Version = file.LastWriteTimeUtc.Ticks + "-" + file.Length;
            found.Name = Path.GetFileNameWithoutExtension(path);
            found.Path = path;
            return found;
        }

        private void FromFolder(string folder, List<Design> found, JArr unread)
        {
            string[] files, folders;
            try
            {
                files = Directory.GetFiles(folder);
                folders = Directory.GetDirectories(folder);
            }
            catch (Exception why)
            {
                if (!(why is IOException || why is UnauthorizedAccessException)) throw;
                unread.Add((Folders.Below(_settings.Source, folder) ?? ".") + ": " + Said(why));
                return;
            }
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
            foreach (string path in files)
            {
                if (!IsDesign(path)) continue;
                if (Folders.IsLink(path)) unread.Add(Folders.Below(_settings.Source, path) + ": this file is a link");
                else found.Add(DesignAt(path));
            }
            foreach (string path in folders)
            {
                // Inventor keeps the earlier versions of a file here.
                if (string.Equals(Path.GetFileName(path), "OldVersions", StringComparison.OrdinalIgnoreCase)) continue;
                if (Folders.IsLink(path)) unread.Add(Folders.Below(_settings.Source, path) + ": this folder is a link, so nothing in it was read");
                else FromFolder(path, found, unread);
            }
        }

        /// <summary>What is open in a window now, if it is a file of the designs or of a made-up part.</summary>
        private void FromOpen(List<Design> found, JArr unread)
        {
            foreach (OpenDocument each in Documents())
            {
                if (!each.HasWindow) continue;
                string source = Folders.Below(_settings.Source, each.Key), made = Folders.Below(_settings.Base, each.Key);
                if (!each.Saved) unread.Add(each.Title + ": it was never saved");
                else if (!IsDesign(each.Key)) unread.Add(each.Title + ": only parts and assemblies can be exported");
                else if (source == null && made == null) unread.Add(each.Title + ": it isn't in the folder of the designs");
                else
                {
                    Design design = new Design();
                    design.Key = (source != null ? "file:" + source : "made:" + made) + " (open)";
                    design.Name = Path.GetFileNameWithoutExtension(each.Key);
                    design.Path = each.Key;
                    design.IsOpen = true;
                    found.Add(design);
                }
            }
        }

        // ---- the record: one line for each event, so that a crash loses nothing

        private sealed class Record
        {
            public readonly Dictionary<string, JObj> Last = new Dictionary<string, JObj>();
            private readonly string _path;

            public Record(string path)
            {
                _path = path;
                if (!File.Exists(path)) return;
                byte[] whole = File.ReadAllBytes(path);
                int end = Array.LastIndexOf(whole, (byte)'\n') + 1;
                foreach (string text in Encoding.UTF8.GetString(whole, 0, end).Split('\n')) Take(text);
                if (end == whole.Length) return;
                // A last line without its end: a crash cut it off, or only its line break is missing.
                bool complete = Take(Encoding.UTF8.GetString(whole, end, whole.Length - end));
                using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.Read))
                {
                    if (complete) { file.Seek(0, SeekOrigin.End); file.WriteByte((byte)'\n'); }
                    else file.SetLength(end);
                }
            }

            private bool Take(string text)
            {
                if (text.Trim().Length == 0) return false;
                JObj line;
                try { line = JsonText.Read(text) as JObj; }
                catch (FormatException) { return false; }
                if (line == null || !(line.Get("key") is string) || !(line.Get("state") is string)) return false;
                Last[(string)line.Get("key")] = line;
                return true;
            }

            public void Write(JObj line)
            {
                JObj whole = new JObj().Add("time", DateTime.Now.ToString("s"));
                foreach (KeyValuePair<string, object> item in line.Items) whole.Add(item.Key, item.Value);
                Folders.AppendLine(_path, whole);
                Last[(string)line.Get("key")] = whole;
            }
        }

        private static int Number(JObj answer, string name)
        {
            object value = answer.Get(name);
            return value is int ? (int)value : value is double ? (int)(double)value : 0;
        }

        private static JObj Line(Design design, JObj answer, string state)
        {
            return new JObj().Add("key", design.Key).Add("version", design.Version).Add("design", design.Name)
                .Add("run", answer.Get("run")).Add("state", state).Add("why", null);
        }

        private void Export(JObj job, JObj answer)
        {
            Fields.Only(job, "export", "action", "folder", "file", "open", "output", "max_steps", "count", "again", "minutes");
            int ways = (job.Has("folder") ? 1 : 0) + (job.Has("file") ? 1 : 0) + (Fields.Flag(job, "open") ? 1 : 0);
            if (ways != 1) throw new Refused("an export names one of: folder, file, open");
            double most = Fields.Limit(job, "max_steps", double.PositiveInfinity), count = Fields.Limit(job, "count", double.PositiveInfinity);
            double limit = 60 * Math.Min(Fields.Limit(job, "minutes", 20), 24 * 60);
            bool again = Fields.Flag(job, "again");
            string output = Output(job, "exports");
            Record record = new Record(Folders.Inside(output, "designs.jsonl"));
            foreach (JObj line in new List<JObj>(record.Last.Values))
            {
                if ((string)line.Get("state") != "started") continue;
                record.Write(new JObj().Add("key", line.Get("key")).Add("version", line.Get("version")).Add("design", line.Get("design"))
                    .Add("run", line.Get("run")).Add("state", "ended Inventor").Add("why", "Inventor or the runner ended while this design was open"));
            }
            // What this job did before it was interrupted isn't done again, whatever the job says.
            HashSet<string> done = new HashSet<string>();
            foreach (KeyValuePair<string, JObj> item in record.Last)
                if (Equals(item.Value.Get("run"), answer.Get("run"))) done.Add(item.Key);
            foreach (string name in new string[] { "exported", "skipped", "failed" })
                if (!answer.Has(name)) answer.Add(name, 0);

            JArr unread = new JArr();
            List<Design> found = new List<Design>();
            if (job.Has("file")) found.Add(DesignFile(Fields.Text(job, "file")));
            else if (job.Has("folder"))
            {
                string top = Folders.Inside(_settings.Source, Fields.Text(job, "folder"));
                if (!Directory.Exists(top)) throw new Refused("the folder of the designs has no such folder");
                FromFolder(top, found, unread);
            }
            else
            {
                Connect();
                FromOpen(found, unread);
            }
            if (unread.Count > 0) answer.Add("unread", unread);

            int endedInARow = 0;
            foreach (Design design in found)
            {
                if (Number(answer, "exported") + Number(answer, "failed") >= count) break;
                if (done.Contains(design.Key)) continue;
                JObj known;
                if (!again && design.Version != null && record.Last.TryGetValue(design.Key, out known)
                    && Equals(known.Get("version"), design.Version))
                {
                    // Only a design that was too large before gets another look, when it fits now.
                    if (!Equals(known.Get("too_large"), true) || !(known.Get("steps") is double || known.Get("steps") is int)
                        || Convert.ToDouble(known.Get("steps")) > most) continue;
                }
                answer.Add("design", design.Name);
                _note();
                // Starting Inventor counts for the time of the design that needs it.
                _beat.Begin(_job, design.Name, null, limit);
                Connect();
                _beat.Begin(_job, design.Name, CountUnsaved(), limit);
                HashSet<string> before = Keys();
                List<string> untouched = Untouched();
                record.Write(Line(design, answer, "started"));
                JObj line = Line(design, answer, "failed");
                double began = Clock.Now();
                try { ExportOne(design, before, output, most, line); }
                catch (Refused why) { line.Add("state", "skipped").Add("why", why.Message); }
                catch (Exception why)
                {
                    line.Add("state", "failed").Add("why", Said(why));
                    Log("error in a design: " + why);
                }
                bool there = Settle(before, untouched);
                string trouble = _beat.TakeTrouble();
                if (trouble != null) line.Add("state", "failed").Add("why", trouble);
                bool ended = !_inventor.Alive();
                if (ended) line.Add("state", "ended Inventor").Add("why", trouble ?? "Inventor ended while this design was open");
                line.Add("seconds", Math.Round(Clock.Now() - began, 1));
                record.Write(line);
                string counted = ended ? "failed" : (string)line.Get("state");
                answer.Add(counted, Number(answer, counted) + 1);
                _note();
                if (ended)
                {
                    _mine.Clear();
                    if (++endedInARow >= 3) throw new Refused("Inventor ended at three designs one after the other: something else is wrong");
                    if (!_settings.Start) throw new Refused("Inventor ended. Start it, and send a new export: it goes on with the next design");
                }
                else
                {
                    endedInARow = 0;
                    if (!there) throw new Refused("Inventor doesn't answer, so a person has to look at it");
                }
            }
            answer.Add("design", null);
        }

        private void ExportOne(Design design, HashSet<string> before, string output, double most, JObj line)
        {
            if (!design.IsOpen && before.Contains(design.Path))
                throw new Refused("it is open in Inventor: close it, or export it with \"open\"");
            string script = DesignFiles.FreeScriptPath(Path.Combine(output, Folders.SafeName(design.Name) + ".sc"));
            string outBase = script.Substring(0, script.Length - ".solidcraft.json".Length);
            string stem = Path.GetFileName(outBase);
            _inventor.Quiet(true);
            ExportOutcome made;
            try { made = _exporter.Run(design.Path, outBase, most); }
            finally
            {
                // After a hang or a crash this isn't possible; then the setting goes with Inventor.
                try { if (_inventor.Alive()) _inventor.Quiet(false); }
                catch (Exception why) { Log("Inventor couldn't be set back: " + Said(why)); }
            }
            line.Add("steps", Box(made.Steps)).Add("bodies", Box(made.Bodies)).Add("unsupported", Box(made.Unsupported))
                .Add("matches", made.Matches.HasValue ? (object)made.Matches.Value : null).Add("model", made.Model).Add("sc", made.Design);
            if (made.TooLarge)
            {
                line.Add("too_large", true);
                throw new Refused("it has more than " + Fields.Plain(most) + " steps");
            }
            if (made.Error != null) throw new IOException(made.Error);
            List<string> named = new List<string>();
            named.Add(made.Model ?? stem + ".model.json");
            if (made.Design != null) named.Add(made.Design);
            Folders.OnDisk(output, stem, named);
            line.Add("state", "exported").Add("why", made.Note);
        }

        private static object Box(int? value) { return value.HasValue ? (object)value.Value : null; }

        /// <summary>The runner's own documents that nobody has changed by hand.</summary>
        private List<string> Untouched()
        {
            List<string> keys = new List<string>();
            foreach (OpenDocument each in Documents())
                if (_mine.ContainsKey(each.Key) && !Changed(each)) keys.Add(each.Key);
            return keys;
        }

        /// <summary>Wait until Inventor answers again, close what came with the design, and note how the runner's own documents
        /// look now: an export marks them as changed. False when Inventor doesn't answer.</summary>
        private bool Settle(HashSet<string> before, List<string> untouched)
        {
            double until = Clock.Now() + WatchRules.GraceSeconds + 60;
            while (_inventor.Alive())
            {
                try
                {
                    while (true)
                    {
                        List<OpenDocument> fresh = Documents().FindAll(delegate(OpenDocument each) { return !before.Contains(each.Key); });
                        // With a new window, a person has opened something, and these may be the parts of it.
                        if (fresh.Count == 0 || fresh.Exists(delegate(OpenDocument each) { return each.HasWindow; })) break;
                        _inventor.Close(fresh[fresh.Count - 1].Key); // it can take others with it
                        if (Documents().Exists(delegate(OpenDocument each) { return each.Key == fresh[fresh.Count - 1].Key; })) break;
                    }
                    foreach (OpenDocument each in Documents())
                        if (untouched.Contains(each.Key)) _mine[each.Key] = OwnNow(each);
                    _beat.Answered(_inventor.Pid);
                    return true;
                }
                catch (Exception why)
                {
                    if (Clock.Now() >= until)
                    {
                        Log("Inventor doesn't answer: " + Said(why));
                        return false;
                    }
                }
                Clock.Sleep(2000);
            }
            return false;
        }
    }
}
