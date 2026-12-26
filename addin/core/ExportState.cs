using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>Reads a profile's regions and the builder of its sketch.</summary>
    public delegate IList<Region> RegionRead(out SketchBuilder sketch);

    /// <summary>Reads a path's curve ids, in order, into <paramref name="curves"/> and gives the builder of its sketch.</summary>
    public delegate SketchBuilder PathRead(IList<string> curves);

    /// <summary>
    /// What reading a part writes to: ids, sketches, warnings, and the timeline. Source values are read aside,
    /// into a state of their own, so that they never add, change, or renumber anything in the export.
    /// </summary>
    public sealed class ExportState
    {
        public ExportContext Context = new ExportContext();
        public JArr Timeline = new JArr();
        public HashSet<string> PartialSketches = new HashSet<string>();

        /// <summary>Run a read with <paramref name="aside"/>, an empty timeline, and no partial sketches.</summary>
        public T Aside<T>(ExportContext aside, Func<T> read)
        {
            ExportContext context = Context;
            JArr timeline = Timeline;
            HashSet<string> partialSketches = PartialSketches;
            Context = aside;
            Timeline = new JArr();
            PartialSketches = new HashSet<string>();
            try { return read(); }
            finally { Context = context; Timeline = timeline; PartialSketches = partialSketches; }
        }

        /// <summary>
        /// The export's sketch that a sketch read aside stands for. Only one with the very same record will do:
        /// then the curve ids read aside name the same curves in the export. Otherwise this throws the reason.
        /// </summary>
        public SketchBuilder Exported(SketchBuilder aside)
        {
            SketchBuilder sketch;
            if (!Context.SketchesByName.TryGetValue(aside.Name, out sketch))
                throw new InvalidOperationException(aside.Name + " isn't in the export, and reading source values adds no sketch");
            if (!aside.SameRecord(sketch))
                throw new InvalidOperationException(aside.Name + " reads differently here than in the export,"
                    + " and reading source values changes no sketch");
            aside.ReferTo(sketch);
            return sketch;
        }

        /// <summary>The "profiles" of a refused cut, with curve ids of the exported sketch.</summary>
        public JArr SourceProfiles(RegionRead read)
        {
            IList<Region> regions = null;
            Refer(delegate {
                SketchBuilder sketch;
                regions = read(out sketch);
                return sketch;
            });
            return ModelBuilder.Profiles(regions);
        }

        /// <summary>A loft section in an exported sketch: the whole sketch, or the regions it uses.</summary>
        public JObj SourceSection(RegionRead read)
        {
            IList<Region> regions = null;
            bool partialSketch = false;
            SketchBuilder exported = Refer(delegate {
                SketchBuilder sketch;
                regions = read(out sketch);
                partialSketch = PartialSketches.Contains(sketch.Name);
                return sketch;
            });
            return LoftSourceValues.Profile(exported, regions, partialSketch);
        }

        /// <summary>A loft rail or center line in an exported sketch.</summary>
        public JObj SourcePath(PathRead read)
        {
            List<string> curves = new List<string>();
            bool partialSketch = false;
            SketchBuilder exported = Refer(delegate {
                SketchBuilder sketch = read(curves);
                if (sketch == null) throw new InvalidOperationException("the path is empty");
                partialSketch = PartialSketches.Contains(sketch.Name);
                return sketch;
            });
            return LoftSourceValues.Path(exported, curves, partialSketch);
        }

        /// <summary>The sketch and curve ids of one curve. <paramref name="curve"/> finds it in the sketch read.</summary>
        public JObj SourceCurve(Func<SketchBuilder> read, Func<SketchBuilder, string> curve)
        {
            string id = null;
            SketchBuilder exported = Refer(delegate {
                SketchBuilder sketch = read();
                id = curve(sketch);
                return sketch;
            });
            return new JObj().Add("sketch", exported.Id).Add("curve", id);
        }

        private SketchBuilder Refer(Func<SketchBuilder> read)
        {
            return Exported(Aside<SketchBuilder>(new ExportContext("aside"), read));
        }
    }
}
