using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Dutchman.Export
{
    public sealed class NewVersionState
    {
        public bool Enabled = true;
        public DateTime? AskedAtUtc;
        public ReleaseNotice Release;

        public static NewVersionState Read(string text)
        {
            var state = new NewVersionState();
            var o = ReleaseAnswer.ReadJson(text) as Dictionary<string, object>;
            if (o == null) return state;
            object value;
            if (o.TryGetValue("enabled", out value) && value is bool) state.Enabled = (bool)value;
            DateTime stamp;
            if (o.TryGetValue("asked_at_utc", out value) && value is string &&
                DateTime.TryParseExact((string)value, "o", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out stamp) &&
                stamp.Kind == DateTimeKind.Utc) state.AskedAtUtc = stamp;
            if (o.TryGetValue("release", out value) && state.AskedAtUtc.HasValue) state.Release = ReleaseNotice.Read(value, true);
            return state;
        }

        public string Write()
        {
            return Json.Write(new JObj().Add("enabled", Enabled)
                .Add("asked_at_utc", AskedAtUtc.HasValue ? AskedAtUtc.Value.ToString("o", CultureInfo.InvariantCulture) : null)
                .Add("release", Release == null ? null : Release.JsonValue()), false);
        }
    }

    public interface INewVersionStore
    {
        NewVersionState Load();
        void Save(string state);
        bool Reserve(DateTime now, string state);
    }

    /// <summary>Outside the installation folder, so replacing an add-in preserves preferences.</summary>
    public sealed class NewVersionFile : INewVersionStore
    {
        private readonly string _path;
        public NewVersionFile(string path) { _path = path; }
        public static string UserPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Dutchman", "export-inventor-new-version.json"); }
        }
        public NewVersionState Load()
        {
            try
            {
                using (var reader = new StreamReader(_path, Encoding.UTF8))
                {
                    char[] text = new char[ReleaseAnswer.Limit + 1];
                    int count = reader.ReadBlock(text, 0, text.Length);
                    return count > ReleaseAnswer.Limit ? new NewVersionState() : NewVersionState.Read(new string(text, 0, count));
                }
            }
            catch (Exception) { return new NewVersionState(); }
        }
        private FileStream Lock()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path));
            // An OS file lock covers all Inventor processes for this user. Contention fails silently.
            return new FileStream(_path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
        }
        public bool Reserve(DateTime now, string state)
        {
            using (var held = Lock())
            {
                NewVersionState saved = Load();
                if (!saved.Enabled || (saved.AskedAtUtc.HasValue && now - saved.AskedAtUtc.Value < TimeSpan.FromDays(1))) return false;
                SaveUnlocked(state);
                return true;
            }
        }
        public void Save(string state)
        {
            using (var held = Lock()) SaveUnlocked(state);
        }
        private void SaveUnlocked(string state)
        {
            string temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, state, new UTF8Encoding(false));
                if (File.Exists(_path)) File.Replace(temporary, _path, null);
                else File.Move(temporary, _path);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
