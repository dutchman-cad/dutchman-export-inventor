using System;
using System.Collections.Generic;
using Inventor;

namespace Dutchman.Export.Inv
{
    // Reads patterns and mirrors. What they become is decided in PatternPlan, PatternProof, and PatternMotion.
    // docs/inventor-patterns.md lists the members used here that haven't been tried in Inventor.
    public sealed partial class Extractor
    {
        // Patterns that took more than one SolidCraft step. Nothing can repeat them by one name.
        private readonly HashSet<string> _splitPatterns = new HashSet<string>();

        /// <summary>What a pattern or mirror repeats: features, or whole bodies.</summary>
        private sealed class Repeated
        {
            public bool Bodies;
            public readonly List<object> Items = new List<object>();
            public readonly List<string> Names = new List<string>();
            public readonly List<string> Types = new List<string>();
        }

        /// <summary>The faces of the original and of its copies, just after the pattern or mirror.</summary>
        private sealed class RepeatedFaces
        {
            public List<FaceMark> Seed, Made;
            /// <summary>Why they could not be read, or null.</summary>
            public string Unread;
        }

        // ---- patterns ----

        private JObj ReadPattern(PartFeature feature, string name, bool suppressed, string typeName)
        {
            try { return ReadPatternChecked(feature, name, suppressed, typeName); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private JObj ReadPatternChecked(PartFeature feature, string name, bool suppressed, string typeName)
        {
            List<string> needs = new List<string>();
            CheckCompute(feature, needs);
            Repeated repeated = ReadRepeated(feature, "pattern");
            JArr sources = RepeatedSources(repeated, "pattern", needs);
            object elements = EdgeCompatibility.FeatureInput(feature, "PatternElements");
            bool[] gone = new bool[CountOf(elements)];
            for (int i = 0; i < gone.Length; i++)
                gone[i] = Convert.ToBoolean(Property(Indexed(elements, i + 1), "Suppressed"));

            double[] min = null, max = null, center = null;
            try
            {
                RepeatedBounds(repeated, out min, out max);
                center = new[] { (min[0] + max[0]) / 2, (min[1] + max[1]) / 2, (min[2] + max[2]) / 2 };
            }
            catch (Exception) { min = max = null; } // Unshown refuses without them; the faces may do.

            Func<RepeatedFaces, List<PatternCandidate>> candidates;
            if (typeName == "CircularPatternFeature")
            {
                PatternRing ring = ReadRing(feature);
                candidates = delegate(RepeatedFaces f) { return PatternPlan.Circular(ring, center, needs, f.Seed, f.Made); };
            }
            else if (typeName == "RectangularPatternFeature")
            {
                RectangularPatternFeature rectangular = (RectangularPatternFeature)feature;
                PatternRun first = ReadRun(feature, "X", rectangular.XCount), second = ReadRun(feature, "Y", rectangular.YCount);
                string orientation = null;
                // Unread is no answer: then the faces have to show whether copies turn with a path.
                try { orientation = EnumName(EdgeCompatibility.FeatureInput(feature, "OrientationMethod"), "PatternOrientationEnum"); }
                catch (Exception) { }
                candidates = delegate { return PatternPlan.Rectangular(first, second, orientation, center, needs); };
            }
            else
            {
                List<IList<double[]>> choices;
                double[] reference;
                ReadPatternPoints(feature, out choices, out reference);
                candidates = delegate { return PatternPlan.PointChoices(choices, reference, needs); };
            }

            RepeatedFaces faces = ReadRepeatedFaces(feature, repeated, suppressed, "pattern");
            PatternChoice choice = PatternPlan.Choose(candidates(faces), needs, faces.Seed, faces.Made, faces.Unread, gone,
                delegate(PatternCandidate candidate) { return PatternPlan.Unshown(candidate, min, max, gone); });
            List<JObj> steps = PatternPlan.Steps(choice, name, suppressed, repeated.Bodies, sources, _ctx.NextId, NameTaken);
            if (steps.Count == 0)
            {
                _ctx.Warn(name + ": every copy of this pattern is suppressed, so it has no step");
                return null;
            }
            if (steps.Count > 1) _splitPatterns.Add(name);
            for (int i = 0; i < steps.Count - 1; i++) _timeline.Add(steps[i]);
            return steps[steps.Count - 1];
        }

        private static void CheckCompute(PartFeature feature, IList<string> needs)
        {
            if (PatternCompatibility.MayDiffer(EnumName(EdgeCompatibility.FeatureInput(feature, "ComputeType"), "PatternComputeTypeEnum")))
                needs.Add("that each copy ends like the original, which kAdjustToModelCompute leaves open");
        }

        private static Repeated ReadRepeated(PartFeature feature, string label)
        {
            object collection = EdgeCompatibility.FeatureInput(feature, "ParentFeatures");
            Repeated repeated = new Repeated();
            int count = CountOf(collection);
            for (int i = 1; i <= count; i++)
            {
                object parent = Indexed(collection, i);
                PartFeature source = parent as PartFeature;
                bool body = parent is SurfaceBody;
                if (source == null && !body)
                    throw new InvalidOperationException(label + "_parent_type: only features and solid bodies are supported");
                if (i > 1 && repeated.Bodies != body)
                    throw new InvalidOperationException(label + "_mixed_parents: features and bodies cannot be mixed");
                repeated.Bodies = body;
                repeated.Items.Add(parent);
                repeated.Names.Add(Convert.ToString(Property(parent, "Name")));
                repeated.Types.Add(body ? "SurfaceBody" : parent is ExtrudeFeature ? "ExtrudeFeature"
                    : parent is RevolveFeature ? "RevolveFeature" : TypeName(source.Type));
            }
            if (count == 0) throw new InvalidOperationException(label + "_parents: empty source selection");
            return repeated;
        }

        private JArr RepeatedSources(Repeated repeated, string label, IList<string> needs)
        {
            if (!repeated.Bodies)
                return PatternPlan.Sources(label + "_features", repeated.Names, repeated.Types, _timeline, _splitPatterns, needs);
            JArr names = new JArr();
            foreach (string body in repeated.Names) names.Add(body);
            return names;
        }

        private static void RepeatedBounds(Repeated repeated, out double[] min, out double[] max)
        {
            min = new[] { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity };
            max = new[] { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
            foreach (object item in repeated.Items)
            {
                object box = Property(item, "RangeBox");
                double[] low = Millimeters((Point)Property(box, "MinPoint")), high = Millimeters((Point)Property(box, "MaxPoint"));
                for (int a = 0; a < 3; a++)
                {
                    min[a] = Math.Min(min[a], low[a]);
                    max[a] = Math.Max(max[a], high[a]);
                }
            }
        }

        private bool NameTaken(string name)
        {
            foreach (object entry in _timeline)
            {
                JObj item = entry as JObj;
                if (item != null && Convert.ToString(item.Get("name")) == name) return true;
            }
            for (int i = 1; i <= _partDefinition.Features.Count; i++)
                if (_partDefinition.Features[i].Name == name) return true;
            return false;
        }

        // ---- the values of each kind ----

        private static PatternRing ReadRing(PartFeature feature)
        {
            PatternRing ring = new PatternRing {
                Count = PatternPlan.WholeCount(ParameterValue(EdgeCompatibility.FeatureInput(feature, "Count"))),
                AngleDeg = Units.RadToDeg(ParameterValue(EdgeCompatibility.FeatureInput(feature, "Angle"))),
                Fit = Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "FitWithinAngle")),
                MidPlane = Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "MidPlanePattern")),
                Natural = Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "NaturalAxisDirection"))
                // Turns stays open: what the setting means for a circular pattern isn't known, so the faces decide.
            };
            object entity = EdgeCompatibility.FeatureInput(feature, "AxisEntity");
            object geometry = entity is Face || entity is Edge ? Property(entity, "Geometry") : null;
            Cylinder cylinder = geometry as Cylinder;
            Cone cone = geometry as Cone;
            Circle circle = geometry as Circle;
            Arc3d arc = geometry as Arc3d;
            ring.AxisSenseUnknown = true;
            if (cylinder != null) { ring.Origin = Millimeters(cylinder.BasePoint); ring.Axis = Coordinates(cylinder.AxisVector); }
            else if (cone != null) { ring.Origin = Millimeters(cone.BasePoint); ring.Axis = Coordinates(cone.AxisVector); }
            else if (circle != null) { ring.Origin = Millimeters(circle.Center); ring.Axis = Coordinates(circle.Normal); }
            else if (arc != null) { ring.Origin = Millimeters(arc.Center); ring.Axis = Coordinates(arc.Normal); }
            else if (entity is Face)
                throw new InvalidOperationException("pattern_axis: the axis face is neither a cylinder nor a cone");
            else
            {
                double[] origin;
                ring.Axis = PatternVector(entity, out origin);
                ring.Origin = Millimeters(origin);
                ring.AxisSenseUnknown = false;
            }
            return ring;
        }

        /// <summary>One direction of a rectangular pattern, or null when the pattern has no second one.</summary>
        private PatternRun ReadRun(PartFeature feature, string axis, Parameter countParameter)
        {
            // A one-direction pattern has no second-direction parameters: YCount is null, the same as a count of one.
            if (countParameter == null)
            {
                if (axis == "Y") return null;
                throw new InvalidOperationException("pattern_count: XCount is not readable");
            }
            PatternRun run = new PatternRun { Count = PatternPlan.WholeCount(ParameterValue(countParameter)) };
            if (axis == "Y" && run.Count == 1) return null;
            run.MidPlane = Convert.ToBoolean(PathCompatibility.Read(feature, "RectangularPatternFeature",
                axis + "DirectionMidPlanePattern", axis + "MidPlanePattern"));
            // Inventor 2016 spells it XDirectionSpacingType; later releases use XSpacingType.
            run.Spacing = EnumName(PathCompatibility.Read(feature, "RectangularPatternFeature",
                axis + "DirectionSpacingType", axis + "SpacingType"), "PatternSpacingTypeEnum");
            run.Natural = Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "Natural" + axis + "Direction"));
            // Over the whole length of a curve, the distance isn't used.
            if (run.Spacing != "kFitToPathLength")
                run.DistanceMm = Units.CmToMm(ParameterValue(EdgeCompatibility.FeatureInput(feature, axis + "Spacing")));

            object entity = EdgeCompatibility.FeatureInput(feature, axis + "DirectionEntity");
            if (entity is WorkAxis) { double[] origin; run.Direction = PatternVector(entity, out origin); return run; }
            object geometry = CurveGeometry(entity);
            LineSegment line = geometry as LineSegment;
            if (line != null)
            {
                run.Direction = Coordinates(line.Direction);
                run.StraightLength = Motion.Distance(Millimeters(line.StartPoint), Millimeters(line.EndPoint));
                return run;
            }
            List<CurvePiece> pieces = new List<CurvePiece>();
            if (geometry != null) pieces.Add(Piece(entity, geometry));
            else
            {
                int count;
                try { count = CountOf(entity); }
                catch (Exception) { throw new InvalidOperationException("pattern_path: the " + axis + " direction is not an axis, an edge, a sketch curve, or a path"); }
                for (int i = 1; i <= count; i++)
                {
                    object item = PathCurve(Indexed(entity, i));
                    object curve = CurveGeometry(item);
                    if (curve == null) throw new InvalidOperationException("pattern_path: curve " + i + " of the path could not be read");
                    pieces.Add(Piece(item, curve));
                }
            }
            run.Path = new CurvePath(pieces);
            // Without a start point the ends of the path and the original's place are tried, and the faces decide.
            try { run.Start = PointOfEntity(EdgeCompatibility.FeatureInput(feature, axis + "DirectionStartPoint")); }
            catch (Exception) { }
            return run;
        }

        /// <summary>
        /// The points that can have a copy: the sketch's hole centers, and all of its points. The faces show which.
        /// </summary>
        private static void ReadPatternPoints(PartFeature feature, out List<IList<double[]>> choices, out double[] reference)
        {
            PlanarSketch sketch = PathCompatibility.Read(feature, "SketchDrivenPatternFeature", "Sketch") as PlanarSketch;
            if (sketch == null) throw new InvalidOperationException("pattern_points: only points of a planar sketch are supported");
            reference = PointOfEntity(PathCompatibility.Read(feature, "SketchDrivenPatternFeature", "ReferencePoint"));
            List<double[]> all = new List<double[]>(), centers = new List<double[]>();
            foreach (SketchPoint point in sketch.SketchPoints)
            {
                double[] at = Millimeters(point.Geometry3d);
                all.Add(at);
                bool center = false;
                try { center = Convert.ToBoolean(Property(point, "HoleCenter")); } catch (Exception) { }
                if (center) centers.Add(at);
            }
            choices = new List<IList<double[]>>();
            if (centers.Count > 0 && centers.Count < all.Count) choices.Add(centers);
            choices.Add(all);
        }

        private static double[] PointOfEntity(object entity)
        {
            WorkPoint work = entity as WorkPoint;
            SketchPoint sketched = entity as SketchPoint;
            Vertex vertex = entity as Vertex;
            Point point = work != null ? WorkPointGeometry(work) : sketched != null ? sketched.Geometry3d
                : vertex != null ? vertex.Point : entity as Point;
            if (point == null) throw new InvalidOperationException("expected a work point, sketch point, or corner");
            return Millimeters(point);
        }

        // ---- curves ----

        private static double[] Millimeters(Point p) { return Millimeters(Coordinates(p)); }
        private static double[] Millimeters(double[] cm)
        {
            return new[] { cm[0] * Units.CmToMmFactor, cm[1] * Units.CmToMmFactor, cm[2] * Units.CmToMmFactor };
        }

        // An item of a path is a curve itself, or holds one.
        private static object PathCurve(object item)
        {
            if (item is Edge || item is SketchEntity || item is SketchEntity3D) return item;
            foreach (string member in new[] { "SketchEntity", "Edge" })
            {
                try
                {
                    object curve = Property(item, member);
                    if (curve != null) return curve;
                }
                catch (Exception) { }
            }
            return item;
        }

        /// <summary>The curve of an edge or sketch curve in model space, or null when the entity is neither.</summary>
        private static object CurveGeometry(object entity)
        {
            if (entity is Edge || entity is SketchEntity3D) return Property(entity, "Geometry");
            return entity is SketchEntity ? Property(entity, "Geometry3d") : null;
        }

        private static CurvePiece Piece(object entity, object geometry)
        {
            LineSegment line = geometry as LineSegment;
            if (line != null) return CurvePiece.Line(Millimeters(line.StartPoint), Millimeters(line.EndPoint));
            Arc3d arc = geometry as Arc3d;
            if (arc != null)
            {
                double[] center = Millimeters(arc.Center), start = Millimeters(arc.StartPoint), end = Millimeters(arc.EndPoint);
                double[] normal = Coordinates(arc.Normal);
                foreach (double[] about in new[] { normal, Geo.Negate(normal) })
                {
                    CurvePiece piece = CurvePiece.Arc(center, start, about, arc.SweepAngle);
                    if (Motion.Distance(piece.At(piece.Length), end) <= 1e-3) return piece;
                }
                throw new InvalidOperationException("pattern_path: an arc's ends disagree with its sweep");
            }
            CurveEvaluator evaluator = EvaluatorOf(entity, geometry);
            double lo, hi;
            evaluator.GetParamExtents(out lo, out hi);
            return CurvePiece.Measured(delegate(double[] at) { return PointsAt(evaluator, at); }, lo, hi);
        }

        private static CurveEvaluator EvaluatorOf(object entity, object geometry)
        {
            Edge edge = entity as Edge;
            CurveEvaluator evaluator = edge != null ? edge.Evaluator : Property(geometry, "Evaluator") as CurveEvaluator;
            if (evaluator == null) throw new InvalidOperationException("pattern_path: a curve has no evaluator");
            return evaluator;
        }

        private static double[][] PointsAt(CurveEvaluator evaluator, double[] at)
        {
            double[] parameters = (double[])at.Clone(), flat = new double[3 * at.Length];
            evaluator.GetPointAtParam(ref parameters, ref flat);
            double[][] points = new double[at.Length][];
            for (int i = 0; i < points.Length; i++) points[i] = Millimeters(new[] { flat[3 * i], flat[3 * i + 1], flat[3 * i + 2] });
            return points;
        }

        // ---- faces ----

        /// <summary>
        /// Reads the faces with the end of part just after the feature, so that no later step has changed them.
        /// A repeated fillet or chamfer without the feature it rounds is refused here.
        /// </summary>
        private RepeatedFaces ReadRepeatedFaces(PartFeature feature, Repeated repeated, bool suppressed, string label)
        {
            RepeatedFaces faces = new RepeatedFaces();
            if (suppressed) { faces.Unread = "the feature is suppressed, so its copies have no faces"; return faces; }
            bool blends = false, restored = false;
            foreach (string type in repeated.Types) blends |= type == "FilletFeature" || type == "ChamferFeature";
            try
            {
                EdgeCompatibility.WithRollback(delegate { feature.SetEndOfPart(false); },
                    delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); restored = true; }, delegate {
                        // Read again: a body's faces belong to this point of the history.
                        Repeated now = ReadRepeated(feature, label);
                        if (blends) CheckBlends(now, label + "_features");
                        try
                        {
                            List<FaceMark> seed = new List<FaceMark>(), made = new List<FaceMark>();
                            foreach (object item in now.Items)
                                foreach (Face face in FacesOf(item)) seed.Add(Mark(face));
                            foreach (Face face in FacesOf(feature)) made.Add(Mark(face));
                            faces.Seed = seed;
                            faces.Made = made;
                        }
                        catch (Exception ex) { faces.Unread = "the faces could not be read: " + ex.Message; }
                        return true;
                    });
            }
            catch (InvalidOperationException) { throw; }
            catch (Exception ex)
            {
                // With the end of part left in the middle, every later feature would be read wrongly.
                if (!restored) throw;
                if (blends) throw new InvalidOperationException(label + "_features: what a repeated fillet or chamfer rounds could not be read: " + ex.Message);
                faces.Seed = faces.Made = null;
                faces.Unread = "the end of part could not be moved: " + ex.Message;
            }
            return faces;
        }

        private static Faces FacesOf(object source)
        {
            SurfaceBody body = source as SurfaceBody;
            Faces faces = body != null ? body.Faces : ((PartFeature)source).Faces;
            if (faces == null) throw new InvalidOperationException("the list of faces is null");
            return faces;
        }

        private static void CheckBlends(Repeated repeated, string label)
        {
            for (int i = 0; i < repeated.Items.Count; i++)
            {
                if (repeated.Types[i] != "FilletFeature" && repeated.Types[i] != "ChamferFeature") continue;
                List<IList<string>> beside = new List<IList<string>>();
                foreach (Face face in FacesOf(repeated.Items[i]))
                {
                    List<string> makers = new List<string>();
                    foreach (Edge edge in face.Edges)
                        foreach (Face side in edge.Faces)
                        {
                            string maker = "a feature that could not be read";
                            try { maker = Convert.ToString(Property(Property(side, "CreatedByFeature"), "Name")); } catch (Exception) { }
                            if (!makers.Contains(maker)) makers.Add(maker);
                        }
                    beside.Add(makers);
                }
                PatternPlan.Blend(label, repeated.Names[i], beside, repeated.Names);
            }
        }

        private static FaceMark Mark(Face face)
        {
            List<double[]> points = new List<double[]>();
            List<double> radii = new List<double>();
            foreach (Edge edge in face.Edges)
            {
                object geometry = edge.Geometry;
                LineSegment line = geometry as LineSegment;
                Circle circle = geometry as Circle;
                Arc3d arc = geometry as Arc3d;
                if (circle != null)
                {
                    points.Add(Millimeters(circle.Center));
                    radii.Add(circle.Radius * Units.CmToMmFactor);
                }
                else if (line != null)
                {
                    points.Add(Millimeters(line.StartPoint));
                    points.Add(Millimeters(line.EndPoint));
                }
                else
                {
                    CurveEvaluator evaluator = edge.Evaluator;
                    double lo, hi;
                    evaluator.GetParamExtents(out lo, out hi);
                    points.Add(CurvePiece.Middle(delegate(double[] at) { return PointsAt(evaluator, at); }, lo, hi));
                    double[][] ends = PointsAt(evaluator, new[] { lo, hi });
                    // A closed curve can start anywhere, so its start says nothing.
                    if (Motion.Distance(ends[0], ends[1]) > PatternProof.Tolerance) points.AddRange(ends);
                    if (arc != null) radii.Add(arc.Radius * Units.CmToMmFactor);
                }
            }
            return new FaceMark(face.SurfaceType.ToString(), face.Evaluator.Area * Units.Cm2ToMm2Factor, points, radii);
        }

        // ---- mirrors ----

        private JObj ReadMirror(PartFeature feature, string name, bool suppressed)
        {
            try { return ReadMirrorChecked(feature, name, suppressed); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private JObj ReadMirrorChecked(PartFeature feature, string name, bool suppressed)
        {
            // Inventor 2016 exposes MirrorPlaneEntity on MirrorFeature itself.
            object entity = EdgeCompatibility.FeatureInput(feature, "MirrorPlaneEntity");
            WorkPlane work = entity as WorkPlane;
            Face planar = entity as Face;
            Plane plane = work != null ? WorkPlaneGeometry(work) : planar == null ? null : planar.Geometry as Plane;
            if (plane == null) throw new UnsupportedException("Mirror_plane: expected a work plane or planar face");
            double[] root = Coordinates(plane.RootPoint), normal = Coordinates(plane.Normal);
            JObj mapped = ModelBuilder.MirrorPlane(root, normal);
            Repeated repeated = ReadRepeated(feature, "Mirror");
            List<string> needs = new List<string>();
            if (!repeated.Bodies) CheckCompute(feature, needs);
            JArr sources = RepeatedSources(repeated, "Mirror", needs);
            bool combine = false;
            if (repeated.Bodies)
            {
                try
                {
                    bool remove = Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "RemoveOriginal"));
                    bool create = Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "NewBodyOperation"));
                    combine = ModelBuilder.MirrorBodyCombine(remove, create);
                }
                catch (InvalidOperationException ex) { throw new UnsupportedException("Mirror_body_options: " + ex.Message); }
            }
            else if (!suppressed)
            {
                RepeatedFaces faces = ReadRepeatedFaces(feature, repeated, false, "Mirror");
                PatternPlan.Mirror(Millimeters(root), normal, needs, faces.Seed, faces.Made, faces.Unread);
            }
            JObj result = new JObj().Add("id", _ctx.NextId()).Add("name", name).Add("suppressed", suppressed)
                .Add("kind", "mirror").Add(repeated.Bodies ? "bodies" : "features", sources)
                .Add("plane", mapped);
            if (repeated.Bodies) result.Add("combine", combine);
            return result;
        }
    }
}
