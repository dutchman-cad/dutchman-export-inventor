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

        private SketchBuilder Named(SketchBuilder aside)
        {
            SketchBuilder sketch;
            if (!Context.SketchesByName.TryGetValue(aside.Name, out sketch))
                throw new InvalidOperationException(aside.Name + " isn't in the export, and reading source values adds no sketch");
            return sketch;
        }

        // The export's sketch of that name, when it lies in the same place. Source values name single curves of it, so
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
            SketchBuilder exported;
            bool partialSketch;
            return ModelBuilder.Profiles(SourceRegions(read, out exported, out partialSketch));
        }

        /// <summary>A loft section in an exported sketch: the whole sketch, or the regions it uses.</summary>
        public JObj SourceSection(RegionRead read)
        {
            SketchBuilder exported;
            bool partialSketch;
            IList<Region> regions = SourceRegions(read, out exported, out partialSketch);
            return LoftSourceValues.Profile(exported, regions, partialSketch);
        }

        // Read regions aside, and give them the curve ids of the exported sketch.
        private IList<Region> SourceRegions(RegionRead read, out SketchBuilder exported, out bool partialSketch)
        {
            IList<Region> regions = null;
            bool partial = false;
            SketchBuilder sketch = ReadAside(delegate {
                SketchBuilder source;
                regions = read(out source);
                partial = PartialSketches.Contains(source.Name);
                return source;
            });
            partialSketch = partial;
            exported = InSamePlace(sketch);
            foreach (Region region in regions) ReferTo(region, sketch, exported, partial);
            return regions;
        }

        // Give a region read aside the curve ids of the exported sketch.
        private static void ReferTo(Region region, SketchBuilder sketch, SketchBuilder exported, bool partialSketch)
        {
            foreach (Loop loop in region.Loops)
            {
                List<string> curves = new List<string>();
                Dictionary<string, bool> opposed = new Dictionary<string, bool>();
                foreach (string id in loop.Curves)
                {
                    bool against;
                    bool spline = loop.Opposed.TryGetValue(id, out against);
                    // A region written as a point names no curves. It can have pieces of lines and arcs, which are in
                    // neither sketch, and a piece of a spline that the export hasn't got. RequireSameRegions compares
                    // the spline under such a piece, unless that is a curve that couldn't be read.
                    bool named = region.Point == null || (spline && (partialSketch || !sketch.IsPiece(id)));
                    string there = named ? sketch.Counterpart(id, exported) : id;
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
        /// A loft rail or center line in an exported sketch. When a later feature turns a spline or adds a piece of one,
        /// and the way the path runs along its curves can't be told, <paramref name="lost"/> gets the reason.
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
            bool later = false, failed = false;
            Action direct = delegate {
                JObj profile = (JObj)((JArr)path.Get("profiles"))[0];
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
            };
            if (path.Has("profiles")) direct();
            else // the whole sketch states no direction, until a later piece means that the path must name its curves
                exported.WhenPieceAdded(delegate {
                    LoftSourceValues.NameCurves(path, there);
                    direct();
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

        private SketchBuilder ReadAside(Func<SketchBuilder> read)
        {
            return Aside<SketchBuilder>(new ExportContext("aside"), read);
        }
    }
}
