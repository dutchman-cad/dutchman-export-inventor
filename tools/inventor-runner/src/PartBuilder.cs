using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using Microsoft.CSharp.RuntimeBinder;

namespace Dutchman.Export.Runner
{
    /// <summary>Inventor's own constants by their names, so that no number is guessed.</summary>
    public interface IConstants
    {
        int Value(string type, string name);
    }

    /// <summary>
    /// Draws a BuildPlan in Inventor as a new part. Everything is late-bound: the runner then compiles for each Inventor
    /// without its files, a member that this Inventor doesn't have fails only its own step, and the tests can use plain
    /// objects. Inventor counts in centimeters and radians, and its lists begin with 1.
    /// </summary>
    public sealed class PartBuilder
    {
        private const double NearCm = 1e-3; // how far a given point may be off its face, edge, or plane
        private const string SheetMetalPart = "{9C464203-9BAE-11D3-8BAD-0060B0CE6BB4}";

        private readonly dynamic _app, _make;
        private readonly IConstants _names;
        private dynamic _doc, _def;
        private readonly Dictionary<string, SketchNow> _sketches = new Dictionary<string, SketchNow>();
        private readonly Dictionary<string, object> _features = new Dictionary<string, object>();

        private sealed class SketchNow
        {
            public object Sketch;
            /// <summary>The ends of lines and arcs so far. Inventor sees a closed area only when they share their points.</summary>
            public readonly List<object> Ends = new List<object>();
            /// <summary>The line that a revolve turns around, by its axis.</summary>
            public readonly Dictionary<string, object> Axes = new Dictionary<string, object>();
        }

        public PartBuilder(object app, IConstants names)
        {
            _app = app;
            _names = names;
            _make = _app.TransientGeometry;
        }

        /// <summary>Draw the part and save it as a new file. It stays open. When a step is refused, nothing is left.</summary>
        public BuildResult Build(BuildPlan plan, string path)
        {
            int part = _names.Value("DocumentTypeEnum", "kPartDocumentObject");
            _doc = _app.Documents.Add(part, (string)_app.FileManager.GetTemplateFile(part), true);
            bool done = false;
            try
            {
                if (plan.Thickness.HasValue) _doc.SubType = SheetMetalPart;
                _def = _doc.ComponentDefinition;
                for (int i = 0; i < plan.Steps.Count; i++)
                {
                    string kind = BuildPlan.Kind(plan.Steps[i]);
                    string where = "step " + (i + 1) + " (" + kind + "): ";
                    try { Draw(kind, plan.Steps[i]); }
                    catch (Refused why) { throw new Refused(where + why.Message); }
                    catch (RuntimeBinderException why) { throw new Refused(where + "this Inventor doesn't have what the step needs: " + why.Message); }
                    catch (Exception why) { throw new Refused(where + "Inventor says: " + why.Message.Trim()); } // how a call that failed arrives
                }
                BuildResult made = Measure();
                if (made.Bodies == 0 || !(made.VolumeMm3 > 0)) throw new Refused("the steps leave no body");
                _doc.SaveAs(path, false);
                if (!File.Exists(path)) throw new Refused("Inventor didn't write the file");
                done = true;
                return made;
            }
            finally
            {
                if (!done)
                {
                    try { _doc.Close(true); }
                    catch (System.Runtime.InteropServices.COMException) { } // Inventor itself is gone; the first reason counts
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private BuildResult Measure()
        {
            _doc.Update();
            BuildResult made = new BuildResult();
            made.Steps = (int)_def.Features.Count;
            made.Bodies = (int)_def.SurfaceBodies.Count;
            if (made.Bodies == 0) return made;
            made.VolumeMm3 = 1000 * (double)_def.MassProperties.Volume;
            made.AreaMm2 = 100 * (double)_def.MassProperties.Area;
            return made;
        }

        private double Volume()
        {
            return (int)_def.SurfaceBodies.Count == 0 ? 0 : (double)_def.MassProperties.Volume;
        }

        private void Draw(string kind, JObj step)
        {
            if (kind == "sketch") { DrawSketch(step); return; }
            dynamic feature;
            switch (kind)
            {
                case "extrude": feature = Extrude(step); break;
                case "revolve": feature = Revolve(step); break;
                case "hole": feature = Hole(step); break;
                case "fillet": feature = _def.Features.FilletFeatures.AddSimple(Edges(step), Fields.Size(step, "radius") / 10); break;
                case "chamfer": feature = Chamfer(step); break;
                case "rectangular-pattern": feature = Rectangular(step); break;
                case "circular-pattern": feature = Circular(step); break;
                case "mirror": feature = _def.Features.MirrorFeatures.Add(Of(step), Plane((string)step.Get("plane"))); break;
                case "sheet": feature = Sheet(step); break;
                case "flange": feature = Flange(step); break;
                default: throw new Refused("not a step this can draw");
            }
            Check(feature);
            if (step.Has("id")) _features.Add((string)step.Get("id"), feature);
        }

        /// <summary>Inventor also keeps a step that it couldn't compute, and only marks it.</summary>
        private void Check(object made)
        {
            if (made == null) throw new Refused("Inventor made nothing of it");
            _doc.Update();
            dynamic feature = made;
            int health = Convert.ToInt32((object)feature.HealthStatus);
            if (health != _names.Value("HealthStatusEnum", "kUpToDateHealth"))
                throw new Refused("Inventor marks the step as not all right (health " + health + ")");
        }

        // ---- what a step points at

        private dynamic At(double[] mm) { return _make.CreatePoint(mm[0] / 10, mm[1] / 10, mm[2] / 10); }

        private static double Apart(dynamic a, dynamic b)
        {
            double x = (double)a.X - (double)b.X, y = (double)a.Y - (double)b.Y, z = (double)a.Z - (double)b.Z;
            return Math.Sqrt(x * x + y * y + z * z);
        }

        /// <summary>One of the three planes through the origin, found by where it looks and not by its place in the list.</summary>
        private dynamic Plane(string name)
        {
            int across = name == "yz" ? 0 : name == "xz" ? 1 : 2;
            for (int i = 1; i <= 3; i++)
            {
                dynamic plane = _def.WorkPlanes[i];
                if (Along(plane.Plane.Normal) == across) return plane;
            }
            throw new Refused("the part has no " + name + " plane");
        }

        private dynamic Axis(string name)
        {
            for (int i = 1; i <= 3; i++)
            {
                dynamic axis = _def.WorkAxes[i];
                if (Along(axis.Line.Direction) == Array.IndexOf(BuildPlan.Axes, name)) return axis;
            }
            throw new Refused("the part has no " + name + " axis");
        }

        /// <summary>0, 1, or 2 for a direction along x, y, or z, else -1.</summary>
        private static int Along(dynamic direction)
        {
            double[] parts = { Math.Abs((double)direction.X), Math.Abs((double)direction.Y), Math.Abs((double)direction.Z) };
            for (int i = 0; i < 3; i++) if (parts[i] > 0.999999 * Math.Sqrt(parts[0] * parts[0] + parts[1] * parts[1] + parts[2] * parts[2])) return i;
            return -1;
        }

        /// <summary>Whether that direction of an axis looks to the positive side.</summary>
        private static bool Positive(dynamic axis)
        {
            return (double)axis.Line.Direction.X + (double)axis.Line.Direction.Y + (double)axis.Line.Direction.Z > 0;
        }

        private dynamic Face(double[] mm, bool flat)
        {
            int plane = _names.Value("SurfaceTypeEnum", "kPlaneSurface");
            dynamic point = At(mm);
            List<object> found = new List<object>();
            for (int b = 1; b <= (int)_def.SurfaceBodies.Count; b++)
            {
                dynamic faces = _def.SurfaceBodies[b].Faces;
                for (int i = 1; i <= (int)faces.Count; i++)
                {
                    dynamic face = faces[i];
                    if (flat && Convert.ToInt32((object)face.SurfaceType) != plane) continue;
                    if (Apart(face.GetClosestPointTo(point), point) <= NearCm) found.Add(face);
                }
            }
            if (found.Count != 1)
                throw new Refused(found.Count + (flat ? " flat faces are at " : " faces are at ") + Fields.Plain(mm) + "; give a point inside exactly one");
            return found[0];
        }

        private dynamic Edges(JObj step)
        {
            dynamic chosen = _app.TransientObjects.CreateEdgeCollection();
            HashSet<string> taken = new HashSet<string>();
            foreach (object given in (JArr)step.Get("edges"))
            {
                double[] mm = Fields.Point(given, "a point on an edge");
                dynamic point = At(mm);
                dynamic edge = null;
                string which = null;
                int there = 0;
                for (int b = 1; b <= (int)_def.SurfaceBodies.Count; b++)
                {
                    dynamic edges = _def.SurfaceBodies[b].Edges;
                    for (int i = 1; i <= (int)edges.Count; i++)
                    {
                        dynamic each = edges[i];
                        if (Apart(each.GetClosestPointTo(point), point) > NearCm) continue;
                        edge = each;
                        which = b + "/" + i;
                        there++;
                    }
                }
                if (there != 1) throw new Refused(there + " edges are at " + Fields.Plain(mm) + "; give a point on exactly one, not at a corner");
                if (taken.Add(which)) chosen.Add(edge);
            }
            return chosen;
        }

        private dynamic Of(JObj step)
        {
            dynamic chosen = _app.TransientObjects.CreateObjectCollection();
            foreach (object id in (JArr)step.Get("of")) chosen.Add(_features[(string)id]);
            return chosen;
        }

        private int Operation(JObj step)
        {
            string operation = BuildPlan.OperationOf(step);
            return _names.Value("PartFeatureOperationEnum", operation == "join" ? "kJoinOperation" : operation == "cut" ? "kCutOperation"
                : operation == "intersect" ? "kIntersectOperation" : "kNewBodyOperation");
        }

        private int Way(string name) { return _names.Value("PartFeatureExtentDirectionEnum", name); }

        private static double Radians(double degrees) { return degrees * Math.PI / 180; }

        // ---- sketches

        /// <summary>A point of the part in the sketch's own two directions. Refused when it isn't on the sketch's plane.</summary>
        private dynamic Flat(dynamic sketch, double[] mm)
        {
            dynamic point = At(mm);
            dynamic flat = sketch.ModelToSketchSpace(point);
            double off = Apart(sketch.SketchToModelSpace(flat), point);
            if (off > NearCm) throw new Refused(Fields.Plain(mm) + " is " + Fields.Plain(off * 10) + " mm away from the sketch's plane");
            return flat;
        }

        private void DrawSketch(JObj step)
        {
            JObj on = step.Get("on") as JObj;
            object place;
            if (on == null) place = Plane((string)step.Get("on"));
            else if (on.Has("face")) place = Face(Fields.Point(on.Get("face"), "face"), true);
            else
            {
                dynamic plane = Plane((string)on.Get("plane"));
                // The offset is given along x, y, or z, and Inventor's plane can look the other way.
                bool same = (double)plane.Plane.Normal.X + (double)plane.Plane.Normal.Y + (double)plane.Plane.Normal.Z > 0;
                double offset = Fields.Number(on, "offset") / 10;
                place = _def.WorkPlanes.AddByPlaneAndOffset(plane, same ? offset : -offset);
            }
            SketchNow now = new SketchNow();
            // Without the outline of the face: the job says what is drawn.
            now.Sketch = _def.Sketches.Add(place, false);
            foreach (object shape in (JArr)step.Get("draw")) DrawShape(now, ((JObj)shape).Items[0].Key, (JArr)((JObj)shape).Items[0].Value);
            if (step.Has("id")) _sketches.Add((string)step.Get("id"), now);
        }

        private void DrawShape(SketchNow now, string kind, JArr values)
        {
            dynamic sketch = now.Sketch;
            if (kind == "circle")
            {
                sketch.SketchCircles.AddByCenterRadius(Flat(sketch, Fields.Point(values[0], "center")), Fields.Size(values[1], "radius") / 10);
                return;
            }
            dynamic first = Flat(sketch, Fields.Point(values[0], kind)), last = Flat(sketch, Fields.Point(values[values.Count - 1], kind));
            if (kind == "rectangle")
            {
                if (Math.Abs((double)first.X - (double)last.X) <= NearCm || Math.Abs((double)first.Y - (double)last.Y) <= NearCm)
                    throw new Refused("the corners of a rectangle have to be apart in both directions");
                sketch.SketchLines.AddAsTwoPointRectangle(first, last);
                return;
            }
            dynamic curve = kind == "line"
                ? sketch.SketchLines.AddByTwoPoints(End(now, first), End(now, last))
                : sketch.SketchArcs.AddByThreePoints(End(now, first), Flat(sketch, Fields.Point(values[1], kind)), End(now, last));
            now.Ends.Add(curve.StartSketchPoint);
            now.Ends.Add(curve.EndSketchPoint);
        }

        private static object End(SketchNow now, dynamic spot)
        {
            foreach (dynamic end in now.Ends)
            {
                double x = (double)end.Geometry.X - (double)spot.X, y = (double)end.Geometry.Y - (double)spot.Y;
                if (Math.Sqrt(x * x + y * y) <= NearCm) return end;
            }
            return spot;
        }

        /// <summary>All closed areas of the sketch; one inside another is a hole in it.</summary>
        private static dynamic Profile(SketchNow now)
        {
            dynamic sketch = now.Sketch;
            return sketch.Profiles.AddForSolid();
        }

        // ---- the steps

        private dynamic Extrude(JObj step)
        {
            dynamic features = _def.Features.ExtrudeFeatures;
            double distance = Fields.Number(step, "distance");
            dynamic extrude = features.CreateExtrudeDefinition(Profile(_sketches[(string)step.Get("sketch")]), Operation(step));
            extrude.SetDistanceExtent(Math.Abs(distance) / 10, Way(Fields.Flag(step, "symmetric") ? "kSymmetricExtentDirection"
                : distance > 0 ? "kPositiveExtentDirection" : "kNegativeExtentDirection"));
            double taper = step.Has("taper") ? Fields.Number(step.Get("taper"), "taper", -89, 89) : 0;
            if (taper != 0) extrude.TaperAngle = Radians(taper);
            return features.Add(extrude);
        }

        private dynamic Revolve(JObj step)
        {
            SketchNow now = _sketches[(string)step.Get("sketch")];
            string name = (string)step.Get("axis");
            object axis;
            if (!now.Axes.TryGetValue(name, out axis))
            {
                double[] end = new double[3];
                end[Array.IndexOf(BuildPlan.Axes, name)] = 100;
                dynamic sketch = now.Sketch;
                dynamic line = sketch.SketchLines.AddByTwoPoints(Flat(sketch, new double[3]), Flat(sketch, end));
                line.Construction = true; // so it cuts no area in two
                axis = line;
                now.Axes.Add(name, axis);
            }
            double angle = BuildPlan.AngleOf(step);
            dynamic features = _def.Features.RevolveFeatures;
            if (Math.Abs(angle) == 360) return features.AddFull(Profile(now), axis, Operation(step));
            return features.AddByAngle(Profile(now), axis, Radians(Math.Abs(angle)),
                Way(angle > 0 ? "kPositiveExtentDirection" : "kNegativeExtentDirection"), Operation(step));
        }

        /// <summary>A drilled hole that goes from the face into the body. Which way that is for Inventor is tried out:
        /// only the right way takes something away.</summary>
        private dynamic Hole(JObj step)
        {
            double[] at = Fields.Point(step.Get("at"), "at");
            double wide = Fields.Size(step, "diameter") / 10, before = Volume();
            dynamic sketch = _def.Sketches.Add(Face(at, true), false);
            dynamic centers = _app.TransientObjects.CreateObjectCollection();
            centers.Add(sketch.SketchPoints.Add(Flat(sketch, at)));
            dynamic features = _def.Features.HoleFeatures;
            string said = null;
            foreach (string way in new string[] { "kPositiveExtentDirection", "kNegativeExtentDirection" })
            {
                dynamic hole = null;
                try
                {
                    dynamic place = features.CreateSketchPlacementDefinition(centers);
                    hole = step.Has("depth")
                        ? features.AddDrilledByDistanceExtent(place, wide, Fields.Size(step, "depth") / 10, Way(way))
                        : features.AddDrilledByThroughAllExtent(place, wide, Way(way));
                    Check(hole);
                    if (Volume() < before * (1 - 1e-9)) return hole;
                }
                catch (RuntimeBinderException) { throw; } // the other way needs the same members
                catch (Exception why) { said = why.Message.Trim(); }
                if (hole != null) hole.Delete(true); // the sketch stays for the other way
            }
            throw new Refused("the hole takes nothing away" + (said == null ? "" : ": " + said));
        }

        private dynamic Chamfer(JObj step)
        {
            dynamic features = _def.Features.ChamferFeatures;
            double first = Fields.Size(step, "distance") / 10;
            if (!step.Has("face")) return features.AddUsingDistance(Edges(step), first);
            return features.AddUsingTwoDistances(Edges(step), Face(Fields.Point(step.Get("face"), "face"), false), first, Fields.Size(step, "distance2") / 10);
        }

        private dynamic Rectangular(JObj step)
        {
            dynamic features = _def.Features.RectangularPatternFeatures;
            dynamic of = Of(step), axis = Axis((string)step.Get("axis"));
            double spacing = Fields.Number(step, "spacing");
            bool natural = Positive(axis) == spacing > 0;
            int count = Fields.Count(step, "count", 2, 200), even = _names.Value("PatternSpacingTypeEnum", "kDefault");
            if (!step.Has("axis2")) return features.Add(of, axis, natural, count, Math.Abs(spacing) / 10, even);
            dynamic axis2 = Axis((string)step.Get("axis2"));
            double spacing2 = Fields.Number(step, "spacing2");
            bool natural2 = Positive(axis2) == spacing2 > 0;
            return features.Add(of, axis, natural, count, Math.Abs(spacing) / 10, even, Type.Missing,
                axis2, natural2, Fields.Count(step, "count2", 2, 200), Math.Abs(spacing2) / 10, even);
        }

        private dynamic Circular(JObj step)
        {
            dynamic axis = Axis((string)step.Get("axis"));
            double angle = BuildPlan.AngleOf(step);
            bool natural = Positive(axis) == angle > 0;
            return _def.Features.CircularPatternFeatures.Add(Of(step), axis, natural, Fields.Count(step, "count", 2, 200), Radians(Math.Abs(angle)), true);
        }

        private dynamic Sheet(JObj step)
        {
            _def.UseSheetMetalStyleThickness = false;
            _def.Thickness.Value = Fields.Size(step, "thickness") / 10;
            dynamic features = _def.Features.FaceFeatures;
            return features.Add(features.CreateFaceFeatureDefinition(Profile(_sketches[(string)step.Get("sketch")])));
        }

        private dynamic Flange(JObj step)
        {
            dynamic features = _def.Features.FlangeFeatures;
            double angle = step.Has("angle") ? Fields.Number(step.Get("angle"), "angle", 1, 179) : 90;
            return features.Add(features.CreateFlangeDefinition(Edges(step), Radians(angle), Fields.Size(step, "distance") / 10));
        }
    }
}
