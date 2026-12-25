using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Dutchman.Export.Runner
{
    /// <summary>Takes jobs from a folder and answers beside them. One job at a time, only the actions of the table below.
    /// Everything that a job says is data; nothing of it is ever run.</summary>
    public sealed partial class Runner
    {
        private const long LargestJob = 100000;
        private const double ActionSeconds = 20 * 60;
        private delegate void Action(JObj job, JObj answer);

        private readonly Settings _settings;
        private readonly IInventor _inventor;
        private readonly IExporter _exporter;
        private readonly IDesktop _desktop;
        private readonly Beat _beat;
        private readonly Dictionary<string, Action> _actions = new Dictionary<string, Action>();
        /// <summary>A document that was opened or built here, or that Inventor loaded for one.</summary>
        private sealed class Own
        {
            /// <summary>How it looked after the last action on it, or null when that couldn't be read.</summary>
            public string Look;
            public bool HasWindow;
        }

        private readonly Dictionary<string, Own> _mine = new Dictionary<string, Own>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _stuck = new HashSet<string>();
        private readonly HashSet<string> _unread = new HashSet<string>();
        private readonly string _jobs, _running, _results;
        private string _job;
        private System.Action _note;

        public Runner(Settings settings, IInventor inventor, IExporter exporter, IDesktop desktop, Beat beat)
        {
            _settings = settings;
            _inventor = inventor;
            _exporter = exporter;
            _desktop = desktop;
            _beat = beat;
            _jobs = Make("jobs");
            _running = Make("running");
            _results = Make("results");
            _actions.Add("state", State);
            _actions.Add("open", Open);
            _actions.Add("export", Export);
            _actions.Add("close", Close);
            _actions.Add("build", Build);
            _actions.Add("quit", Quit);
        }

        private string Make(string name)
        {
            string path = Folders.Inside(_settings.Base, name);
            Directory.CreateDirectory(path);
            return path;
        }

        public void Log(string text)
        {
            try
            {
                File.AppendAllText(Path.Combine(_settings.Base, "runner.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + text + "\n", new UTF8Encoding(false));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // ---- jobs

        /// <summary>Do the job that an end of this program interrupted, else the oldest new one. False without any.</summary>
        public bool Once()
        {
            string[] left = Directory.GetFiles(_running, "*.json");
            Array.Sort(left, StringComparer.Ordinal);
            foreach (string path in left)
            {
                if (_stuck.Contains(Path.GetFileName(path))) continue;
                Do(path, true);
                return true;
            }
            List<string> found = new List<string>(Directory.GetFiles(_jobs, "*.json"));
            found.Sort(delegate(string a, string b) {
                int order = File.GetLastWriteTimeUtc(a).CompareTo(File.GetLastWriteTimeUtc(b));
                return order != 0 ? order : string.CompareOrdinal(a, b);
            });
            foreach (string path in found)
            {
                string name = Path.GetFileName(path), taken = Path.Combine(_running, name);
                if (!name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) continue; // Windows also finds longer endings
                try { File.Move(path, taken); } // first of all, so that no job is started twice
                catch (Exception why)
                {
                    if (!(why is IOException || why is UnauthorizedAccessException)) throw;
                    if (_unread.Add(name)) Log("can't take " + name + ": " + Said(why)); // the next ones get their turn
                    continue;
                }
                _unread.Remove(name);
                Do(taken, false);
                return true;
            }
            return false;
        }

        private void Do(string path, bool again)
        {
            double began = Clock.Now(), spent = 0;
            string name = Path.GetFileNameWithoutExtension(path);
            bool usable = Fields.IsName(name);
            string result = Path.Combine(_results, (usable ? name : "unusable-name") + ".json");
            JObj answer = new JObj().Add("job", name).Add("action", null).Add("state", "running").Add("why", null)
                .Add("run", Guid.NewGuid().ToString("N"));
            _job = name;
            _note = delegate {
                answer.Add("seconds", Math.Round(spent + Clock.Now() - began, 1));
                Folders.WriteJson(result, answer);
            };
            System.Action after = null;
            try
            {
                if (!usable) throw new Refused("a job's name has only letters, digits, and - _ .");
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0 || new FileInfo(path).Length > LargestJob)
                    throw new Refused("this isn't a small job file");
                JObj job;
                try { job = Folders.ReadJson(path); }
                catch (FormatException why) { throw new Refused(why.Message); }
                string action = job.Get("action") as string;
                if (action == null || !_actions.ContainsKey(action))
                    throw new Refused("the action is one of: " + string.Join(", ", new List<string>(_actions.Keys).ToArray()));
                if (again) spent = GoOn(result, answer);
                answer.Add("action", action);
                if (again && action != "export") throw new Refused("the runner ended during this job: send it again");
                Log((again ? "goes on: " : "start: ") + name + " " + action);
                _note();
                _beat.Begin(name, null, null, ActionSeconds);
                _actions[action](job, answer);
                string trouble = _beat.TakeTrouble();
                if (trouble != null) throw new Refused(trouble);
                answer.Add("state", "done");
                if (action == "quit") after = _inventor.Quit;
            }
            catch (Exception why)
            {
                string trouble = _beat.TakeTrouble();
                answer.Add("state", "failed").Add("why", trouble ?? Said(why));
                if (!(why is Refused)) Log("error in " + name + ": " + why);
            }
            finally
            {
                _beat.End();
                try { _note(); }
                catch (Exception why) { Log("can't write the answer of " + name + ": " + Said(why)); }
                try { File.Delete(path); }
                catch (Exception why) // without this it would start over at once
                {
                    _stuck.Add(Path.GetFileName(path));
                    Log("can't clear " + name + ": " + Said(why));
                }
                Log(answer.Get("state") + ": " + name + (answer.Get("why") == null ? "" : " (" + answer.Get("why") + ")"));
            }
            if (after == null) return;
            try { after(); }
            catch (Exception why) { Log("Inventor didn't end: " + Said(why)); }
        }

        /// <summary>Take over what the interrupted run had answered so far. Returns its seconds.</summary>
        private static double GoOn(string result, JObj answer)
        {
            try
            {
                JObj before = Folders.ReadJson(result);
                if (!Equals(before.Get("state"), "running")) return 0;
                foreach (KeyValuePair<string, object> item in before.Items) answer.Add(item.Key, item.Value);
                return before.Get("seconds") is double ? (double)before.Get("seconds") : 0;
            }
            catch (IOException) { return 0; }
            catch (FormatException) { return 0; }
        }

        internal static string Said(Exception why)
        {
            string text = string.IsNullOrEmpty(why.Message) ? why.GetType().Name : why.Message.Trim();
            return text.Length > 600 ? text.Substring(0, 600) : text;
        }

        // ---- Inventor and its documents

        /// <summary>Inventor answers, and it waits for no one.</summary>
        private void Connect()
        {
            string message = _inventor.Pid != 0 && _inventor.Alive() ? _desktop.Message(_inventor.Pid) : null;
            if (message == null)
            {
                bool fresh = !_inventor.Alive();
                _inventor.Connect(_settings.Start);
                if (fresh) _mine.Clear();
                message = _desktop.Message(_inventor.Pid);
            }
            if (message != null) throw new Refused("Inventor waits for an answer, so a person has to look at it: " + message);
            _beat.Answered(_inventor.Pid);
        }

        /// <summary>What is open. A document that was closed since, or that a person has opened in a window of its own,
        /// isn't the runner's anymore.</summary>
        private List<OpenDocument> Documents()
        {
            List<OpenDocument> found = _inventor.Documents();
            foreach (string key in new List<string>(_mine.Keys))
            {
                OpenDocument there = found.Find(delegate(OpenDocument each) { return string.Equals(each.Key, key, StringComparison.OrdinalIgnoreCase); });
                if (there == null || there.HasWindow && !_mine[key].HasWindow) _mine.Remove(key);
            }
            return found;
        }

        /// <summary>Between two jobs: note that Inventor answers, and which documents are still the runner's.</summary>
        public void Idle()
        {
            if (_inventor.Pid == 0 || !_inventor.Alive() || _desktop.Message(_inventor.Pid) != null) return;
            try
            {
                Documents();
                _beat.Answered(_inventor.Pid);
            }
            catch (Exception) { } // it is busy with something of the person's; the heartbeat shows since when
        }

        /// <summary>Whether closing the document would lose something that wasn't done here.</summary>
        private bool Changed(OpenDocument document)
        {
            if (!document.Dirty) return false;
            Own before;
            if (!_mine.TryGetValue(document.Key, out before) || before.Look == null) return true;
            return _inventor.Look(document.Key) != before.Look;
        }

        private List<OpenDocument> Unsaved()
        {
            return Documents().FindAll(Changed);
        }

        private int? CountUnsaved()
        {
            try { return Unsaved().Count; }
            catch (Exception why)
            {
                Log("the open documents couldn't be read: " + Said(why));
                return null;
            }
        }

        private HashSet<string> Keys()
        {
            HashSet<string> keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (OpenDocument each in Documents()) keys.Add(each.Key);
            return keys;
        }

        /// <summary>Note the documents that came with an action of the runner's own, also the parts of an assembly.</summary>
        private void NoteNew(HashSet<string> before)
        {
            foreach (OpenDocument each in Documents())
                if (!before.Contains(each.Key)) _mine[each.Key] = OwnNow(each);
        }

        private Own OwnNow(OpenDocument document)
        {
            Own own = new Own();
            own.Look = _inventor.Look(document.Key);
            own.HasWindow = document.HasWindow;
            return own;
        }

        private static string Titles(List<OpenDocument> documents)
        {
            return string.Join(", ", documents.ConvertAll<string>(delegate(OpenDocument each) { return each.Title; }).ToArray());
        }

        // ---- the short actions

        private void State(JObj job, JObj answer)
        {
            Fields.Only(job, "state", "action");
            Connect();
            answer.Add("inventor", _inventor.Version());
            JArr documents = new JArr();
            int unsaved = 0;
            foreach (OpenDocument each in Documents())
            {
                bool changed = Changed(each);
                if (changed) unsaved++;
                documents.Add(new JObj().Add("name", each.Title).Add("unsaved", changed).Add("ours", _mine.ContainsKey(each.Key)));
            }
            answer.Add("unsaved", unsaved).Add("documents", documents);
        }

        private void Open(JObj job, JObj answer)
        {
            Fields.Only(job, "open", "action", "file");
            Design design = DesignFile(Fields.Text(job, "file"));
            Connect();
            _beat.Begin(_job, design.Name, CountUnsaved(), ActionSeconds);
            HashSet<string> before = Keys();
            if (before.Contains(design.Path)) throw new Refused("it is open already");
            _inventor.Quiet(true);
            int? steps;
            try { steps = _inventor.Open(design.Path); }
            finally
            {
                _inventor.Quiet(false);
                NoteNew(before);
            }
            answer.Add("document", design.Name).Add("steps", steps.HasValue ? (object)steps.Value : null);
        }

        private void Build(JObj job, JObj answer)
        {
            BuildPlan plan = BuildPlan.Read(job);
            string output = Output(job, "made");
            string path = Folders.Inside(output, plan.Name + ".ipt");
            if (File.Exists(path) || Directory.Exists(path)) throw new Refused(plan.Name + ".ipt is there already: give the part another name");
            Connect();
            _beat.Begin(_job, plan.Name, CountUnsaved(), ActionSeconds);
            HashSet<string> before = Keys();
            BuildResult made;
            _inventor.Quiet(true);
            try { made = _inventor.Build(plan, path); }
            finally { _inventor.Quiet(false); }
            NoteNew(before);
            answer.Add("file", Folders.Below(_settings.Base, path)).Add("steps", made.Steps).Add("bodies", made.Bodies)
                .Add("volume_mm3", Math.Round(made.VolumeMm3, 4)).Add("area_mm2", Math.Round(made.AreaMm2, 4));
        }

        /// <summary>The output folder of a job, below the base folder and beside the runner's own folders.</summary>
        private string Output(JObj job, string otherwise)
        {
            string given = Fields.Text(job, "output", otherwise);
            string path = Folders.Inside(_settings.Base, given);
            string first = (Folders.Below(_settings.Base, path) ?? "").Split('/')[0];
            if (first.Length == 0) throw new Refused("output has to be a folder below the base folder");
            foreach (string own in new string[] { "jobs", "running", "results" })
                if (string.Equals(first, own, StringComparison.OrdinalIgnoreCase)) throw new Refused("the folder " + own + " is the runner's own");
            Directory.CreateDirectory(path);
            return path;
        }

        private void Close(JObj job, JObj answer)
        {
            Fields.Only(job, "close", "action");
            Connect();
            CloseMine(answer);
        }

        private void CloseMine(JObj answer)
        {
            answer.Add("closed", 0);
            List<OpenDocument> mine = Documents().FindAll(delegate(OpenDocument each) { return _mine.ContainsKey(each.Key); });
            List<OpenDocument> kept = mine.FindAll(Changed);
            // A part without a window goes away with its assembly, so the assembly has to stay.
            bool all = kept.Exists(delegate(OpenDocument each) { return !each.HasWindow; });
            int closed = 0;
            foreach (OpenDocument each in mine)
            {
                if (all || !each.HasWindow || kept.Contains(each)) continue;
                _inventor.Close(each.Key);
                _mine.Remove(each.Key);
                closed++;
            }
            answer.Add("closed", closed);
            // What Inventor had only loaded for them, and still holds.
            while (kept.Count == 0)
            {
                OpenDocument left = Documents().Find(delegate(OpenDocument each) { return !each.HasWindow && _mine.ContainsKey(each.Key); });
                if (left == null) break;
                _inventor.Close(left.Key); // it can take others with it
                _mine.Remove(left.Key);
            }
            if (kept.Count > 0)
                throw new Refused("these were changed by hand after the runner opened them, so they stay open: " + Titles(kept));
        }

        private void Quit(JObj job, JObj answer)
        {
            Fields.Only(job, "quit", "action");
            if (_inventor.Pid == 0 || !_inventor.Alive())
            {
                _inventor.Connect(false); // never start it only to end it
                _mine.Clear();
            }
            Connect();
            List<OpenDocument> unsaved = Unsaved();
            if (unsaved.Count > 0) throw new Refused("these have unsaved changes: " + Titles(unsaved));
            CloseMine(answer);
            unsaved = Documents().FindAll(delegate(OpenDocument each) { return each.Dirty; });
            if (unsaved.Count > 0) throw new Refused("these have unsaved changes: " + Titles(unsaved));
            answer.Add("quit", true);
        }
    }
}
