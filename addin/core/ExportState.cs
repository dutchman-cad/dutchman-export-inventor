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
            SketchBuilder sketch = Named(aside);
            if (!aside.SameRecord(sketch))
                throw new InvalidOperationException(aside.Name + " reads differently here than in the export,"
                    + " and reading source values changes no sketch");
            aside.ReferTo(sketch);
            return sketch;
        }

        private SketchBuilder Named(SketchBuilder aside)
        {
            SketchBuilder sketch;
            if (!Context.SketchesByName.TryGetValue(aside.Name, out sketch))
                throw new InvalidOperationException(aside.Name + " isn't in the export, and reading source values adds no sketch");
            return sketch;
        }

        // The export's sketch of that name, when it lies in the same place. A loft's values name single curves of it, so
        // only those are compared, by SketchBuilder.Counterpart: another profile can have turned or added a spline.
        private SketchBuilder InSamePlace(SketchBuilder aside)
        {
            SketchBuilder sketch = Named(aside);
            if (Json.Write(aside.Plane, false) != Json.Write(sketch.Plane, false))
                throw new InvalidOperationException("the plane of " + aside.Name + " reads differently here than in the export");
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
            SketchBuilder sketch = ReadAside(delegate {
                SketchBuilder source;
                regions = read(out source);
                partialSketch = PartialSketches.Contains(source.Name);
                return source;
            });
            SketchBuilder exported = InSamePlace(sketch);
            foreach (Region region in regions) ReferTo(region, sketch, exported);
            return LoftSourceValues.Profile(exported, regions, partialSketch);
        }

        // Give a region read aside the curve ids of the exported sketch.
        private static void ReferTo(Region region, SketchBuilder sketch, SketchBuilder exported)
        {
            foreach (Loop loop in region.Loops)
            {
                List<string> curves = new List<string>();
                Dictionary<string, bool> opposed = new Dictionary<string, bool>();
                foreach (string id in loop.Curves)
                {
                    bool against;
                    bool spline = loop.Opposed.TryGetValue(id, out against);
                    // A region written as a point can have pieces of lines and arcs, which are in neither sketch.
                    string there = spline || region.Point == null ? sketch.Counterpart(id, exported) : id;
                    curves.Add(there);
                    if (spline) opposed[there] = against;
                }
                loop.Curves = curves;
                loop.Opposed = opposed;
                if (loop.Sketch != null) loop.Sketch = exported;
            }
            if (region.Point != null) sketch.RequireSameRegions(exported);
        }

        /// <summary>
        /// A loft rail or center line in an exported sketch. When a later feature turns one of its splines and the way
        /// the path runs along it can't be told, <paramref name="lost"/> gets the reason.
        /// </summary>
        public JObj SourcePath(PathRead read, Action<string> lost)
        {
            List<string> curves = new List<string>();
            bool partialSketch = false;
            SketchBuilder sketch = ReadAside(delegate {
                SketchBuilder source = read(curves);
                if (source == null) throw new InvalidOperationException("the path is empty");
                partialSketch = PartialSketches.Contains(source.Name);
                return source;
            });
            SketchBuilder exported = InSamePlace(sketch);
            List<string> there = new List<string>();
            foreach (string id in curves) there.Add(sketch.Counterpart(id, exported));
            JObj path = LoftSourceValues.Path(exported, there, partialSketch);
            JArr profiles = path.Get("profiles") as JArr;
            if (profiles == null) return path; // the whole sketch: it states no direction
            JObj profile = (JObj)profiles[0];
            bool later = false, failed = false;
            exported.WhenTurned(delegate {
                if (failed) return;
                try
                {
                    JArr reversed = exported.ReversedOnPath(there);
                    if (reversed.Count > 0) profile.Add("reversed", reversed);
                }
                catch (InvalidOperationException ex)
                {
                    if (!later) throw;
                    failed = true;
                    lost(ex.Message);
                }
            });
            later = true;
            return path;
        }

        /// <summary>
        /// Add to a map point the sketch and curve ids of its curve, and its position along the exported record.
        /// <paramref name="curve"/> finds the curve in the sketch read; <paramref name="position"/> is the fraction of
        /// its length as Inventor gives it. Adds nothing when it throws.
        /// </summary>
        public void SourceCurve(Func<SketchBuilder> read, Func<SketchBuilder, string> curve, double position, JObj point)
        {
            string id = null;
            SketchBuilder sketch = ReadAside(delegate {
                SketchBuilder source = read();
                id = curve(source);
                return source;
            });
            SketchBuilder exported = InSamePlace(sketch);
            string there = sketch.Counterpart(id, exported);
            point.Add("sketch", exported.Id).Add("curve", there);
            // A turned record is the same curve from its other end, so the same place is at the rest of its length.
            exported.WhenTurned(delegate { point.Add("position", exported.Turned(there) ? 1 - position : position); });
        }

        private SketchBuilder Refer(Func<SketchBuilder> read)
        {
            return Exported(ReadAside(read));
        }

        private SketchBuilder ReadAside(Func<SketchBuilder> read)
        {
            return Aside<SketchBuilder>(new ExportContext("aside"), read);
        }
    }
}
