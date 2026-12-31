using System;
using System.Threading;

namespace Dutchman.Export
{
    public interface IReleaseSource { string Ask(bool previews); }

    /// <summary>Only plain data crosses the thread boundary. Start and Notice never wait for network IO.</summary>
    public sealed class NewVersionCheck
    {
        private readonly object _sync = new object(), _disk = new object();
        private readonly INewVersionStore _store;
        private readonly IReleaseSource _source;
        private readonly Func<DateTime> _clock;
        private readonly Action<Action> _queue;
        private readonly string _installed;
        private readonly ReleaseVersion _version;
        private readonly NewVersionState _state;
        private bool _running;
        private int _generation;

        public NewVersionCheck(string installed, INewVersionStore store, IReleaseSource source)
            : this(installed, store, source, () => DateTime.UtcNow, work => ThreadPool.QueueUserWorkItem(_ => work())) { }

        public NewVersionCheck(string installed, INewVersionStore store, IReleaseSource source, Func<DateTime> clock, Action<Action> queue)
        {
            _installed = installed; _version = ReleaseVersion.Parse(installed);
            _store = store; _source = source; _clock = clock; _queue = queue;
            try { _state = store.Load() ?? new NewVersionState(); }
            catch (Exception) { _state = new NewVersionState(); }
        }

        public bool Enabled { get { lock (_sync) return _state.Enabled; } }

        public bool SetEnabled(bool enabled)
        {
            lock (_sync)
            {
                if (_state.Enabled != enabled) _generation++;
                _state.Enabled = enabled;
                if (!enabled) _state.Release = null;
            }
            return Save();
        }

        private bool Save()
        {
            try
            {
                // Never hold the UI's lock while writing a file.
                lock (_disk)
                {
                    string text;
                    lock (_sync) text = _state.Write();
                    _store.Save(text);
                }
                return true;
            }
            catch (Exception) { return false; }
        }

        public void Start()
        {
            int generation;
            lock (_sync)
            {
                DateTime now = _clock();
                // A clock set back cannot cause another request, even after a restart.
                if (_version == null || !_state.Enabled || _running ||
                    (_state.AskedAtUtc.HasValue && now - _state.AskedAtUtc.Value < TimeSpan.FromDays(1))) return;
                _running = true;
                _state.AskedAtUtc = now;
                _state.Release = null;
                generation = _generation;
            }
            try { _queue(() => Work(generation)); }
            catch (Exception) { lock (_sync) _running = false; }
        }

        private void Work(int generation)
        {
            try
            {
                // Persist attempts too. If the attempt cannot be remembered, make no request.
                lock (_disk)
                {
                    string text;
                    DateTime now;
                    lock (_sync) { text = _state.Write(); now = _state.AskedAtUtc.Value; }
                    if (!_store.Reserve(now, text)) return;
                }
                lock (_sync) if (!_state.Enabled || generation != _generation) return;
                ReleaseNotice release = ReleaseAnswer.Read(_source.Ask(_version.IsPreview), _version.IsPreview);
                lock (_sync)
                    if (_state.Enabled && generation == _generation) _state.Release = release;
                Save();
            }
            catch (Exception) { }
            finally { lock (_sync) _running = false; }
        }

        public ReleaseNotice Notice()
        {
            lock (_sync)
            {
                if (!_state.Enabled || _version == null || _state.Release == null || !_state.AskedAtUtc.HasValue ||
                    _clock() < _state.AskedAtUtc.Value || _clock() - _state.AskedAtUtc.Value >= TimeSpan.FromDays(1) ||
                    (!_version.IsPreview && _state.Release.Version.IsPreview) || _state.Release.Version.CompareTo(_version) <= 0) return null;
                return _state.Release;
            }
        }

        public string Installed { get { return _installed; } }
    }
}
