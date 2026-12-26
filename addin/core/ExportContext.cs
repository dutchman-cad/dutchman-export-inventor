using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>Warnings and ids collected while one part is read.</summary>
    public sealed class ExportContext
    {
        private readonly List<string> _warnings = new List<string>();
        private readonly string _idPrefix;
        private int _next;

        public ExportContext() : this("t") { }

        /// <summary>A context with ids of its own, for reading something that must not take the timeline's ids.</summary>
        public ExportContext(string idPrefix) { _idPrefix = idPrefix; }

        public readonly Dictionary<string, SketchBuilder> SketchesByName = new Dictionary<string, SketchBuilder>();

        public IList<string> Warnings { get { return _warnings; } }

        public void Warn(string message)
        {
            _warnings.Add(message);
        }

        /// <summary>The next id. On the timeline: t1, t2, ...</summary>
        public string NextId()
        {
            _next++;
            return _idPrefix + _next;
        }
    }
}
