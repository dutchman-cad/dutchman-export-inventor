using System;
using System.Collections.Generic;

namespace Dutchman.Export.Runner
{
    /// <summary>One document that Inventor has open.</summary>
    public sealed class OpenDocument
    {
        /// <summary>The full path, or "new:" and the shown name when it was never saved.</summary>
        public string Key;
        public string Title;
        public bool Dirty;
        /// <summary>False for a document that Inventor only loaded, such as a part of an assembly. True when that can't be told.</summary>
        public bool HasWindow = true;
        public bool Saved { get { return !Key.StartsWith("new:", StringComparison.Ordinal); } }
    }

    public sealed class BuildResult
    {
        public int Steps, Bodies;
        public double VolumeMm3, AreaMm2;
    }

    /// <summary>What an export said about itself.</summary>
    public sealed class ExportOutcome
    {
        public int? Steps, Bodies, Unsupported;
        public bool? Matches;
        public bool TooLarge;
        /// <summary>The names of the files, or null for one that wasn't made.</summary>
        public string Model, Design;
        /// <summary>Why the export didn't work, or null.</summary>
        public string Error;
        /// <summary>Why there is no design although the export worked, or null.</summary>
        public string Note;
    }

    /// <summary>Inventor, as the runner uses it. Everything here is called from one thread, and can take long.</summary>
    public interface IInventor
    {
        /// <summary>The process that was connected last, or 0.</summary>
        int Pid { get; }
        /// <summary>Whether that process is still there.</summary>
        bool Alive();
        /// <summary>Find Inventor, or start it. Refused with the reason when neither works.</summary>
        void Connect(bool mayStart);
        string Version();
        List<OpenDocument> Documents();
        /// <summary>What a change by hand alters, or null when that can't be read.</summary>
        string Look(string key);
        /// <summary>Open a design in a window. Returns its number of steps, or null when that can't be read.</summary>
        int? Open(string path);
        /// <summary>Close without saving.</summary>
        void Close(string key);
        /// <summary>Whether Inventor answers its own questions instead of showing them.</summary>
        void Quiet(bool on);
        BuildResult Build(BuildPlan plan, string path);
        void Quit();
    }

    /// <summary>Runs the installed exporter for one design.</summary>
    public interface IExporter
    {
        ExportOutcome Run(string document, string outBase, double maxSteps);
        /// <summary>End the run, from another thread.</summary>
        void Stop();
    }

    /// <summary>Windows itself: it answers also when Inventor doesn't.</summary>
    public interface IDesktop
    {
        /// <summary>The title of a message that Inventor waits for, or null.</summary>
        string Message(int pid);
        /// <summary>Close that message the way its X does, which stands for Cancel.</summary>
        void CloseMessage(int pid);
        /// <summary>End Inventor hard. False when this process isn't Inventor.</summary>
        bool End(int pid);
    }

    /// <summary>The time in seconds since 1970, so that a script can compare it.</summary>
    public static class Clock
    {
        public static Func<double> Now = delegate {
            return Math.Round((DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds, 1);
        };
        public static Action<int> Sleep = System.Threading.Thread.Sleep;
    }
}
