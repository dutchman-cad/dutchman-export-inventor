using System;
using System.Collections.Generic;
using System.IO;
using Dutchman.Export;
using Dutchman.Export.Runner;
using Job = Dutchman.Export.Runner.Runner;

/// <summary>The runner without Inventor: stand-ins take the place of Inventor, the exporter, and Windows. test_runner.py
/// compiles and runs this. All designs are made up.</summary>
public static class RunnerTests
{
    private static int _failed, _done;
    private static string _root;
    private static double _now;

    private static void Same(object wanted, object got, string what)
    {
        _done++;
        if (Equals(wanted, got)) return;
        _failed++;
        Console.WriteLine("FAILED " + what + ": wanted [" + wanted + "], got [" + got + "]");
    }

    private static void Refuses(string part, Action act, string what)
    {
        string said = null;
        try { act(); }
        catch (Refused why) { said = why.Message; }
        catch (FormatException why) { said = why.Message; }
        _done++;
        if (said != null && said.Contains(part)) return;
        _failed++;
        Console.WriteLine("FAILED " + what + ": wanted a refusal with [" + part + "], got [" + said + "]");
    }

    public static int Main()
    {
        Clock.Now = delegate { return _now; };
        Clock.Sleep = delegate(int ms) { _now += ms / 1000.0; };
        _root = Path.Combine(Path.GetTempPath(), "runner-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        try
        {
            foreach (Action test in new Action[] { Text, Paths, SettingsFile, Refusals, ExportsAFolder, GoesOnAfterACrash, StopsWhenItMayNotStart,
                GoesOnAfterItsOwnEnd, AMessageFailsOnlyItsDesign, OpenDesigns, NeverClosesWhatAPersonHasOpen, Quits, Rules, WatchEndsInventorOnlyWhenNothingIsLost,
                Plans, Builds, RefusedBuildLeavesNothing, Exporter })
            {
                try { test(); }
                catch (Exception why) { _failed++; Console.WriteLine("FAILED " + test.Method.Name + ": " + why); }
            }
        }
        finally { Directory.Delete(_root, true); }
        Console.WriteLine(_done + " checks, " + _failed + " failed");
        return _failed == 0 ? 0 : 1;
    }

    // ---- stand-ins

    private sealed class FakeInventor : IInventor
    {
        public List<OpenDocument> There = new List<OpenDocument>();
        public Dictionary<string, string> Looks = new Dictionary<string, string>();
        public List<string> Closed = new List<string>();
        public int Starts, Quits;
        public bool On = true;
        private int _pid;

        public OpenDocument Add(string key, bool dirty, bool window)
        {
            OpenDocument document = new OpenDocument();
            document.Key = key;
            document.Title = Path.GetFileName(key);
            document.Dirty = dirty;
            document.HasWindow = window;
            There.Add(document);
            Looks[key] = "as made";
            return document;
        }

        public void Crash() { On = false; There.Clear(); }
        public int Pid { get { return _pid; } }
        public bool Alive() { return _pid != 0 && On; }
        public void Connect(bool mayStart)
        {
            if (!On && !mayStart) throw new Refused("Inventor isn't open");
            if (!On || _pid == 0) _pid = 100 + ++Starts;
            On = true;
        }
        public string Version() { return "2022"; }
        public List<OpenDocument> Documents()
        {
            if (!On) throw new InvalidOperationException("it is gone");
            return new List<OpenDocument>(There);
        }
        public string Look(string key) { return Looks[key]; }
        public int? Open(string path) { Add(path, false, true); return 3; }
        public void Close(string key) { Closed.Add(key); There.RemoveAll(delegate(OpenDocument each) { return each.Key == key; }); }
        public void Quiet(bool on) { }
        public BuildResult Build(BuildPlan plan, string path)
        {
            File.WriteAllText(path, "part");
            Add(path, false, true);
            BuildResult made = new BuildResult();
            made.Steps = plan.Steps.Count;
            made.Bodies = 1;
            made.VolumeMm3 = 8000;
            return made;
        }
        public void Quit() { Quits++; On = false; }
    }

    private sealed class FakeExporter : IExporter
    {
        public List<string> Runs = new List<string>();
        public Func<string, ExportOutcome> Says;
        public int Steps = 5, Stops;

        public ExportOutcome Run(string document, string outBase, double maxSteps)
        {
            Runs.Add(Path.GetFileNameWithoutExtension(document));
            ExportOutcome said = Says == null ? null : Says(document);
            if (said != null) return said;
            said = new ExportOutcome();
            said.Steps = Steps;
            if (Steps > maxSteps) { said.TooLarge = true; return said; }
            File.WriteAllText(outBase + ".model.json", "{}");
            File.WriteAllText(outBase + ".sc", "design");
            said.Bodies = 1;
            said.Unsupported = 0;
            said.Matches = true;
            said.Model = Path.GetFileName(outBase) + ".model.json";
            said.Design = Path.GetFileName(outBase) + ".sc";
            return said;
        }

        public void Stop() { Stops++; }
    }

    private sealed class FakeDesktop : IDesktop
    {
        public string Shown;
        public int Closed, Ended;
        public string Message(int pid) { return Shown; }
        public void CloseMessage(int pid) { Closed++; }
        public bool End(int pid) { Ended = pid; return true; }
    }

    private sealed class Place
    {
        public Settings Settings = new Settings();
        public FakeInventor Inventor = new FakeInventor();
        public FakeExporter Exporter = new FakeExporter();
        public FakeDesktop Desktop = new FakeDesktop();
        public Beat Beat = new Beat();
        public Job Runner;
        private int _number;

        public Place(params string[] designs)
        {
            string root = Path.Combine(_root, Guid.NewGuid().ToString("N"));
            Settings.Base = Path.Combine(root, "base");
            Settings.Source = Path.Combine(root, "designs");
            Settings.Start = true;
            Directory.CreateDirectory(Settings.Base);
            Directory.CreateDirectory(Settings.Source);
            foreach (string name in designs)
            {
                string path = Path.Combine(Settings.Source, name);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, name);
            }
            Again();
        }

        /// <summary>A new runner in the same folders, as after its end.</summary>
        public void Again() { Runner = new Job(Settings, Inventor, Exporter, Desktop, Beat); }

        public string Source(string name) { return Path.Combine(Settings.Source, name); }

        public JObj Do(string job) { return Do("j" + ++_number, job); }

        public JObj Do(string name, string job)
        {
            File.WriteAllText(Path.Combine(Path.Combine(Settings.Base, "jobs"), name + ".json"), job.Replace('\'', '"'));
            Same(true, Runner.Once(), "the job " + name + " is taken");
            Same(0, Directory.GetFiles(Path.Combine(Settings.Base, "running")).Length, "nothing is left of the job " + name);
            string result = Path.Combine(Path.Combine(Settings.Base, "results"), name + ".json");
            return Folders.ReadJson(File.Exists(result) ? result : Path.Combine(Path.GetDirectoryName(result), "unusable-name.json"));
        }

        /// <summary>"clip exported, lid skipped": the last word on each design.</summary>
        public string Record()
        {
            Dictionary<string, string> last = new Dictionary<string, string>();
            List<string> order = new List<string>();
            foreach (string text in File.ReadAllLines(Path.Combine(Path.Combine(Settings.Base, "exports"), "designs.jsonl")))
            {
                JObj line = (JObj)JsonText.Read(text);
                string name = (string)line.Get("design");
                if (!order.Contains(name)) order.Add(name);
                last[name] = name + " " + line.Get("state");
            }
            return string.Join(", ", order.ConvertAll<string>(delegate(string name) { return last[name]; }).ToArray());
        }
    }

    // ---- text, paths, and settings

    private static void Text()
    {
        JObj read = (JObj)JsonText.Read("\uFEFF {\"a\": [1, -2.5e1, true, null], \"b\": \"x\\n\\u00fc\\\"\", \"c\": {}}");
        Same("{\"a\":[1,-25,true,null],\"b\":\"x\\n\u00fc\\\"\",\"c\":{}}", Json.Write(read, false), "JSON comes back as it was");
        foreach (string wrong in new string[] { "", "{", "{\"a\":1,}", "[1 2]", "01", "1 2", "{\"a\":1,\"a\":2}", "\"a", "nul", "1e999", "'a'" })
            Refuses("not valid JSON", delegate { JsonText.Read(wrong); }, "JSON " + wrong);
        Refuses("nested too deeply", delegate { JsonText.Read(new string('[', 100)); }, "deep JSON");
    }

    private static void Paths()
    {
        string folder = Path.Combine(_root, "paths");
        Directory.CreateDirectory(Path.Combine(folder, "small"));
        Same(Path.Combine(Path.Combine(folder, "small"), "clip.ipt"), Folders.Inside(folder, "small\\clip.ipt"), "a path below the folder");
        Same(folder, Folders.Inside(folder, "."), "the folder itself");
        foreach (string wrong in new string[] { "..\\x", "a/../../x", "/x", "\\\\other\\share", "C:\\x", "x:stream", "a?.ipt", "x.", "x ./y", "NUL", "com1.ipt", "" })
            Refuses("path", delegate { Folders.Inside(folder, wrong); }, "the path " + wrong);
        string outside = Path.Combine(_root, "outside");
        Directory.CreateDirectory(outside);
        try { Directory.CreateSymbolicLink(Path.Combine(folder, "link"), outside); }
        catch (IOException) { return; } // Windows without the right to make links
        catch (UnauthorizedAccessException) { return; }
        Refuses("link", delegate { Folders.Inside(folder, "link/x.ipt"); }, "a path through a link");
        Same("a_b", Folders.SafeName("a:b."), "a name for a file");
        Same("_con", Folders.SafeName("con"), "a name that is a device");
    }

    private static void SettingsFile()
    {
        string path = Path.Combine(_root, "settings.json"), root = Json.Write(Path.Combine(_root, "work"), false);
        File.WriteAllText(path, "{\"base\": " + root + ", \"source\": " + Json.Write(Path.Combine(Path.Combine(_root, "work"), "in"), false) + ", \"exporter\": \"x\"}");
        Refuses("two separate folders", delegate { Settings.Read(path); }, "designs below the base folder");
        File.WriteAllText(path, "{\"base\": \"work\", \"exporter\": \"x\"}");
        Refuses("full path", delegate { Settings.Read(path); }, "a base folder without its full path");
        File.WriteAllText(path, "{\"base\": " + root + ", \"exporter\": \"x\", \"start\": true}");
        Same(true, Settings.Read(path).Start, "settings without designs");
        Same(null, Settings.Read(path).Source, "settings without designs have no source");
    }

    // ---- jobs

    private static void Refusals()
    {
        Place place = new Place("clip.ipt");
        foreach (string[] each in new string[][] {
            new string[] { "{'action': 'run', 'code': 'x'}", "the action is one of: state, open, export, close, build, quit" },
            new string[] { "{'action': 'state', 'also': 1}", "unknown field also" },
            new string[] { "[1]", "no JSON object" }, new string[] { "{", "not valid JSON" },
            new string[] { "{'action': 'open', 'file': '../x.ipt'}", ".." },
            new string[] { "{'action': 'open', 'file': 'none.ipt'}", "no such file" },
            new string[] { "{'action': 'export'}", "one of: folder, file, open" },
            new string[] { "{'action': 'export', 'folder': '.', 'open': true}", "one of: folder, file, open" },
            new string[] { "{'action': 'export', 'folder': '.', 'count': 0}", "above 0" },
            new string[] { "{'action': 'export', 'folder': '.', 'output': 'jobs'}", "the runner's own" },
            new string[] { "{'action': 'export', 'folder': '.', 'output': '.'}", "below the base folder" } })
        {
            JObj answer = place.Do(each[0]);
            Same("failed", answer.Get("state"), each[0]);
            Same(true, ((string)answer.Get("why")).Contains(each[1]), each[0] + " says: " + answer.Get("why"));
        }
        Same("a job's name has only letters, digits, and - _ .", place.Do("a b", "{'action': 'state'}").Get("why"), "a name with a space");
        Same(0, place.Exporter.Runs.Count, "no refused job exported anything");
        place.Inventor.Add("new:Part1", true, true);
        JObj state = place.Do("{'action': 'state'}");
        Same("done", state.Get("state"), "the state");
        Same(1.0, state.Get("unsaved"), "the unsaved documents");
    }

    private static void ExportsAFolder()
    {
        Place place = new Place("b.ipt", "a.iam", "sub/c.ipt", "OldVersions/old.ipt", "notes.txt");
        JObj answer = place.Do("{'action': 'export', 'folder': '.', 'count': 2}");
        Same("done", answer.Get("state"), "an export");
        Same(2.0, answer.Get("exported"), "no more than count");
        Same("a exported, b exported", place.Record(), "the record");
        place.Do("{'action': 'export', 'folder': '.'}");
        Same("a b c", string.Join(" ", place.Exporter.Runs.ToArray()), "what is there already is left out");
        File.WriteAllText(place.Source("b.ipt"), "b has changed");
        place.Do("{'action': 'export', 'folder': '.'}");
        Same("a b c b", string.Join(" ", place.Exporter.Runs.ToArray()), "a changed design is exported again");
        Same(true, File.Exists(Path.Combine(Path.Combine(place.Settings.Base, "exports"), "b (2).sc")), "no export is replaced");
        Same("b has changed", File.ReadAllText(place.Source("b.ipt")), "the design itself isn't touched");

        Place large = new Place("a.ipt");
        large.Exporter.Steps = 50;
        Same(1.0, large.Do("{'action': 'export', 'folder': '.', 'max_steps': 30}").Get("skipped"), "a large design is skipped");
        large.Do("{'action': 'export', 'folder': '.', 'max_steps': 40}");
        Same(1, large.Exporter.Runs.Count, "it is still too large");
        large.Do("{'action': 'export', 'folder': '.', 'max_steps': 60}");
        Same("a exported", large.Record(), "it fits now");
    }

    private static void GoesOnAfterACrash()
    {
        Place place = new Place("a.ipt", "b.ipt", "c.ipt");
        place.Exporter.Says = delegate(string document) {
            if (!document.EndsWith("b.ipt")) return null;
            place.Inventor.Crash();
            ExportOutcome said = new ExportOutcome();
            said.Error = "the server is gone";
            return said;
        };
        JObj answer = place.Do("{'action': 'export', 'folder': '.'}");
        Same("done", answer.Get("state"), "the job goes on after a crash");
        Same("a exported, b ended Inventor, c exported", place.Record(), "the design that was open is noted");
        Same(2, place.Inventor.Starts, "Inventor was started again");
        place.Do("{'action': 'export', 'folder': '.'}");
        Same("a b c", string.Join(" ", place.Exporter.Runs.ToArray()), "it is left out from then on");
    }

    private static void StopsWhenItMayNotStart()
    {
        Place place = new Place("a.ipt", "b.ipt");
        place.Settings.Start = false;
        place.Exporter.Says = delegate(string document) { if (document.EndsWith("a.ipt")) place.Inventor.Crash(); return null; };
        JObj answer = place.Do("{'action': 'export', 'folder': '.'}");
        Same("failed", answer.Get("state"), "without the right to start Inventor");
        place.Inventor.On = true; // a person started it
        place.Do("{'action': 'export', 'folder': '.'}");
        Same("a ended Inventor, b exported", place.Record(), "a new job goes on with the next design");
    }

    private static void GoesOnAfterItsOwnEnd()
    {
        Place place = new Place("a.ipt", "b.ipt", "c.ipt");
        string exports = Path.Combine(place.Settings.Base, "exports");
        Directory.CreateDirectory(exports);
        string start = "{\"key\":\"file:NAME.ipt\",\"version\":\"1\",\"design\":\"NAME\",\"run\":\"r1\",\"state\":\"STATE\"}\n";
        File.WriteAllText(Path.Combine(exports, "designs.jsonl"), start.Replace("NAME", "a").Replace("STATE", "exported")
            + start.Replace("NAME", "b").Replace("STATE", "started") + "{\"key\":\"file:c.i");
        File.WriteAllText(Path.Combine(Path.Combine(place.Settings.Base, "results"), "e1.json"), "{\"state\":\"running\",\"run\":\"r1\",\"exported\":1,\"seconds\":7}");
        File.WriteAllText(Path.Combine(Path.Combine(place.Settings.Base, "running"), "e1.json"), "{\"action\":\"export\",\"folder\":\".\",\"again\":true}");
        Same(true, place.Runner.Once(), "the interrupted job is taken up");
        Same("a exported, b ended Inventor, c exported", place.Record(), "what it did isn't done again, also with again");
        JObj answer = Folders.ReadJson(Path.Combine(Path.Combine(place.Settings.Base, "results"), "e1.json"));
        Same(2.0, answer.Get("exported"), "it goes on counting");
        File.WriteAllText(Path.Combine(Path.Combine(place.Settings.Base, "running"), "b1.json"), "{\"action\":\"close\"}");
        place.Runner.Once();
        answer = Folders.ReadJson(Path.Combine(Path.Combine(place.Settings.Base, "results"), "b1.json"));
        Same("the runner ended during this job: send it again", answer.Get("why"), "every other job has to be sent again");
    }

    private static void AMessageFailsOnlyItsDesign()
    {
        Place place = new Place("a.ipt", "b.ipt");
        place.Exporter.Says = delegate(string document) {
            if (document.EndsWith("a.ipt")) place.Beat.Trouble(place.Beat.Read().Turn, "Inventor showed a message, and it was closed: Resolve");
            return null;
        };
        JObj answer = place.Do("{'action': 'export', 'folder': '.'}");
        Same("a failed, b exported", place.Record(), "a design with a message counts as failed");
        Same("done", answer.Get("state"), "the job goes on");
        place.Desktop.Shown = "Save changes?";
        Same(true, ((string)place.Do("{'action': 'state'}").Get("why")).Contains("Save changes?"), "with a message open, a person has to look");
    }

    private static void OpenDesigns()
    {
        Place place = new Place("a.ipt", "b.ipt");
        Same(3.0, place.Do("{'action': 'open', 'file': 'a.ipt'}").Get("steps"), "a design is opened");
        place.Inventor.Add(Path.Combine(_root, "elsewhere.ipt"), false, true);
        place.Inventor.Add("new:Part1", true, true);
        JObj answer = place.Do("{'action': 'export', 'open': true}");
        Same("a", string.Join(" ", place.Exporter.Runs.ToArray()), "only what is in the folder of the designs is exported");
        Same(2, ((JArr)answer.Get("unread")).Count, "the others are named");
        answer = place.Do("{'action': 'export', 'folder': '.'}");
        Same(1.0, answer.Get("skipped"), "an open design isn't exported from its file");
        Same(0, place.Inventor.Closed.Count, "nothing was closed");
    }

    private static void NeverClosesWhatAPersonHasOpen()
    {
        Place place = new Place("a.iam", "part.ipt", "mine.ipt");
        OpenDocument mine = place.Inventor.Add(place.Source("mine.ipt"), false, true);
        place.Do("{'action': 'open', 'file': 'a.iam'}");
        place.Do("{'action': 'open', 'file': 'part.ipt'}");
        OpenDocument part = place.Inventor.There.Find(delegate(OpenDocument each) { return each.Title == "part.ipt"; });
        part.Dirty = true;
        place.Inventor.Looks[part.Key] = "changed by hand";
        JObj answer = place.Do("{'action': 'close'}");
        Same("failed", answer.Get("state"), "a change by hand stops the close");
        Same(true, ((string)answer.Get("why")).Contains("part.ipt"), "it is named");
        Same("a.iam", Path.GetFileName(string.Join(" ", place.Inventor.Closed.ToArray())), "only the unchanged design is closed");
        place.Exporter.Says = delegate(string document) {
            place.Inventor.Add("new:Part7", true, false); // what a stopped export leaves behind
            return null;
        };
        place.Do("{'action': 'export', 'file': 'a.iam'}");
        Same(true, place.Inventor.Closed.Contains("new:Part7"), "what came with an export goes with it");
        Same(true, place.Inventor.There.Contains(mine) && place.Inventor.There.Contains(part), "what was open before stays open");
    }

    private static void Quits()
    {
        Place place = new Place("a.ipt");
        OpenDocument work = place.Inventor.Add("new:Part1", true, true);
        JObj answer = place.Do("{'action': 'quit'}");
        Same("failed", answer.Get("state"), "unsaved work keeps Inventor open");
        Same(0, place.Inventor.Quits, "Inventor wasn't asked to end");
        place.Inventor.There.Remove(work);
        place.Do("{'action': 'open', 'file': 'a.ipt'}");
        Same(true, place.Do("{'action': 'quit'}").Get("quit"), "without unsaved work it ends");
        Same(1, place.Inventor.Quits, "Inventor was asked to end once");
        Same("failed", place.Do("{'action': 'quit'}").Get("state"), "it isn't started only to end it");
        Same(1, place.Inventor.Starts, "it was started once");
    }

    // ---- the watch

    private static WatchState At(double spent, double? message, int closed, double? stopped, int? unsaved)
    {
        WatchState state = new WatchState();
        state.Working = true;
        state.Limit = 1200;
        state.Spent = spent;
        state.MessageFor = message;
        state.MessagesClosed = closed;
        state.SinceStopped = stopped;
        state.UnsavedBefore = unsaved;
        return state;
    }

    private static void Rules()
    {
        Same(WatchStep.Nothing, WatchRules.Next(new WatchState()), "without a job nothing is done");
        Same(WatchStep.Nothing, WatchRules.Next(At(1199, 59, 0, null, 0)), "in time");
        Same(WatchStep.CloseMessage, WatchRules.Next(At(100, 60, 0, null, 3)), "a message is closed");
        Same(WatchStep.StopExport, WatchRules.Next(At(400, 60, 3, null, 0)), "a message that comes again and again ends the export");
        Same(WatchStep.StopExport, WatchRules.Next(At(1200, null, 0, null, 0)), "the time limit");
        Same(WatchStep.Nothing, WatchRules.Next(At(1300, null, 0, 119, 0)), "Inventor gets time to come back");
        Same(WatchStep.EndInventor, WatchRules.Next(At(1400, null, 0, 120, 0)), "without unsaved work it is ended");
        Same(WatchStep.AskPerson, WatchRules.Next(At(1400, null, 0, 120, 1)), "with unsaved work never");
        Same(WatchStep.AskPerson, WatchRules.Next(At(1400, null, 0, 120, null)), "not known counts as unsaved");
    }

    private static void WatchEndsInventorOnlyWhenNothingIsLost()
    {
        foreach (int unsaved in new int[] { 0, 1 })
        {
            string folder = Path.Combine(_root, "watch" + unsaved);
            Directory.CreateDirectory(folder);
            Beat beat = new Beat();
            FakeDesktop desktop = new FakeDesktop();
            FakeExporter exporter = new FakeExporter();
            Watch watch = new Watch(beat, desktop, exporter, folder, 7, delegate(string text) { });
            beat.Answered(42);
            beat.Begin("e1", "clip", unsaved, 600);
            for (int i = 0; i < 400; i++) { watch.Tick(); _now += 2; }
            Same(1, exporter.Stops, "the export is stopped once");
            Same(unsaved == 0 ? 42 : 0, desktop.Ended, "Inventor is ended only without unsaved work");
            Same(true, beat.TakeTrouble() != null, "the design gets a reason");
            watch.Tick();
            JObj written = Folders.ReadJson(Path.Combine(folder, "heartbeat.json"));
            Same("clip", written.Get("design"), "the heartbeat names the design");
            Same(unsaved != 0, written.Get("ask") != null, "the heartbeat asks for a person");
        }
    }

    // ---- made-up parts

    private const string Box = "{'do': 'sketch', 'id': 's1', 'on': 'xy', 'draw': [{'rectangle': [[0, 0, 0], [40, 20, 0]]}]}, "
        + "{'do': 'extrude', 'id': 'e1', 'sketch': 's1', 'distance': 10}";

    private static BuildPlan Plan(string steps)
    {
        return BuildPlan.Read((JObj)JsonText.Read(("{'action': 'build', 'name': 'plate', 'steps': [" + steps + "]}").Replace('\'', '"')));
    }

    private static void Plans()
    {
        Same(4, Plan(Box + ", {'do': 'hole', 'id': 'h1', 'at': [10, 10, 10], 'diameter': 5, 'through': true}, "
            + "{'do': 'rectangular-pattern', 'of': ['h1'], 'axis': 'x', 'count': 3, 'spacing': 10}").Steps.Count, "a plate with holes");
        Plan("{'do': 'sketch', 'id': 's1', 'on': 'xy', 'draw': [{'rectangle': [[0, 0, 0], [40, 20, 0]]}]}, {'do': 'sheet', 'sketch': 's1', 'thickness': 2}, "
            + "{'do': 'flange', 'edges': [[0, 10, 2]], 'distance': 15}");
        foreach (string[] each in new string[][] {
            new string[] { "{'do': 'run', 'code': 'x'}", "step 1 (run): not a step this can draw" },
            new string[] { "{'do': 'sketch', 'on': 'xy', 'draw': [{'circle': [[0, 0, 0], 5]}]}", "leave no body" },
            new string[] { "{'do': 'extrude', 'sketch': 's1', 'distance': 10}", "no sketch s1" },
            new string[] { Box + ", {'do': 'fillet', 'edges': [[0, 0, 5]], 'radius': 0}", "step 3 (fillet): radius has to be more than 0" },
            new string[] { Box + ", {'do': 'fillet', 'edges': [[0, 0, 5]], 'size': 1}", "unknown field size" },
            new string[] { Box + ", {'do': 'hole', 'at': [1, 1, 10], 'diameter': 5}", "either depth or" },
            new string[] { Box + ", {'do': 'flange', 'edges': [[0, 0, 5]], 'distance': 5}", "needs a step \"sheet\"" },
            new string[] { Box + ", {'do': 'mirror', 'of': ['s1'], 'plane': 'yz'}", "no step with the id s1" },
            new string[] { Box + ", {'do': 'circular-pattern', 'of': ['e1'], 'axis': 'z', 'count': 2.5}", "whole number" },
            new string[] { Box.Replace("'distance': 10", "'distance': 10, 'operation': 'cut'"), "its operation is new" },
            new string[] { Box.Replace("40, 20, 0", "40, 20"), "a point [x, y, z] in mm" } })
            Refuses(each[1], delegate { Plan(each[0]); }, each[0]);
    }

    private static void Builds()
    {
        FakeApp app = new FakeApp();
        string path = Path.Combine(_root, "plate.ipt");
        BuildResult made = new PartBuilder(app, new FakeConstants()).Build(
            Plan(Box + ", {'do': 'hole', 'at': [10, 10, 10], 'diameter': 5, 'through': true}"), path);
        Same(7000.0, made.VolumeMm3, "the volume in mm3");
        Same(1, made.Bodies, "one body");
        Same("rectangle 0,0 4,2; extrude 1 kPositiveExtentDirection kNewBodyOperation; hole 0.5 kPositiveExtentDirection; deleted; hole 0.5 kNegativeExtentDirection",
            string.Join("; ", app.Said.ToArray()), "what was drawn, in cm, and the hole the way that takes something away");
        Same(path, app.Document.Saved, "it was saved as a new file");
        Same(false, app.Document.WasClosed, "it stays open");
    }

    private static void RefusedBuildLeavesNothing()
    {
        FakeApp app = new FakeApp();
        string path = Path.Combine(_root, "other.ipt");
        Refuses("step 3 (hole): 0 flat faces are at [10, 10, 5]", delegate {
            new PartBuilder(app, new FakeConstants()).Build(Plan(Box + ", {'do': 'hole', 'at': [10, 10, 5], 'diameter': 5, 'depth': 3}"), path);
        }, "a hole that is on no face");
        Same(true, app.Document.WasClosed, "the new part is closed again");
        Same(null, app.Document.Saved, "and never saved");
        app = new FakeApp();
        Refuses("step 3 (mirror): this Inventor doesn't have what the step needs", delegate {
            new PartBuilder(app, new FakeConstants()).Build(Plan(Box + ", {'do': 'mirror', 'of': ['e1'], 'plane': 'xy'}"), path);
        }, "a member that is missing fails only its step");
    }

    // ---- the exporter

    private static void Exporter()
    {
        Same("\"C:\\my parts\\a.ipt\" \"C:\\out\\\\\" \"--emit\"", BatchExporter.Line(new string[] { "C:\\my parts\\a.ipt", "C:\\out\\", "--emit" }), "arguments");
        ExportOutcome said = BatchExporter.Outcome((JObj)JsonText.Read(
            "{\"steps\":12,\"bodies\":1,\"unsupported\":2,\"matches\":null,\"model\":\"a.model.json\",\"note\":\"SolidCraft was not found\"}"));
        Same(12, said.Steps, "steps");
        Same(null, said.Matches, "not compared");
        Same(null, said.Error, "no error");
        Same("SolidCraft was not found", said.Note, "a note");
    }
}

// ---- Inventor's objects, as far as a plate with a hole needs them. Late-bound calls need public types.

public sealed class FakeConstants : IConstants
{
    public static readonly List<string> Names = new List<string>();
    public int Value(string type, string name)
    {
        if (!Names.Contains(name)) Names.Add(name);
        return Names.IndexOf(name);
    }
}

public sealed class FakeList
{
    public readonly List<object> Items = new List<object>();
    public int Count { get { return Items.Count; } }
    public object this[int number] { get { return Items[number - 1]; } }
    public void Add(object item) { Items.Add(item); }
}

public sealed class FakePoint
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public FakePoint(double x, double y, double z) { X = x; Y = y; Z = z; }
}

public sealed class FakeApp
{
    public readonly List<string> Said = new List<string>();
    public FakeDocument Document;
    public FakeApp TransientGeometry { get { return this; } }
    public FakeApp TransientObjects { get { return this; } }
    public FakeApp FileManager { get { return this; } }
    public FakeDocuments Documents { get { return new FakeDocuments(this); } }
    public object CreatePoint(double x, double y, double z) { return new FakePoint(x, y, z); }
    public object CreateObjectCollection() { return new FakeList(); }
    public object CreateEdgeCollection() { return new FakeList(); }
    public string GetTemplateFile(int type) { return "template"; }
}

public sealed class FakeDocuments
{
    private readonly FakeApp _app;
    public FakeDocuments(FakeApp app) { _app = app; }
    public object Add(int type, string template, bool visible) { return _app.Document = new FakeDocument(_app); }
}

public sealed class FakeDocument
{
    public string Saved;
    public bool WasClosed;
    public FakeDefinition ComponentDefinition { get; private set; }
    public FakeDocument(FakeApp app) { ComponentDefinition = new FakeDefinition(app); }
    public void Update() { }
    public void SaveAs(string path, bool copy) { Saved = path; File.WriteAllText(path, "part"); }
    public void Close(bool skipSave) { WasClosed = true; }
}

public sealed class FakeDefinition
{
    public readonly FakeApp App;
    public double Volume { get; set; }
    public double Area { get { return 28; } }
    public FakeDefinition MassProperties { get { return this; } }
    public FakeFeatures Features { get; private set; }
    public FakeList SurfaceBodies { get; private set; }
    public FakeList WorkPlanes { get; private set; }
    public FakeSketches Sketches { get; private set; }

    public FakeDefinition(FakeApp app)
    {
        App = app;
        Features = new FakeFeatures(this);
        SurfaceBodies = new FakeList();
        Sketches = new FakeSketches(app);
        WorkPlanes = new FakeList();
        WorkPlanes.Add(new FakePlane(new FakePoint(1, 0, 0)));
        WorkPlanes.Add(new FakePlane(new FakePoint(0, 1, 0)));
        WorkPlanes.Add(new FakePlane(new FakePoint(0, 0, 1)));
    }
}

public sealed class FakePlane
{
    public FakePoint Normal { get; private set; }
    public FakePlane Plane { get { return this; } }
    public FakePlane(FakePoint normal) { Normal = normal; }
}

/// <summary>The top of the plate: 4 x 2 cm at a height of 1 cm.</summary>
public sealed class FakeFace
{
    public int SurfaceType { get { return new FakeConstants().Value("SurfaceTypeEnum", "kPlaneSurface"); } }
    public object GetClosestPointTo(object point)
    {
        FakePoint p = (FakePoint)point;
        return new FakePoint(Math.Max(0, Math.Min(4, p.X)), Math.Max(0, Math.Min(2, p.Y)), 1);
    }
}

public sealed class FakeBody
{
    public FakeList Faces { get; private set; }
    public FakeBody() { Faces = new FakeList(); Faces.Add(new FakeFace()); }
}

public sealed class FakeSketches
{
    private readonly FakeApp _app;
    public FakeSketches(FakeApp app) { _app = app; }
    public object Add(object place, bool edges) { return new FakeSketch(_app, place is FakeFace ? 1 : 0); }
}

public sealed class FakeSketch
{
    private readonly FakeApp _app;
    private readonly double _height;
    public FakeSketch(FakeApp app, double height) { _app = app; _height = height; }
    public FakeSketch SketchLines { get { return this; } }
    public FakeSketch Profiles { get { return this; } }
    public FakeSketch SketchPoints { get { return this; } }
    public object ModelToSketchSpace(object point) { FakePoint p = (FakePoint)point; return new FakePoint(p.X, p.Y, 0); }
    public object SketchToModelSpace(object point) { FakePoint p = (FakePoint)point; return new FakePoint(p.X, p.Y, _height); }
    public object Add(object point) { return point; }
    public object AddForSolid() { return "profile"; }
    public object AddAsTwoPointRectangle(object a, object b)
    {
        FakePoint p = (FakePoint)a, q = (FakePoint)b;
        _app.Said.Add("rectangle " + p.X + "," + p.Y + " " + q.X + "," + q.Y);
        return this;
    }
}

public sealed class FakeFeature
{
    private readonly FakeApp _app;
    public FakeFeature(FakeApp app) { _app = app; }
    public int HealthStatus { get { return new FakeConstants().Value("HealthStatusEnum", "kUpToDateHealth"); } }
    public void Delete(bool keepSketch) { _app.Said.Add("deleted"); }
}

public sealed class FakeExtrude
{
    public int Operation, Way;
    public double Distance;
    public void SetDistanceExtent(double distance, int way) { Distance = distance; Way = way; }
}

public sealed class FakeFeatures
{
    private readonly FakeDefinition _of;
    public FakeFeatures(FakeDefinition of) { _of = of; }
    public int Count { get { return 2; } }
    public FakeFeatures ExtrudeFeatures { get { return this; } }
    public FakeFeatures HoleFeatures { get { return this; } }
    public object CreateExtrudeDefinition(object profile, int operation) { FakeExtrude made = new FakeExtrude(); made.Operation = operation; return made; }
    public object CreateSketchPlacementDefinition(object centers) { return centers; }

    public object Add(object definition)
    {
        FakeExtrude made = (FakeExtrude)definition;
        _of.App.Said.Add("extrude " + made.Distance + " " + FakeConstants.Names[made.Way] + " " + FakeConstants.Names[made.Operation]);
        _of.Volume = 8;
        _of.SurfaceBodies.Add(new FakeBody());
        return new FakeFeature(_of.App);
    }

    public object AddDrilledByThroughAllExtent(object place, double diameter, int way)
    {
        string name = FakeConstants.Names[way];
        _of.App.Said.Add("hole " + diameter.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + name);
        if (name == "kNegativeExtentDirection") _of.Volume = 7;
        return new FakeFeature(_of.App);
    }
}
