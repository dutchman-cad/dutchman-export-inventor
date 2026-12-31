using System;
using System.IO;
using Dutchman.Export;

namespace Dutchman.Export.Tests
{
    public static partial class Program
    {
        private sealed class MemoryVersionStore : INewVersionStore
        {
            public string Text;
            public bool Fail;
            public NewVersionState Load() { return NewVersionState.Read(Text); }
            public bool Reserve(DateTime now, string state)
            {
                NewVersionState old = Load();
                if (!old.Enabled || (old.AskedAtUtc.HasValue && now - old.AskedAtUtc.Value < TimeSpan.FromDays(1))) return false;
                Save(state);
                return true;
            }
            public void Save(string state)
            {
                if (Fail) throw new IOException("read only");
                Text = state;
            }
        }
        private sealed class FakeReleases : IReleaseSource
        {
            public string Answer;
            public bool Fail, Preview;
            public int Calls;
            public Action DuringRequest;
            public string Ask(bool previews)
            {
                Calls++; Preview = previews;
                if (DuringRequest != null) DuringRequest();
                if (Fail) throw new IOException("offline");
                return Answer;
            }
        }
        private static string ReleaseRow(string tag, bool preview)
        {
            return Json.Write(new JObj().Add("tag_name", tag)
                .Add("html_url", AddinInfo.ProjectPage + "/releases/tag/" + Uri.EscapeDataString(tag))
                .Add("prerelease", preview).Add("draft", false), false);
        }
        private static void NewVersionTests()
        {
            Check(ReleaseVersion.Parse(AddinInfo.Version) != null, "shipped add-in has a SemVer version");
            Check(ReleaseVersion.Parse("v0.10.0").CompareTo(ReleaseVersion.Parse("v0.9.0")) > 0, "v0.10 sorts after v0.9 numerically");
            Check(ReleaseVersion.Parse("1.0.0-preview.10").CompareTo(ReleaseVersion.Parse("1.0.0-preview.9")) > 0, "preview identifiers sort numerically");
            string[] ordered = { "1.0.0-alpha", "1.0.0-alpha.1", "1.0.0-alpha.beta", "1.0.0-beta", "1.0.0-beta.2", "1.0.0-beta.11", "1.0.0-rc.1", "1.0.0" };
            for (int i = 1; i < ordered.Length; i++)
                Check(ReleaseVersion.Parse(ordered[i-1]).CompareTo(ReleaseVersion.Parse(ordered[i])) < 0, "SemVer order " + ordered[i]);
            Check(ReleaseVersion.Parse("1.0.0+one").CompareTo(ReleaseVersion.Parse("v1.0.0+two")) == 0, "build metadata does not order releases");
            Check(ReleaseVersion.Parse("999999999999999999999.0.0").CompareTo(ReleaseVersion.Parse("10.0.0")) > 0, "large numeric components do not overflow");
            foreach (string text in new[] { null, "", "0.10", "01.0.0", "1.0.0-preview.01", "1.0.0-", "1.0.0\n", " 1.0.0", "1.0.0-\u00e9", new string('1', 257) })
                Check(ReleaseVersion.Parse(text) == null, "invalid version is ignored: " + text);

            string stable = ReleaseRow("v0.10.0", false), preview = ReleaseRow("v0.11.0-preview.2", true);
            Check(ReleaseAnswer.Read(stable, false).Tag == "v0.10.0", "stable release answer");
            Check(ReleaseAnswer.Read(preview, false) == null, "stable users never receive previews");
            Check(ReleaseAnswer.Read("[" + stable + "," + preview + "]", true).Tag == "v0.11.0-preview.2", "preview users receive newest valid version, regardless of response order");
            Check(ReleaseAnswer.Read("[" + preview + "," + ReleaseRow("v0.11.0", false) + "]", true).Tag == "v0.11.0", "final release follows same-version preview");
            Check(ReleaseAnswer.Read("[" + stable + ",{}]", true).Tag == "v0.10.0", "broken row does not hide valid release");
            foreach (string text in new[] { null, "", "{", "null", "[]", "{}", new string('x', ReleaseAnswer.Limit+1),
                stable.Replace("\"draft\":false", "\"draft\":true"), stable.Replace("\"draft\":false", "\"draft\":\"false\""),
                stable.Replace("\"prerelease\":false", "\"prerelease\":true"), stable.Replace(AddinInfo.ProjectPage, "https://example.invalid"),
                stable.Replace("releases/tag/v0.10.0", "releases/tag/v0.10.0?tracking=1"), stable.Replace("v0.10.0", "broken") })
                Check(ReleaseAnswer.Read(text, false) == null, "broken or untrusted release answer ignored");
            Check(ReleaseAnswer.Read(stable, true) == null, "preview endpoint must return a list");

            DateTime now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            var store = new MemoryVersionStore();
            var source = new FakeReleases { Answer = stable };
            Action work = null;
            var check = new NewVersionCheck("0.9.0", store, source, () => now, action => work = action);
            check.Start(); check.Start();
            Check(source.Calls == 0 && work != null, "Start queues work without asking on the caller thread");
            var secondProcess = new NewVersionCheck("0.9.0", store, source, () => now, action => action());
            work();
            secondProcess.Start();
            Check(source.Calls == 1 && !source.Preview && check.Notice().Tag == "v0.10.0", "one background attempt supplies cached notice");
            Check(check.Notice().Line("0.9.0") == "New version 0.10.0 is available (installed: 0.9.0).", "notice is one line");
            check.Notice(); check.Notice(); check.Start();
            Check(source.Calls == 1, "reading a notice never makes a request");
            now = now.AddHours(23);
            new NewVersionCheck("0.9.0", store, source, () => now, action => action()).Start();
            Check(source.Calls == 1, "attempt persists across restart, not just calendar dates");
            now = now.AddHours(1);
            Check(check.Notice() == null, "notice expires at exactly 24 hours");
            check.Start(); work();
            Check(source.Calls == 2, "request allowed at exactly 24 hours");
            now = now.AddDays(-2);
            var rollback = new NewVersionCheck("0.9.0", store, source, () => now, action => action());
            rollback.Start();
            Check(source.Calls == 2 && rollback.Notice() == null, "clock rollback suppresses requests and future-dated notices");
            now = now.AddDays(3);
            rollback.Start();
            Check(source.Calls == 3, "clock catching up allows the next daily request");
            source.Fail = true;
            now = now.AddDays(1); rollback.Start(); rollback.Start();
            Check(source.Calls == 4 && rollback.Notice() == null, "failed request silent, remembered, and not immediately retried");
            source.Fail = false; source.Answer = "{";
            now = now.AddDays(1); rollback.Start();
            Check(source.Calls == 5 && rollback.Notice() == null, "broken answer clears old notice and remembers attempt");
            Check(rollback.SetEnabled(false), "switch can be saved");
            now = now.AddDays(1); rollback.Start();
            var disabled = new NewVersionCheck("0.9.0", store, source, () => now, action => action());
            disabled.Start();
            Check(!disabled.Enabled && source.Calls == 5 && disabled.Notice() == null, "off survives restart and prevents all checks");

            source.Answer = "[" + preview + "," + stable + "]";
            var previewCheck = new NewVersionCheck("0.10.0-preview.1", new MemoryVersionStore(), source, () => now, action => action());
            previewCheck.Start();
            Check(source.Preview && previewCheck.Notice().Tag == "v0.11.0-preview.2", "preview install uses preview endpoint");
            var cached = new MemoryVersionStore { Text = new NewVersionState { AskedAtUtc = now, Release = previewCheck.Notice() }.Write() };
            Check(new NewVersionCheck("0.10.0", cached, source, () => now, action => action()).Notice() == null, "cached preview cannot leak into stable install");
            source.Answer = "[" + ReleaseRow("v0.10.0", false) + "]";
            var final = new NewVersionCheck("0.10.0-preview.9", new MemoryVersionStore(), source, () => now, action => action());
            final.Start();
            Check(final.Notice().Tag == "v0.10.0", "preview can update to a final release");
            source.Answer = stable;
            var same = new NewVersionCheck("0.10.0", new MemoryVersionStore(), source, () => now, action => action());
            same.Start(); Check(same.Notice() == null, "equal version is not an update");
            var newer = new NewVersionCheck("0.11.0", new MemoryVersionStore(), source, () => now, action => action());
            newer.Start(); Check(newer.Notice() == null, "older release is not an update");

            var toggled = new NewVersionCheck("0.9.0", new MemoryVersionStore(), source, () => now, action => work = action);
            toggled.Start(); toggled.SetEnabled(false);
            int calls = source.Calls; work();
            Check(source.Calls == calls && toggled.Notice() == null, "turning off queued work cancels request");
            source.DuringRequest = () => { toggled.SetEnabled(false); toggled.SetEnabled(true); };
            toggled.SetEnabled(true);
            now = now.AddDays(1); toggled.Start(); work();
            Check(toggled.Notice() == null, "an old response cannot restore a notice after off/on");
            source.DuringRequest = null;
            store = new MemoryVersionStore { Fail = true };
            var unwritable = new NewVersionCheck("0.9.0", store, source, () => now, action => action());
            calls = source.Calls; unwritable.Start();
            Check(source.Calls == calls && !unwritable.SetEnabled(false) && !unwritable.Enabled, "unwritable settings stop requests and retain switch in memory");
            var noThread = new NewVersionCheck("0.9.0", new MemoryVersionStore(), source, () => now, action => { throw new InvalidOperationException(); });
            noThread.Start(); Check(noThread.Notice() == null, "worker creation failure is silent");

            Check(NewVersionState.Read("{").Enabled && !NewVersionState.Read("{").AskedAtUtc.HasValue, "broken state defaults safely");
            Check(!NewVersionState.Read("{\"enabled\":false,\"asked_at_utc\":\"broken\",\"release\":{}}").Enabled, "bad timestamp keeps a valid off preference");
            Check(!NewVersionState.Read("{\"asked_at_utc\":-1}").AskedAtUtc.HasValue, "bad stamp ignored");
            Check(NewVersionState.Read("{\"enabled\":\"false\"}").Enabled, "wrong field type does not masquerade as a switch");
            var state = new NewVersionState { Enabled = false, AskedAtUtc = now, Release = ReleaseAnswer.Read(stable, false) };
            var roundtrip = NewVersionState.Read(state.Write());
            Check(!roundtrip.Enabled && roundtrip.AskedAtUtc == now && roundtrip.Release.Tag == "v0.10.0", "state round trip");
            string directory = Path.Combine(Path.GetTempPath(), "Dutchman-version-" + Guid.NewGuid().ToString("N"));
            try
            {
                var file = new NewVersionFile(Path.Combine(directory, "new-version.json"));
                Check(file.Load().Enabled, "missing state file safe");
                file.Save(state.Write());
                Check(!file.Load().Enabled && file.Load().AskedAtUtc == now, "state file creates per-user subfolder");
                state.Enabled = true; file.Save(state.Write());
                Check(file.Load().Enabled && Directory.GetFiles(directory, "*.tmp").Length == 0, "atomic replacement leaves one state file");
                Check(!file.Reserve(now.AddHours(23), state.Write()), "second process cannot reserve within 24 hours");
                Check(file.Reserve(now.AddDays(1), new NewVersionState { AskedAtUtc = now.AddDays(1) }.Write()), "next daily reservation succeeds");
                File.WriteAllText(Path.Combine(directory, "new-version.json"), "{");
                Check(file.Load().Release == null && file.Load().Enabled, "corrupt file never fails load");
                File.WriteAllText(Path.Combine(directory, "new-version.json"), new string('x', ReleaseAnswer.Limit+1));
                Check(file.Load().Release == null, "oversize state rejected");
            }
            finally { if (Directory.Exists(directory)) Directory.Delete(directory, true); }
        }
    }
}
