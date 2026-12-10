using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>Warnings and ids collected while one part is read.</summary>
    public sealed class ExportContext
    {
        private readonly List<string> _warnings = new List<string>();
        private int _next;

        public readonly Dictionary<string, SketchBuilder> SketchesByName = new Dictionary<string, SketchBuilder>();

        public IList<string> Warnings { get { return _warnings; } }

        public void Warn(string message)
        {
            _warnings.Add(message);
        }

        /// <summary>The next timeline id: t1, t2, ...</summary>
        public string NextId()
        {
            _next++;
            return "t" + _next;
        }
    }
}
