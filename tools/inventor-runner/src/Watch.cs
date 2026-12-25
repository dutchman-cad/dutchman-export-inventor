using System;
using System.IO;

namespace Dutchman.Export.Runner
{
    /// <summary>What the runner is at. The thread of the jobs writes it, and the thread of the watch reads it.</summary>
    public sealed class Beat
    {
        public sealed class State
        {
            public double Answered, Since, Limit;
            public int Pid;
            public string Job, Design;
            /// <summary>How many documents with changes of a person were open when the design began. Null: not known.</summary>
            public int? UnsavedBefore;
            /// <summary>Changes with every design, so that the watch starts over.</summary>
            public int Turn;
            public State Copy() { return (State)MemberwiseClone(); }
        }

        private readonly object _lock = new object();
        private readonly State _state = new State();
        private string _trouble;

        public State Read() { lock (_lock) return _state.Copy(); }

        /// <summary>A job or one of its designs begins, with a time limit in seconds.</summary>
        public void Begin(string job, string design, int? unsavedBefore, double limit)
        {
            lock (_lock)
            {
                _state.Job = job;
                _state.Design = design;
                _state.UnsavedBefore = unsavedBefore;
                _state.Limit = limit;
                _state.Since = Clock.Now();
                _state.Turn++;
                _trouble = null;
            }
        }

        public void End()
        {
            lock (_lock)
            {
                _state.Job = _state.Design = null;
                _state.UnsavedBefore = null;
                _state.Since = 0;
                _state.Turn++;
            }
        }

        public void Answered(int pid)
        {
            lock (_lock)
            {
                _state.Pid = pid;
                _state.Answered = Clock.Now();
            }
        }

        /// <summary>What the watch had to do during a design. Dropped when that design is over already.</summary>
        public void Trouble(int turn, string why)
        {
            lock (_lock) if (turn == _state.Turn) _trouble = why;
        }

        public string TakeTrouble()
        {
            lock (_lock)
            {
                string found = _trouble;
                _trouble = null;
                return found;
            }
        }
    }

    public enum WatchStep { Nothing, CloseMessage, StopExport, EndInventor, AskPerson }

    /// <summary>What the watch knows about the design of the moment. All times are in seconds.</summary>
    public sealed class WatchState
    {
        public bool Working;
        public double Spent, Limit;
        /// <summary>How long the same message is there, or null without one.</summary>
        public double? MessageFor;
        public int MessagesClosed;
        /// <summary>Since the export was stopped, or null when it wasn't.</summary>
        public double? SinceStopped;
        public int? UnsavedBefore;
    }

    /// <summary>When a design takes too long, or Inventor shows a message: first the gentle way, and the hard one only
    /// when no work of a person can be lost.</summary>
    public static class WatchRules
    {
        /// <summary>A message can belong to a step that ends by itself.</summary>
        public const double MessageSeconds = 60;
        public const int MostMessages = 3;
        /// <summary>What Inventor gets to end the step it is at.</summary>
        public const double GraceSeconds = 120;

        public static WatchStep Next(WatchState now)
        {
            if (!now.Working) return WatchStep.Nothing;
            bool message = now.MessageFor.HasValue && now.MessageFor.Value >= MessageSeconds;
            if (message && now.MessagesClosed < MostMessages) return WatchStep.CloseMessage;
            if (!now.SinceStopped.HasValue)
                return message || now.Spent >= now.Limit ? WatchStep.StopExport : WatchStep.Nothing;
            if (now.SinceStopped.Value < GraceSeconds) return WatchStep.Nothing;
            // Not known counts as unsaved work.
            return now.UnsavedBefore == 0 ? WatchStep.EndInventor : WatchStep.AskPerson;
        }
    }

    /// <summary>Writes heartbeat.json and carries out WatchRules. It never talks to Inventor itself, so it goes on while
    /// Inventor hangs.</summary>
    public sealed class Watch
    {
        private readonly Beat _beat;
        private readonly IDesktop _desktop;
        private readonly IExporter _exporter;
        private readonly string _path;
        private readonly Action<string> _log;
        private int _turn = -1, _closed, _runnerPid;
        private string _message;
        private double _messageSince;
        private double? _stopped;
        private bool _ended;

        public Watch(Beat beat, IDesktop desktop, IExporter exporter, string baseFolder, int runnerPid, Action<string> log)
        {
            _beat = beat;
            _desktop = desktop;
            _exporter = exporter;
            _path = Path.Combine(baseFolder, "heartbeat.json");
            _runnerPid = runnerPid;
            _log = log;
        }

        public WatchStep Tick()
        {
            Beat.State state = _beat.Read();
            double now = Clock.Now();
            if (state.Turn != _turn)
            {
                _turn = state.Turn;
                _closed = 0;
                _stopped = null;
                _ended = false;
                _message = null;
            }
            string message = state.Pid == 0 ? null : _desktop.Message(state.Pid);
            if (message != _message)
            {
                _message = message;
                _messageSince = now;
            }
            WatchState known = new WatchState();
            known.Working = state.Job != null && !_ended;
            known.Spent = now - state.Since;
            known.Limit = state.Limit;
            known.MessageFor = message == null ? (double?)null : now - _messageSince;
            known.MessagesClosed = _closed;
            known.SinceStopped = _stopped.HasValue ? now - _stopped.Value : (double?)null;
            known.UnsavedBefore = state.UnsavedBefore;
            WatchStep step = WatchRules.Next(known);
            Do(step, state, message, now);
            Write(state, message, step, now);
            return step;
        }

        private void Do(WatchStep step, Beat.State state, string message, double now)
        {
            string minutes = Fields.Plain(Math.Round(state.Limit / 60, 2)) + " minutes";
            if (step == WatchStep.CloseMessage)
            {
                _closed++;
                _messageSince = now;
                _beat.Trouble(state.Turn, "Inventor showed a message, and it was closed: " + message);
                _log("closed a message: " + message);
                _desktop.CloseMessage(state.Pid);
            }
            else if (step == WatchStep.StopExport)
            {
                _stopped = now;
                _beat.Trouble(state.Turn, message != null ? "Inventor kept showing a message: " + message : "it took longer than " + minutes);
                _log("stopped the export of " + (state.Design ?? state.Job));
                _exporter.Stop();
            }
            else if (step == WatchStep.EndInventor)
            {
                _ended = true;
                bool done = state.Pid != 0 && _desktop.End(state.Pid);
                if (done) _beat.Trouble(state.Turn, "Inventor didn't answer anymore after " + minutes + ", so it was ended");
                _log(done ? "ended Inventor: it didn't answer anymore" : "Inventor doesn't answer, and its process wasn't found");
            }
        }

        private void Write(Beat.State state, string message, WatchStep step, double now)
        {
            JObj beat = new JObj().Add("time", now).Add("answered", state.Answered).Add("runner_pid", _runnerPid)
                .Add("inventor_pid", state.Pid == 0 ? null : (object)state.Pid).Add("job", state.Job).Add("design", state.Design)
                .Add("since", state.Job == null ? null : (object)state.Since)
                .Add("unsaved_before", state.UnsavedBefore.HasValue ? (object)state.UnsavedBefore.Value : null).Add("message", message);
            string ask = null;
            if (step == WatchStep.AskPerson)
                ask = "Inventor doesn't answer, and a document with unsaved changes can be open: a person has to look at it";
            else if (state.Job == null && message != null) ask = "Inventor waits for an answer: a person has to look at it";
            beat.Add("ask", ask);
            try { Folders.WriteJson(_path, beat); }
            catch (IOException) { } // the next one comes in 2 seconds
            catch (UnauthorizedAccessException) { }
        }
    }
}
