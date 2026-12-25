using System;
using System.Collections.Generic;
using Inventor;

namespace Dutchman.Export.Inv
{
    /// <summary>Reads a part's feature history through Inventor's typed API into the neutral model.</summary>
    public sealed class Extractor
    {
        private readonly Inventor.Application _app;
        private readonly TransientGeometry _tg;
        // Ids, sketches, warnings, and the timeline. Source values are read into a state of their own.
        private readonly ExportState _state = new ExportState();
        private ExportContext _ctx { get { return _state.Context; } }
        private JArr _timeline { get { return _state.Timeline; } }
        private HashSet<string> _partialSketches { get { return _state.PartialSketches; } }
        private readonly string _snapshotFolder;
        private bool _hasBody;
        private int _newBodyOperations;
        // Inventor body names that a replayed command created under that same name
        // (an extrusion's body_name). Only these identify a body in the replay.
        private readonly HashSet<string> _namedBodies = new HashSet<string>();
        private List<string> _extrudeTargets;
        private bool _profileOnly;
        private PartComponentDefinition _partDefinition;

        public Extractor(Inventor.Application app, string snapshotFolder = null)
        {
            _app = app;
            _snapshotFolder = snapshotFolder;
            _tg = app.TransientGeometry;
        }

        public ExportContext Context { get { return _ctx; } }

        /// <summary>Build the neutral model of a part. Never throws for one bad feature.</summary>
        public JObj Extract(PartDocument doc)
        {
            PartComponentDefinition def = doc.ComponentDefinition;
            _partDefinition = def;
            JArr parameters = new JArr();
            try { ReadParameters(def, parameters); }
            catch (Exception ex) { _ctx.Warn("parameters could not be read: " + ex.Message); }

            JArr storedBodies = new JArr(), replaced = new JArr();
            string storedKind = null;
            try { storedKind = StoredShape.Kind(def); }
            catch (Exception ex)
            {
                storedKind = "derived/member detection";
                _ctx.Warn("IsiPartMember; ReferenceComponents.DerivedPartComponents; DerivedAssemblyComponents: " + ex.Message);
            }
            if (storedKind == null)
            {
                WalkFeatures(def);
                string part = "part";
                try { part = doc.DisplayName; } catch (Exception) { }
                StoredFallback.Apply(part, _timeline, replaced, _ctx.Warnings, delegate {
                    return StoredShape.Read(_app, def, _ctx.NextId(), part + " (finished shape)", _snapshotFolder, storedBodies, _ctx.Warnings);
                });
            }
            else
            {
                string name = doc.DisplayName + " (" + storedKind + ")";
                try
                {
                    if (storedKind == "derived/member detection")
                        throw new InvalidOperationException(name + ": cannot identify stored shape; tried IsiPartMember; ReferenceComponents.DerivedPartComponents; ReferenceComponents.DerivedAssemblyComponents");
                    _timeline.Add(StoredShape.Read(_app, def, _ctx.NextId(), name, _snapshotFolder, storedBodies, _ctx.Warnings));
                }
                catch (Exception ex) { _timeline.Add(ModelBuilder.Unsupported(_ctx.NextId(), name, false, storedKind, ex.Message)); }
            }

            JArr bodies = new JArr();
            try { ReadBodies(def, bodies); }
            catch (Exception ex) { _ctx.Warn("body properties could not be read: " + ex.Message); }
            // Several stored solids are listed one by one, as they arrive; a lump has no body of its own in Inventor.
            if (storedBodies.Count > 1) bodies = storedBodies;

            JArr work = new JArr();
            try { ReadWorkGeometry(def, work); }
            catch (Exception ex) { _ctx.Warn("work geometry could not be read: " + ex.Message); }

            string version = "";
            try { version = _app.SoftwareVersion.DisplayVersion; } catch (Exception) { }
            string document = "";
            try { document = doc.DisplayName; } catch (Exception) { }
            return ModelBuilder.Root(version, document, parameters, _timeline, bodies, _ctx.Warnings, work, replaced);
        }

        // ---- timeline ----

        private void WalkFeatures(PartComponentDefinition def)
        {
            int n = 0;
            try { n = def.Features.Count; } catch (Exception ex) { _ctx.Warn("the feature list could not be read: " + ex.Message); return; }
            for (int i = 1; i <= n; i++)
            {
                PartFeature f = null;
                string name = "feature" + i;
                string typeName = "Unknown";
                _flangeEdges = null; // never list an earlier flange's edges
                _foldBends = null;
                bool suppressed = false;
                try
                {
                    f = def.Features[i];
                    name = f.Name;
                    typeName = TypeName(f.Type);
                    suppressed = f.Suppressed;
                    if (f.IsOwnedByFeature) continue; // the owner is exported or explicitly reported as unsupported
                }
                catch (Exception ex)
                {
                    _timeline.Add(ModelBuilder.Unsupported(_ctx.NextId(), name, suppressed, typeName, "its entry could not be read"));
                    _ctx.Warn(name + ": its entry could not be read: " + ex.Message);
                    continue;
                }
                try
                {
                    JObj item = ReadFeature(f, name, suppressed, typeName);
                    if (item != null) _timeline.Add(item);
                }
                catch (UnsupportedException why)
                {
                    _timeline.Add(RefusedFeature(f, name, suppressed, typeName, why.Message));
                    _ctx.Warn(name + ": " + typeName + " skipped: " + why.Message);
                }
                catch (Exception ex)
                {
                    string where = FirstFrame(ex);
                    _timeline.Add(RefusedFeature(f, name, suppressed, typeName, "could not be read: " + ex.Message + where));
                    _ctx.Warn(name + ": " + typeName + " could not be read: " + ex.Message + where);
                }
            }
        }

        /// <summary>" (at Method line N)" for the first frame of an unexpected exception, so a report says where it came from.</summary>
        private static string FirstFrame(Exception ex)
        {
            try
            {
                System.Diagnostics.StackFrame f = new System.Diagnostics.StackTrace(ex, true).GetFrame(0);
                if (f == null) return "";
                return " (at " + f.GetMethod().Name + " line " + f.GetFileLineNumber() + ")";
            }
            catch (Exception) { return ""; }
        }

        private static string TypeName(ObjectTypeEnum t)
        {
            string s = t.ToString();
            if (s.StartsWith("k", StringComparison.Ordinal)) s = s.Substring(1);
            if (s.EndsWith("Object", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 6);
            return s;
        }

        private JObj ReadFeature(PartFeature f, string name, bool suppressed, string typeName)
        {
            if (typeName == "UnfoldFeature" || typeName == "RefoldFeature")
                return ReadSheetFold(f, name, suppressed, typeName == "RefoldFeature");
            if (typeName == "CornerSeamFeature")
                throw new UnsupportedException(FlangeCompatibility.CornerSeamRefusal(
                    delegate(string path) { return FeatureProperty(f, path); }));
            if (typeName == "HemFeature")
                return ReadHem((HemFeature)f, name, suppressed);
            if (typeName == "FlangeFeature" || typeName == "ContourFlangeFeature")
                return ReadFlange(f, name, suppressed, typeName == "ContourFlangeFeature");
            if (typeName == "RectangularPatternFeature" || typeName == "CircularPatternFeature")
                return ReadPattern(f, name, suppressed, typeName == "CircularPatternFeature");
            if (typeName == "CombineFeature") return ReadCombine(f, name, suppressed);
            if (typeName == "MoveFeature") return ReadMoveBodies(f, name, suppressed);
            if (typeName == "RibFeature" || typeName == "EmbossFeature" || typeName == "LoftFeature")
            {
                try
                {
                    return typeName == "RibFeature" ? ReadRib(f, name, suppressed)
                        : typeName == "EmbossFeature" ? ReadEmboss(f, name, suppressed)
                        : ReadLoft(f, name, suppressed).Add("source_values", LoftValues(f, suppressed));
                }
                catch (Exception ex)
                {
                    throw new UnsupportedException(ex.Message + "; " + ModelBuilder.FeatureReadRefusal(typeName,
                        delegate(string path) { return FeatureProperty(f, path); }));
                }
            }
            if (typeName == "MoveFaceFeature" || typeName == "DeleteFaceFeature" || typeName == "ReplaceFaceFeature")
            {
                try { return ReadFaceEdit(f, name, suppressed, typeName); }
                catch (Exception ex) { throw new UnsupportedException(ex.Message + "; " + ModelBuilder.FeatureReadRefusal(typeName,
                    delegate(string path) { return FeatureProperty(f, path); })); }
            }
            if (typeName == "DirectEditFeature") return ReadDirectEdit(f, name, suppressed);
            if (typeName == "ThreadFeature") return ReadThread(f, name, suppressed);
            if (typeName == "FaceDraftFeature") return ReadFaceDraft(f, name, suppressed);
            if (typeName == "ShellFeature") return ReadShell(f, name, suppressed);
            if (typeName == "ThickenFeature") return ReadThicken(f, name, suppressed);
            if (typeName == "BoundaryPatchFeature" || typeName == "StitchFeature" || typeName == "KnitFeature"
                || typeName == "SculptFeature" || typeName == "TrimFeature" || typeName == "ExtendFeature"
                || typeName == "TrimSurfaceFeature" || typeName == "ExtendSurfaceFeature")
            {
                try { return ReadSheetChange(f, name, suppressed, typeName); }
                catch (Exception ex) { throw new UnsupportedException(ex.Message + "; " + SurfaceCompatibility.Refusal(typeName)); }
            }
            if (typeName == "SplitFeature") return ReadSplit(f, name, suppressed);
            if (typeName == "CornerRoundFeature") return ReadCornerRound(f, name, suppressed);
            if (typeName == "FaceFeature") return ReadSheetFace(f, name, suppressed);
            if (typeName == "ChamferFeature") return ReadChamfer(f, name, suppressed);
            if (typeName == "CoilFeature" || typeName == "SweepFeature")
            {
                try { return typeName == "CoilFeature" ? ReadCoil(f, name, suppressed) : ReadSweep(f, name, suppressed); }
                catch (Exception ex) { throw new UnsupportedException(ex.Message + "; " + ModelBuilder.FeatureReadRefusal(typeName,
                    delegate(string path) { return FeatureProperty(f, path); })); }
            }
            if (typeName == "MirrorFeature") return ReadMirror(f, name, suppressed);
            switch (f.Type)
            {
                case ObjectTypeEnum.kExtrudeFeatureObject: return ReadExtrude((ExtrudeFeature)f, name, suppressed);
                case ObjectTypeEnum.kRevolveFeatureObject: return ReadRevolve((RevolveFeature)f, name, suppressed);
                case ObjectTypeEnum.kFilletFeatureObject: return ReadFillet((FilletFeature)f, name, suppressed);
                case ObjectTypeEnum.kHoleFeatureObject: return ReadHole((HoleFeature)f, name, suppressed);
                default:
                    string reason = ModelBuilder.UnsupportedReason(typeName);
                    _ctx.Warn(name + ": " + typeName + ": " + reason);
                    return ModelBuilder.Unsupported(_ctx.NextId(), name, suppressed, typeName, reason);
            }
        }

        // ---- sketches ----

        /// <summary>The builder of a sketch, reading it the first time it is needed so it lands just before its first feature.</summary>
        private SketchBuilder SketchFor(PlanarSketch sk)
        {
            SketchBuilder sb;
            if (_ctx.SketchesByName.TryGetValue(sk.Name, out sb))
            {
                if (!_profileOnly && _partialSketches.Contains(sk.Name))
                    throw new UnsupportedException(sk.Name + ": partial sketch requires selected-profile validation");
                return sb;
            }
            sb = new SketchBuilder(_ctx.NextId(), sk.Name, false);
            sb.Plane = ReadPlane(sk);
            int bad = 0;
            foreach (SketchLine l in sk.SketchLines)
            {
                try
                {
                    LineSegment2d geometry = l.Geometry;
                    if (geometry == null) throw new UnsupportedException("SketchLine.Geometry: null");
                    Point2d a = geometry.StartPoint, b = geometry.EndPoint;
                    sb.AddLine(a.X, a.Y, b.X, b.Y, l.Construction);
                }
                catch (Exception) { bad++; }
            }
            foreach (SketchArc ar in sk.SketchArcs)
            {
                try
                {
                    Point2d c = ar.CenterSketchPoint.Geometry, s = ar.StartSketchPoint.Geometry, e = ar.EndSketchPoint.Geometry;
                    sb.AddArc(c.X, c.Y, s.X, s.Y, e.X, e.Y, ar.Radius, ar.SweepAngle, ar.Construction);
                }
                catch (Exception) { bad++; }
            }
            foreach (SketchCircle ci in sk.SketchCircles)
            {
                try
                {
                    Point2d c = ci.CenterSketchPoint.Geometry;
                    sb.AddCircle(c.X, c.Y, ci.Radius, ci.Construction);
                }
                catch (Exception) { bad++; }
            }
            foreach (SketchPoint p in sk.SketchPoints)
            {
                try
                {
                    if (p.Reference) continue;
                    Point2d g = p.Geometry;
                    sb.AddPoint(g.X, g.Y);
                }
                catch (Exception) { bad++; }
            }
            if (bad > 0 && !_profileOnly) throw new UnsupportedException(sk.Name + ": " + bad + " sketch entities could not be read; partial sketches are refused");
            int other = 0;
            foreach (string collection in new[] { "SketchEllipses", "SketchEllipticalArcs", "SketchSplines",
                "SketchControlPointSplines", "SketchEquationCurves" })
            {
                object curves;
                try { curves = Property(sk, collection); }
                catch (Exception ex) { throw new UnsupportedException(sk.Name + ": " + collection + ": exact collection unavailable: " + ex.Message); }
                int count = Convert.ToInt32(Property(curves, "Count"));
                for (int index = 1; index <= count; index++)
                {
                    string kind = collection.Substring(0, collection.Length-1);
                    try { sb.AddSpline(SketchCurveCompatibility.Read(Indexed(curves, index), kind)); }
                    catch (Exception ex)
                    {
                        if (!_profileOnly) throw new UnsupportedException(sk.Name + ": " + ex.Message);
                        other++;
                        _ctx.Warn(sk.Name + ": " + ex.Message);
                    }
                }
            }
            if (bad > 0 || other > 0) _partialSketches.Add(sk.Name);
            try { ReadConstraints(sk, sb); }
            catch (Exception ex) { _ctx.Warn(sk.Name + ": constraints could not be read: " + ex.Message); }
            try { ReadDimensions(sk, sb); }
            catch (Exception ex) { _ctx.Warn(sk.Name + ": dimensions could not be read: " + ex.Message); }
            _ctx.SketchesByName[sk.Name] = sb;
            _timeline.Add(sb.Build());
            return sb;
        }

        private JObj ReadPlane(PlanarSketch sk)
        {
            try { return ReadEvaluatedPlane(sk); }
            catch (Exception ex) { throw new UnsupportedException(sk.Name + ": unresolved model-space sketch frame (SketchToModelSpace): " + ex.Message); }
        }

        private JObj ReadEvaluatedPlane(PlanarSketch sk)
        {
            Point o = sk.SketchToModelSpace(_tg.CreatePoint2d(0, 0));
            Point px = sk.SketchToModelSpace(_tg.CreatePoint2d(1, 0));
            Point py = sk.SketchToModelSpace(_tg.CreatePoint2d(0, 1));
            double[] origin = new double[] { o.X, o.Y, o.Z };
            double[] x = new double[] { px.X - o.X, px.Y - o.Y, px.Z - o.Z };
            double[] y = new double[] { py.X - o.X, py.Y - o.Y, py.Z - o.Z };
            try { WorkGeometryCompatibility.Frame(origin, x, y); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(sk.Name + ": unresolved sketch frame: " + ex.Message); }
            return ModelBuilder.Plane(origin, x, y);
        }

        /// <summary>The sketch's own normal as the sketch axes give it (x cross y).</summary>
        private double[] SketchNormal(PlanarSketch sk)
        {
            Point o = sk.SketchToModelSpace(_tg.CreatePoint2d(0, 0));
            Point px = sk.SketchToModelSpace(_tg.CreatePoint2d(1, 0));
            Point py = sk.SketchToModelSpace(_tg.CreatePoint2d(0, 1));
            double[] x = new double[] { px.X - o.X, px.Y - o.Y, px.Z - o.Z };
            double[] y = new double[] { py.X - o.X, py.Y - o.Y, py.Z - o.Z };
            return Geo.Normalize(Geo.Cross(x, y));
        }

        /// <summary>The direction Inventor calls positive for a sketch feature, as a sign against the sketch's own x cross y.</summary>
        private bool InventorNormalFlipped(PlanarSketch sk)
        {
            try
            {
                UnitVector n = sk.PlanarEntityGeometry.Normal;
                return Geo.NormalFlipped(new double[] { n.X, n.Y, n.Z }, SketchNormal(sk));
            }
            catch (Exception ex) { throw new UnsupportedException("the sketch normal could not be read: " + ex.Message); }
        }

        private static string KeyOf(SketchEntity e)
        {
            SketchLine l = e as SketchLine;
            if (l != null)
            {
                LineSegment2d geometry = l.Geometry;
                if (geometry == null) throw new UnsupportedException("SketchLine.Geometry: null");
                Point2d a = geometry.StartPoint, b = geometry.EndPoint;
                return SketchBuilder.LineKey(a.X, a.Y, b.X, b.Y);
            }
            SketchArc ar = e as SketchArc;
            if (ar != null)
            {
                Point2d c = ar.CenterSketchPoint.Geometry, s = ar.StartSketchPoint.Geometry, en = ar.EndSketchPoint.Geometry;
                return SketchBuilder.ArcKey(c.X, c.Y, ar.Radius, s.X, s.Y, en.X, en.Y);
            }
            SketchCircle ci = e as SketchCircle;
            if (ci != null)
            {
                Point2d c = ci.CenterSketchPoint.Geometry;
                return SketchBuilder.CircleKey(c.X, c.Y, ci.Radius);
            }
            return null;
        }

        private void ReadConstraints(PlanarSketch sk, SketchBuilder sb)
        {
            foreach (GeometricConstraint c in sk.GeometricConstraints)
            {
                string type = TypeName(c.Type);
                if (type.EndsWith("Constraint", StringComparison.Ordinal)) type = type.Substring(0, type.Length - 10);
                sb.AddConstraint(type.ToLowerInvariant(), new string[0]);
            }
        }

        private void ReadDimensions(PlanarSketch sk, SketchBuilder sb)
        {
            foreach (DimensionConstraint d in sk.DimensionConstraints)
            {
                string type = TypeName(d.Type);
                if (type.EndsWith("Constraint", StringComparison.Ordinal)) type = type.Substring(0, type.Length - 10);
                Parameter p = d.Parameter;
                double v = (double)p.Value;
                string unit = (string)p.get_Units();
                string q = ModelBuilder.Quantity(unit);
                double value = q == "angle" ? Units.RadToDeg(v) : (q == "length" ? Units.CmToMm(v) : v);
                sb.AddDimension(type, new string[0], value, p.Expression);
            }
        }

        // ---- profiles ----

        private IList<Region> ReadProfile(Profile profile, out SketchBuilder sketch, out PlanarSketch planar)
        {
            IList<Region> sourceRegions;
            return ReadProfile(profile, out sketch, out planar, out sourceRegions);
        }

        private IList<Region> ReadProfile(Profile profile, out SketchBuilder sketch, out PlanarSketch planar,
            out IList<Region> sourceRegions)
        {
            if (profile == null) throw new UnsupportedException("feature-selected profile is null (consumed or unavailable)");
            planar = profile.Parent as PlanarSketch;
            if (planar == null) throw new UnsupportedException("the profile is not on a planar sketch");
            sketch = SketchFor(planar);
            List<Region> regions = new List<Region>();
            Region current = null;
            Dictionary<string, double[]> boundary = new Dictionary<string, double[]>();
            bool needsPoints = false;
            bool straight = true;
            for (int i = 1; i <= profile.Count; i++)
            {
                ProfilePath path = profile[i];
                if (path == null) throw new UnsupportedException("Profile.Item[" + i + "]: null path");
                if (current == null || path.AddsMaterial)
                {
                    current = new Region();
                    regions.Add(current);
                }
                if (!path.Closed) throw new UnsupportedException(planar.Name + ": open profile path");
                Loop loop = new Loop(path.AddsMaterial);
                for (int j = 1; j <= path.Count; j++)
                {
                    ProfileEntity pe = path[j];
                    if (pe == null) throw new UnsupportedException("ProfilePath.Item[" + j + "]: null entity");
                    // Curve is Object in the 2016 interop. Dispatch by its declared
                    // discriminator, then QueryInterface with an explicit cast.
                    object curve = pe.Curve;
                    if (curve == null) throw new UnsupportedException("ProfileEntity.Curve: null at path " + i + ", entity " + j);
                    string curveType = EnumName(pe.CurveType, "Curve2dTypeEnum");
                    int curveCode = (int)pe.CurveType;
                    if (curveCode == 5254 || curveCode == 5255 || curveCode == 5256)
                    {
                        try
                        {
                            sketch.AddProfileSpline(loop,
                                SketchCurveCompatibility.ReadProfile(curve, curveCode, false),
                                SketchCurveCompatibility.ReadProfile(curve, curveCode, pe.OpposedToSketchEntity));
                            ModelBuilder.AddNurbsBoundary(loop, SketchCurveCompatibility.ReadProfileData(curve, curveCode), 0);
                            straight = false;
                        }
                        catch (Exception ex) { throw new UnsupportedException(planar.Name + ": " + curveType + ": " + ex.Message); }
                        continue;
                    }
                    LineSegment2d segment = null;
                    Arc2d arcPiece = null;
                    Circle2d circle = null;
                    if (curveType == "kLineSegmentCurve2d") segment = (LineSegment2d)curve;
                    else if (curveType == "kCircularArcCurve2d") arcPiece = (Arc2d)curve;
                    else if (curveType == "kCircleCurve2d") circle = (Circle2d)curve;
                    else throw new UnsupportedException("ProfileEntity.CurveType: " + curveType);
                    SketchEntity se = pe.SketchEntity;
                    string key = se == null ? null : KeyOf(se);
                    string id = key == null ? null : sketch.Find(key);
                    if (id == null) throw new UnsupportedException("a profile curve is not a line, arc, or circle of its sketch");
                    if (segment != null)
                    {
                        try
                        {
                            LineSegment2d piece = segment;
                            if (piece == null) throw new InvalidOperationException("not an exact line segment");
                            Point2d a = piece.StartPoint, b = piece.EndPoint;
                            // Each occurrence can be a different trimmed piece of one parent.
                            if (SketchBuilder.LineKey(a.X, a.Y, b.X, b.Y) != key) needsPoints = true;
                            // Keep the original curve id for ordinary loops.
                            if (needsPoints || SketchBuilder.LineKey(a.X, a.Y, b.X, b.Y) != key)
                                id = id + "_profile_" + i + "_" + j;
                            boundary[id] = new double[] { a.X, a.Y, b.X, b.Y };
                        }
                        catch (Exception ex) { throw new UnsupportedException(planar.Name + ": profile curve " + id + ": " + ex.Message); }
                    }
                    else
                    {
                        straight = false;
                        try
                        {
                            LineSegment2d line = segment;
                            Arc2d arc = arcPiece;
                            string trimmed = null;
                            if (line != null) trimmed = SketchBuilder.LineKey(line.StartPoint.X, line.StartPoint.Y, line.EndPoint.X, line.EndPoint.Y);
                            else if (arc != null) trimmed = SketchBuilder.ArcKey(arc.Center.X, arc.Center.Y, arc.Radius, arc.StartPoint.X, arc.StartPoint.Y, arc.EndPoint.X, arc.EndPoint.Y);
                            else if (circle != null && se is SketchCircle) trimmed = key;
                            if (trimmed == null) throw new InvalidOperationException("unsupported profile curve");
                            if (trimmed != key)
                            {
                                loop.Trimmed = true;
                                needsPoints = true;
                            }
                        }
                        catch (Exception ex) { throw new UnsupportedException(planar.Name + ": profile curve " + id + ": " + ex.Message); }
                    }
                    // Retain topology from each actual profile occurrence, not the whole sketch.
                    if (segment != null)
                    {
                        Point2d a = segment.StartPoint, b = segment.EndPoint;
                        bool useX = Math.Abs(b.X-a.X) >= Math.Abs(b.Y-a.Y);
                        double u = useX ? a.X : a.Y, v = useX ? b.X : b.Y;
                        loop.Pieces.Add(new BoundaryPiece { Parent = key, Min = Math.Min(u,v), Max = Math.Max(u,v),
                            Start = new[] { a.X,a.Y }, End = new[] { b.X,b.Y } });
                    }
                    else if (arcPiece != null)
                    {
                        Point2d a = arcPiece.StartPoint, b = arcPiece.EndPoint;
                        double start = Math.Atan2(a.Y-arcPiece.Center.Y, a.X-arcPiece.Center.X);
                        double end = start + arcPiece.SweepAngle;
                        double lo = Math.Min(start,end), hi = Math.Max(start,end);
                        // Shift copies handle intervals crossing the angular seam.
                        for (int shift = -1; shift <= 1; shift++)
                            loop.Pieces.Add(new BoundaryPiece { Parent = key,
                                Min = lo + shift*2*Math.PI, Max = hi + shift*2*Math.PI,
                                Start = new[] { a.X,a.Y }, End = new[] { b.X,b.Y } });
                    }
                    if (segment != null)
                    {
                        Point2d a = segment.StartPoint, b = segment.EndPoint;
                        loop.Boundary.Add(new[] { a.X,a.Y,b.X,b.Y });
                    }
                    else if (arcPiece != null)
                        ModelBuilder.AddArcBoundary(loop, arcPiece.Center.X, arcPiece.Center.Y, arcPiece.Radius,
                            Math.Atan2(arcPiece.StartPoint.Y-arcPiece.Center.Y, arcPiece.StartPoint.X-arcPiece.Center.X), arcPiece.SweepAngle);
                    else
                    {
                        ModelBuilder.AddArcBoundary(loop, circle.Center.X, circle.Center.Y, circle.Radius, 0, 2*Math.PI);
                    }
                    loop.Curves.Add(id);
                }
                current.Loops.Add(loop);
            }
            sourceRegions = regions;
            if (regions.Count == 0) throw new UnsupportedException("no profile");
            if (straight)
            {
                List<double[]> lines = new List<double[]>(boundary.Values);
                foreach (SketchLine line in planar.SketchLines)
                {
                    if (line.Construction) continue;
                    LineSegment2d geometry = line.Geometry;
                    if (geometry == null) throw new UnsupportedException("SketchLine.Geometry: null in profile sketch");
                    Point2d a = geometry.StartPoint, b = geometry.EndPoint;
                    lines.Add(new double[] { a.X, a.Y, b.X, b.Y });
                }
                try { return ModelBuilder.SelectLineRegions(regions, lines, boundary, needsPoints); }
                catch (Exception ex) { throw new UnsupportedException(planar.Name + ": exact profile regions: " + ex.Message); }
            }
            if (needsPoints || _profileOnly)
                foreach (Region region in regions) region.Point = ModelBuilder.InteriorPoint(region);
            foreach (Region region in regions) region.SourceRegionCount = regions.Count;
            return regions;
        }

        private string Operation(PartFeatureOperationEnum op, bool scopeVerified = false)
        {
            string o = null;
            switch (op)
            {
                case PartFeatureOperationEnum.kJoinOperation: o = "join"; break;
                case PartFeatureOperationEnum.kCutOperation: o = "cut"; break;
                case PartFeatureOperationEnum.kIntersectOperation: o = "intersect"; break;
                case PartFeatureOperationEnum.kNewBodyOperation: o = "new"; break;
            }
            if (o == null) throw new UnsupportedException("a surface operation");
            if (!_hasBody && o == "join") o = "new"; // the first feature has nothing to join to
            if (o == "new") _newBodyOperations++;
            if (!scopeVerified) CheckBooleanBodyScope(o);
            return o;
        }

        private void CheckBooleanBodyScope(string operation)
        {
            if (operation == "new") return;
            int solids = 0;
            // Do not default a failed body-count read to a single target.
            foreach (SurfaceBody body in _partDefinition.SurfaceBodies)
                if (body.IsSolid) solids++;
            SolidFeatureCompatibility.CheckBooleanBodyScope(operation, Math.Max(solids, _newBodyOperations));
        }

        // Compare at the input history position: final bodies and a count of new-body
        // operations cannot describe the targets of an earlier boolean.
        private bool ExtrudeAffectsAllBodies(ExtrudeFeature feature, PartFeatureOperationEnum operation)
        {
            if (operation == PartFeatureOperationEnum.kNewBodyOperation || (!_hasBody && operation == PartFeatureOperationEnum.kJoinOperation)) return true;
            return EdgeCompatibility.WithRollback(delegate { feature.SetEndOfPart(true); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                    // Inventor 2016 has AffectedBodies on ExtrudeDefinition (an ObjectCollection), not on the feature.
                    ObjectCollection affected;
                    try { affected = feature.Definition.AffectedBodies; }
                    catch (Exception ex) { throw new InvalidOperationException("BooleanBodyScope: ExtrudeDefinition.AffectedBodies: " + ex.Message); }
                    var selected = new List<string>();
                    int count = affected.Count;
                    for (int i = 1; i <= count; i++)
                    {
                        SurfaceBody picked = affected[i] as SurfaceBody;
                        if (picked == null) throw new InvalidOperationException("BooleanBodyScope: an affected body is not a SurfaceBody");
                        selected.Add(picked.Name);
                    }
                    var solids = new List<string>();
                    foreach (SurfaceBody body in _partDefinition.SurfaceBodies)
                        if (body.IsSolid) solids.Add(body.Name);
                    _extrudeTargets = SolidFeatureCompatibility.AffectedBodyTargets(selected, solids, _namedBodies);
                    return true;
                });
        }

        private static string Direction(PartFeatureExtentDirectionEnum d)
        {
            switch (d)
            {
                case PartFeatureExtentDirectionEnum.kPositiveExtentDirection: return "positive";
                case PartFeatureExtentDirectionEnum.kNegativeExtentDirection: return "negative";
                case PartFeatureExtentDirectionEnum.kSymmetricExtentDirection: return "symmetric";
                default: throw new UnsupportedException("unknown extent direction " + d);
            }
        }

        // ---- features ----

        // Late-bound properties keep the 2016 interop build independent of later API additions.
        // A missing property fails the whole feature; never substitute a style default.
        private static object Property(object source, string name)
        {
            return EdgeCompatibility.Property(source, name);
        }

        private static object FeatureProperty(object source, string path)
        {
            foreach (string member in path.Split('.')) source = Property(source, member);
            return source;
        }

        private static string EnumName(object value, string typeName)
        {
            Type type = typeof(PartFeature).Assembly.GetType("Inventor." + typeName, true);
            return Enum.ToObject(type, value).ToString();
        }

        private static double ParameterValue(object source)
        {
            return Convert.ToDouble(Property(source, "Value"), System.Globalization.CultureInfo.InvariantCulture);
        }

        private static object FlangeProperty(object source, string name)
        {
            try { return Property(source, name); }
            catch (Exception ex) { throw new UnsupportedException("flange " + name + " could not be read exactly: " + ex.Message); }
        }

        // Probe every independent option before deciding whether a feature is representable.
        // Property availability differs across Inventor releases; missing is never default.
        private static object FlangePath(object definition, string path)
        {
            object value = definition;
            foreach (string part in path.Split('.'))
            {
                if (value == null) return null;
                value = Property(value, part);
            }
            return value;
        }

        // All attachment edges of the flange being read, or null until every one has been read.
        // A refused flange lists them in its source values without another rollback.
        private JArr _flangeEdges;
        // The bends of the refused unfold or refold, seen while its own read had the end of part moved.
        private List<FoldBendReading> _foldBends;

        private JObj ReadFlange(PartFeature f, string name, bool suppressed, bool contour)
        {
            if (contour) return ReadContourFlange(f, name, suppressed);
            object definition = FlangeProperty(f, "Definition");
            string audit = ModelBuilder.FlangeAudit(contour,
                delegate(string path) { return FlangePath(definition, path); });
            try
            {
                return ReadFlangeCore(f, name, suppressed, contour);
            }
            catch (UnsupportedException ex)
            {
                throw new UnsupportedException(ex.Message + "; " + audit);
            }
        }

        private static object ReadFlangeField(object definition, string field, params string[] paths)
        {
            try { return ModelBuilder.FlangeRead(field,
                delegate(string path) { return FlangePath(definition, path); }, paths); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private object SourceField(object source, string path)
        {
            foreach (string member in path.Split('.')) source = Property(source, member);
            if (source == null) throw new InvalidOperationException(path + " is null");
            return source;
        }

        // A point on a straight edge and its two ends, in millimeters.
        private static JObj EdgeValues(Edge edge)
        {
            LineSegment line = edge.Geometry as LineSegment;
            if (line == null) throw new InvalidOperationException("an attachment edge is not straight");
            double[] point = PointOn(edge), start = Coordinates(line.StartPoint), end = Coordinates(line.EndPoint);
            return new JObj().Add("point", Units.Point3Mm(point[0], point[1], point[2]))
                .Add("start", Units.Point3Mm(start[0], start[1], start[2]))
                .Add("end", Units.Point3Mm(end[0], end[1], end[2]));
        }

        // InternalName isn't on the documented Bend page; where Inventor has none, the name stays unread.
        private object BendName(object bend) { return SourceField(bend, "InternalName"); }

        // The one planar sketch a contour flange's path is drawn on.
        // ContourFlangeDefinition_Path.htm, Path_Item.htm, PathEntity_SketchEntity.htm, SketchEntity_Parent.htm.
        private PlanarSketch ContourSketch(object path)
        {
            PlanarSketch sketch = null;
            for (int i = 1; i <= CountOf(path); i++)
            {
                SketchEntity entity = SourceField(Indexed(path, i), "SketchEntity") as SketchEntity;
                PlanarSketch plane = entity == null ? null : entity.Parent as PlanarSketch;
                if (plane == null) throw new InvalidOperationException("Path item " + i + " is not on a planar sketch");
                if (sketch != null && plane.Name != sketch.Name) throw new InvalidOperationException("the path spans several sketches");
                sketch = plane;
            }
            if (sketch == null) throw new InvalidOperationException("the path is empty");
            return sketch;
        }

        // A length setting of a bend or style: a parameter, a number in cm, or an expression with its unit.
        private static double SheetLengthMm(SheetMetalComponentDefinition sheet, object value)
        {
            if (value == null) throw new InvalidOperationException("value is null");
            string expression = value as string;
            if (expression != null)
                return FlangeCompatibility.ExpressionLengthMm("the size", expression,
                    delegate(string text, string unit) { return sheet.Parameters.GetValueFromExpression(text, unit); });
            return Units.CmToMm(value is IConvertible
                ? Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture) : ParameterValue(value));
        }

        // The relief settings have the same names on BendOptions and on the sheet-metal style.
        private static object ReliefSetting(SheetMetalComponentDefinition sheet, object source, string field)
        {
            if (field == "relief_shape") return EnumName(SheetSetting(source, "BendReliefShape"), "BendReliefShapeEnum");
            object value = SheetSetting(source, field == "relief_width_mm" ? "BendReliefWidth" : "BendReliefDepth");
            return FlangeCompatibility.UsesStyle(value) ? value : SheetLengthMm(sheet, value);
        }

        private static object SheetSetting(object source, string member)
        {
            object value = Property(source, member);
            if (value == null) throw new InvalidOperationException(member + " is null");
            return value;
        }

        // What Inventor says about a face that joins an existing sheet. Documented members only, from
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/<page>.htm:
        // FaceFeature_BendFeature (Nothing when there is no bend), FaceFeatureDefinition (Profile, Direction,
        // Operation, BendDefinition), BendDefinition (BendRadius, BendOptions, IsUnfoldMethodOverridden,
        // UnfoldMethod, Edges), BendOptions (BendReliefShape, BendReliefWidth, BendReliefDepth),
        // UnfoldMethod (UnfoldMethodType, kFactor), and SheetMetalComponentDefinition (Thickness,
        // UnfoldMethod, ActiveSheetMetalStyle).
        private JObj JoinedFaceValues(PartFeature feature, string id)
        {
            ExportContext aside = new ExportContext(id + "_sketch");
            JObj record = null;
            Func<FaceFeatureDefinition> face = delegate { return (FaceFeatureDefinition)((FaceFeature)feature).Definition; };
            Func<BendDefinition> bend = delegate { return (BendDefinition)face().BendDefinition; };
            Func<SheetMetalComponentDefinition> sheet = delegate { return (SheetMetalComponentDefinition)feature.Parent; };
            JObj values = ModelBuilder.JoinedFaceSourceValues(delegate(string field) {
                switch (field)
                {
                    case "operation": return EnumName(face().Operation, "PartFeatureOperationEnum");
                    case "profiles":
                        return _state.Aside<object>(aside, delegate {
                            SketchBuilder sb; PlanarSketch sk;
                            return ModelBuilder.Profiles(ReadProfile(face().Profile, out sb, out sk));
                        });
                    case "sketch":
                        SketchBuilder read = _state.Aside<SketchBuilder>(aside, delegate {
                            return SketchFor((PlanarSketch)face().Profile.Parent); });
                        SketchBuilder exported;
                        // An earlier feature may have put the very same record in the timeline.
                        if (_ctx.SketchesByName.TryGetValue(read.Name, out exported) && read.SameRecord(exported))
                        {
                            read.ReferTo(exported);
                            return exported.Id;
                        }
                        record = read.Build();
                        return read.Id;
                    case "sketch_record": return record;
                    case "thickness_mm": return Units.CmToMm(ParameterValue(sheet().Thickness));
                    case "flip":
                        // As ReadSheetFace has it.
                        string direction = Direction(face().Direction);
                        if (direction == "symmetric") throw new InvalidOperationException("the face is symmetric about its sketch");
                        return (direction == "negative") != InventorNormalFlipped((PlanarSketch)face().Profile.Parent);
                    case "bend": return ((FaceFeature)feature).BendFeature;
                    case "bend.feature": return ((FaceFeature)feature).BendFeature.Name;
                    case "bend.radius_mm": return SheetLengthMm(sheet(), bend().BendRadius);
                    case "bend.k_factor":
                        object unfold = bend().IsUnfoldMethodOverridden
                            ? (object)bend().UnfoldMethod : SheetSetting(sheet(), "UnfoldMethod");
                        return ModelBuilder.LinearKFactor(
                            EnumName(SheetSetting(unfold, "UnfoldMethodType"), "UnfoldMethodTypeEnum"),
                            delegate { return SheetSetting(unfold, "kFactor"); });
                    case "bend.relief_shape":
                    case "bend.relief_width_mm":
                    case "bend.relief_depth_mm":
                        return ReliefSetting(sheet(), bend().BendOptions, field.Substring("bend.".Length));
                    case "style.relief_shape":
                    case "style.relief_width_mm":
                    case "style.relief_depth_mm":
                        return ReliefSetting(sheet(), sheet().ActiveSheetMetalStyle, field.Substring("style.".Length));
                    default: throw new InvalidOperationException("unknown source field " + field);
                }
            });
            // The timeline's own copy of a sketch has these among the warnings already.
            if (record != null)
                foreach (string warning in aside.Warnings) ((JArr)values.Get("unread")).Add("sketch_record: " + warning);
            return values;
        }

        private JObj RefusedFeature(PartFeature feature, string name, bool suppressed, string type, string reason)
        {
            if (ModelBuilder.KeepsJoinedFaceValues(type, _hasBody))
            {
                string id = _ctx.NextId();
                return ModelBuilder.Unsupported(id, name, suppressed, type, reason)
                    .Add("source_values", JoinedFaceValues(feature, id));
            }
            if (type == "CutFeature" || type == "RefoldFeature" || type == "UnfoldFeature")
            {
                JObj source = ModelBuilder.SheetSourceValues(type != "CutFeature", delegate(string key) {
                    if (key == "bends")
                    {
                        // UnfoldFeature_Bends.htm, RefoldFeature_Bends.htm: the bends this feature unfolded or refolded.
                        object bends = null;
                        return FoldBendValues.Values(
                            delegate { bends = SourceField(feature, "Bends"); return CountOf(bends); },
                            delegate(int i) { return BendName(Indexed(bends, i)); },
                            delegate(int i) { return FoldBendReader.Source((Bend)Indexed(bends, i)); }, _foldBends);
                    }
                    if (key == "stationary_face")
                    {
                        Point point = (Point)SourceField(feature, "StationaryFace.PointOnFace");
                        return Units.Point3Mm(point.X, point.Y, point.Z);
                    }
                    object cut = SourceField(feature, "Definition");
                    if (key == "profile_sketch_name") return SourceField(cut, "Profile.Parent.Name");
                    if (key == "profile_sketch")
                    {
                        SketchBuilder sketch = SketchFor((PlanarSketch)SourceField(cut, "Profile.Parent"));
                        return sketch.Id;
                    }
                    if (key == "profiles")
                    {
                        // CutDefinition_Profile.htm: the cut's own profile. Read and written as for an extrusion.
                        // Profile_Item.htm, ProfilePath_AddsMaterial.htm. That it holds only the chosen regions, as an
                        // extrusion's does, has not been tried in Inventor.
                        // Read aside: it can turn or add a spline of the sketch that profile_sketch put in the export.
                        return _state.SourceProfiles(delegate(out SketchBuilder read) {
                            PlanarSketch planar;
                            return ReadProfile((Profile)SourceField(cut, "Profile"), out read, out planar);
                        });
                    }
                    // Profile_Parent.htm; the helper reads PlanarSketch_PlanarEntityGeometry.htm, Plane_Normal.htm,
                    // and PlanarSketch_SketchToModelSpace.htm.
                    if (key == "normal_flipped") return InventorNormalFlipped((PlanarSketch)SourceField(cut, "Profile.Parent"));
                    if (key == "extent_kind") return EnumName(SourceField(cut, "ExtentType"), "PartFeatureExtentEnum");
                    if (key == "distance_mm") return Units.CmToMm(ParameterValue(SourceField(cut, "Extent.Distance")));
                    if (key == "direction") return EnumName(SourceField(cut, "Extent.Direction"), "PartFeatureExtentDirectionEnum");
                    if (key == "across_bends") return (bool)SourceField(cut, "CutAcrossBends");
                    throw new InvalidOperationException("unknown source field " + key);
                });
                return ModelBuilder.Unsupported(_ctx.NextId(), name, suppressed, type, reason).Add("source_values", source);
            }
            if (type == "MirrorFeature")
            {
                JObj source = MirrorValues(feature);
                return ModelBuilder.Unsupported(_ctx.NextId(), name, suppressed, type, reason).Add("source_values", source);
            }
            if (type == "LoftFeature")
            {
                // The section and rail sketches take their ids first, then this entry. The values add nothing.
                LoftSourceValues.ExportSketches(feature,
                    delegate(object section) { SketchBuilder sb; ReadSelectedProfile(section as Profile, out sb); },
                    delegate(object rail) {
                        // Only the sketch is wanted here; a rail given as a profile lists its curves one level down.
                        Profile profile = rail as Profile;
                        ReadLoftPath(profile != null && profile.Count == 1 ? (object)profile[1] : rail, "source rail");
                    });
                JObj loft = LoftValues(feature, suppressed);
                return ModelBuilder.Unsupported(_ctx.NextId(), name, suppressed, type, reason).Add("source_values", loft);
            }
            if (type != "FlangeFeature" && type != "ContourFlangeFeature")
                return ModelBuilder.Unsupported(_ctx.NextId(), name, suppressed, type, reason);
            SourceValues values = new SourceValues();
            object definition = null;
            values.Read("definition", delegate {
                definition = Property(feature, "Definition");
                if (definition == null) throw new InvalidOperationException("Definition is null");
                return "read";
            });
            Action<string, string, string> field = delegate(string key, string path, string unit) {
                values.Read(key, delegate {
                    object value = SourceField(definition, path);
                    if (unit == "mm") return (object)Units.CmToMm(value is IConvertible ? Convert.ToDouble(value) : ParameterValue(value));
                    if (unit == "deg") return (object)(ParameterValue(value) * 180 / Math.PI);
                    if (unit != "name") return value;
                    string enumType = path == "Operation" ? "PartFeatureOperationEnum"
                        : path == "ExtentDirection" ? "PartFeatureExtentDirectionEnum"
                        : path == "BendPosition" ? "BendPositionEnum"
                        : path.EndsWith("HeightDatumType") ? "HeightDatumTypeEnum"
                        : path.EndsWith("CornerReliefShape") ? "CornerReliefShapeEnum"
                        : "BendReliefShapeEnum";
                    return EnumName(value, enumType);
                });
            };
            // Beside a setting that only says "default": the active sheet-metal style's own value.
            Action<string, string, string> resolved = delegate(string key, string path, string enumType) {
                FlangeCompatibility.ReadStyleDefault(values, key, definition, path,
                    delegate { return feature.Parent; },
                    enumType == null ? (Func<object, string>)null : delegate(object value) { return EnumName(value, enumType); },
                    delegate(string expression, string unit) {
                        return ((SheetMetalComponentDefinition)feature.Parent).Parameters.GetValueFromExpression(expression, unit);
                    });
            };
            field("bend_radius", "BendRadius", "mm");
            field("auto_miter", "ApplyAutoMitering", "");
            field("miter_gap", "MiterGap", "mm");
            field("corner_relief_shape", "CornerOptions.CornerReliefShape", "name");
            resolved("corner_relief_shape", "CornerOptions.CornerReliefShape", "CornerReliefShapeEnum");
            field("corner_relief_size", "CornerOptions.CornerReliefSize", "mm");
            resolved("corner_relief_size", "CornerOptions.CornerReliefSize", null);
            field("bend_relief_shape", "BendOptions.BendReliefShape", "name");
            resolved("bend_relief_shape", "BendOptions.BendReliefShape", "BendReliefShapeEnum");
            field("relief_width", "BendOptions.BendReliefWidth", "mm");
            resolved("relief_width", "BendOptions.BendReliefWidth", null);
            field("relief_depth", "BendOptions.BendReliefDepth", "mm");
            resolved("relief_depth", "BendOptions.BendReliefDepth", null);
            // https://help.autodesk.com/cloudhelp/2018/ENU/Inventor-API/files/BendOptions_MinimumRemnant.htm
            field("relief_remnant", "BendOptions.MinimumRemnant", "mm");
            resolved("relief_remnant", "BendOptions.MinimumRemnant", null);
            values.Read("thickness", delegate { return Units.CmToMm(ParameterValue(Property(feature.Parent, "Thickness"))); });
            values.Read("k_factor", delegate {
                object unfold = type == "ContourFlangeFeature" && ((ContourFlangeFeature)feature).Definition.IsUnfoldMethodOverridden
                    ? (object)((ContourFlangeFeature)feature).Definition.UnfoldMethod : Property(feature.Parent, "UnfoldMethod");
                if (EnumName(Property(unfold, "UnfoldMethodType"), "UnfoldMethodTypeEnum") != "kLinearUnfoldMethod")
                    throw new InvalidOperationException("UnfoldMethod is not linear");
                return Convert.ToDouble(Property(unfold, "kFactor"));
            });
            if (type == "FlangeFeature")
            {
                field("height_mm", "HeightExtent.Distance", "mm");
                field("angle_deg", "FlangeAngle", "deg");
                values.Read("position", delegate { return ((FlangeFeature)feature).Definition.BendPosition.ToString(); });
                values.Read("height_from", delegate { return ((DistanceHeightExtent)((FlangeFeature)feature).Definition.HeightExtent).HeightDatumType.ToString(); });
                values.Read("flip", delegate { return FlangeCompatibility.FlipFromDirection(Convert.ToInt64(SourceField(definition, "HeightExtent.FlangeDirection"))); });
            }
            else
            {
                field("distance_mm", "DefaultWidthExtent.Distance", "mm");
                field("width_direction", "ExtentDirection", "name");
                values.Read("normal_flipped", delegate { return InventorNormalFlipped(ContourSketch(SourceField(definition, "Path"))); });
                JObj path = null;
                values.Read("path", delegate { return path = ReadLoftPath(SourceField(definition, "Path"), "source contour path"); });
                values.Read("thickness_side", delegate {
                    if (path == null) throw new InvalidOperationException("the path is unread");
                    return ContourThicknessSide(feature, path);
                });
                values.Read("relief", delegate {
                    return ContourRelief(((ContourFlangeFeature)feature).Definition, (SheetMetalComponentDefinition)feature.Parent, true);
                });
                values.Read("width_extent", delegate {
                    ContourFlangeDefinition contour = ((ContourFlangeFeature)feature).Definition;
                    return ContourWidthExtent(new SourceValues(), delegate { return contour.DefaultWidthExtentType; },
                        delegate { return contour.DefaultWidthExtent; }, contour);
                });
            }
            // Never move the end of part for these values: it belongs to the person's open part.
            if (type == "FlangeFeature")
                values.Read("edges", delegate {
                    if (_flangeEdges == null) throw new InvalidOperationException("the flange was refused before its edges were read");
                    return _flangeEdges;
                });
            else
                values.Read("edges", delegate {
                    object edges = ((ContourFlangeFeature)feature).Definition.Edges;
                    if (edges == null) throw new InvalidOperationException("Edges is null, and the end of part isn't moved to look before the feature");
                    return ContourFlangeCompatibility.Each(CountOf(edges), delegate(int i) { return EdgeValues((Edge)Indexed(edges, i)); });
                });
            if (type == "ContourFlangeFeature")
                values.Read("edge_width_extents", delegate {
                    ContourFlangeDefinition contour = ((ContourFlangeFeature)feature).Definition;
                    object edges = contour.Edges;
                    if (edges == null) throw new InvalidOperationException("Edges is null, and the end of part isn't moved to look before the feature");
                    return ContourFlangeCompatibility.Each(CountOf(edges), delegate(int i) { return EdgeWidthExtent(contour, (Edge)Indexed(edges, i)); });
                });
            // Reading the values can export a sketch they refer to, so this entry takes its id last.
            return ModelBuilder.Unsupported(_ctx.NextId(), name, suppressed, type, reason).Add("source_values", values.Build());
        }

        // One attachment edge's width extent, in the same form as the whole feature's.
        // https://help.autodesk.com/cloudhelp/2022/ENU/Inventor-API/files/ContourFlangeDefinition_GetWidthExtentType.htm
        // https://help.autodesk.com/cloudhelp/2022/ENU/Inventor-API/files/ContourFlangeDefinition_GetWidthExtent.htm
        private static JObj EdgeWidthExtent(ContourFlangeDefinition contour, Edge edge)
        {
            SourceValues values = new SourceValues();
            values.Read("override", delegate {
                bool hasOverride;
                contour.GetWidthExtentType(edge, out hasOverride);
                return hasOverride;
            });
            return ContourWidthExtent(values, delegate {
                bool hasOverride;
                return contour.GetWidthExtentType(edge, out hasOverride);
            }, delegate { return contour.GetWidthExtent(edge); }, null);
        }

        private static JObj ContourWidthExtent(SourceValues values, Func<object> kind, Func<object> extent, object definition)
        {
            return ContourFlangeCompatibility.WidthExtent(values, delegate { return EnumName(kind(), "PartFeatureExtentEnum"); },
                extent, definition, delegate(object value) { return EnumName(value, "PartFeatureExtentDirectionEnum"); }, ExtentEntity);
        }

        // What an extent is measured from: a vertex, a work point, a flat face, or a work plane.
        // https://help.autodesk.com/cloudhelp/2022/ENU/Inventor-API/files/ContourFlangeDefinition_SetWidthOffsetWidthExtent.htm
        private static object ExtentEntity(object source)
        {
            Vertex vertex = source as Vertex;
            WorkPoint workPoint = source as WorkPoint;
            Point point = vertex != null ? vertex.Point : workPoint != null ? workPoint.Point : null;
            if (point != null) return new JObj().Add("kind", "point").Add("point", Units.Point3Mm(point.X, point.Y, point.Z));
            Face face = source as Face;
            WorkPlane workPlane = source as WorkPlane;
            Plane plane = face != null ? face.Geometry as Plane : workPlane != null ? workPlane.Plane : null;
            if (plane == null) throw new InvalidOperationException("the entity is not a readable vertex, work point, flat face, or work plane");
            return new JObj().Add("kind", "plane")
                .Add("point", Units.Point3Mm(plane.RootPoint.X, plane.RootPoint.Y, plane.RootPoint.Z))
                .Add("normal", Units.Vector3(plane.Normal.X, plane.Normal.Y, plane.Normal.Z));
        }

        // Measured from the feature's faces; ContourFlangeCompatibility.ThicknessSide says why and what the names mean.
        // https://help.autodesk.com/cloudhelp/2022/ENU/Inventor-API/files/ContourFlangeFeature_Faces.htm
        private string ContourThicknessSide(PartFeature f, JObj path)
        {
            SketchBuilder sketch = null;
            foreach (SketchBuilder candidate in _ctx.SketchesByName.Values)
                if (candidate.Id == (string)path.Get("sketch")) sketch = candidate;
            if (sketch == null) throw new InvalidOperationException("the path's sketch is unread");
            List<JObj> curves = new List<JObj>();
            foreach (string id in (JArr)path.Get("curves"))
            {
                JObj curve = sketch.LineOrArc(id);
                if (curve == null) throw new InvalidOperationException("path curve " + id + " is not a line or arc");
                curves.Add(curve);
            }
            List<double[][]> planes = new List<double[][]>(), cylinders = new List<double[][]>();
            foreach (Face face in f.Faces)
            {
                object geometry = face.Geometry;
                Plane plane = geometry as Plane;
                Cylinder cylinder = geometry as Cylinder;
                if (plane != null) planes.Add(new[] { Coordinates(plane.RootPoint), Coordinates(plane.Normal) });
                else if (cylinder != null) cylinders.Add(new[] { Coordinates(cylinder.BasePoint),
                    Coordinates(cylinder.AxisVector), new[] { cylinder.Radius } });
            }
            double thickness = Units.CmToMm(ParameterValue(Property(f.Parent, "Thickness")));
            return ContourFlangeCompatibility.ThicknessSide(sketch.Plane, curves, thickness, planes, cylinders);
        }

        // The relief that applies: the sheet style's value wherever the flange says "default".
        private JObj ContourRelief(ContourFlangeDefinition d, SheetMetalComponentDefinition sheet, bool needsUnit)
        {
            object bend = d.BendOptions;
            if (bend == null) throw new UnsupportedException("ContourFlange_relief: BendOptions is null");
            object style = sheet.ActiveSheetMetalStyle;
            if (style == null) throw new UnsupportedException("ContourFlange_style: ActiveSheetMetalStyle is null");
            return FlangeCompatibility.ResolveRelief(
                EnumName(Property(bend, "BendReliefShape"), "BendReliefShapeEnum"),
                delegate(string field) { return Property(bend, field); },
                delegate(string field) { return Property(style, field); },
                delegate(object value) {
                    string expression = value as string;
                    if (expression == null) return value is IConvertible ? Convert.ToDouble(value) : ParameterValue(value);
                    return FlangeCompatibility.ReliefExpressionCm(expression, needsUnit,
                        delegate(string text, string unit) { return sheet.Parameters.GetValueFromExpression(text, unit); });
                });
        }

        // Members as documented in the Inventor API reference, https://help.autodesk.com/cloudhelp/2025/ENU/Inventor-API/files/:
        //   MirrorFeatureDefinition.htm: MirrorPlaneEntity (a planar face or a work plane), ParentFeatures, ComputeType
        //   PatternComputeTypeEnum.htm, WorkPlane_Plane.htm, Plane.htm (RootPoint, Normal)
        // MirrorFeatureDefinition came with Inventor 2017. FeatureInput also looks on the feature itself, as ReadMirror
        // does for Inventor 2016.
        private JObj MirrorValues(PartFeature feature)
        {
            return ModelBuilder.MirrorSourceValues(delegate(string field) {
                if (field == "compute_type")
                    return EnumName(EdgeCompatibility.FeatureInput(feature, "ComputeType"), "PatternComputeTypeEnum");
                if (field == "count") return CountOf(EdgeCompatibility.FeatureInput(feature, "ParentFeatures"));
                if (field != "origin" && field != "normal") throw new InvalidOperationException("unknown source field " + field);
                object entity = EdgeCompatibility.FeatureInput(feature, "MirrorPlaneEntity");
                Face face = entity as Face;
                // Not WorkPlaneGeometry: it gives up on the whole plane when one half can't be read.
                Plane plane = (entity is WorkPlane ? Property(entity, "Plane") : face == null ? null : face.Geometry) as Plane;
                if (plane == null) throw new InvalidOperationException("expected a work plane or planar face");
                return field == "origin" ? Coordinates(plane.RootPoint) : Coordinates(plane.Normal);
            }, delegate(int index, string field) {
                object parent = Indexed(EdgeCompatibility.FeatureInput(feature, "ParentFeatures"), index);
                if (field == "name") return Convert.ToString(Property(parent, "Name"));
                if (field != "type") throw new InvalidOperationException("unknown source field " + field);
                return parent is SurfaceBody ? "SurfaceBody"
                    : TypeName((ObjectTypeEnum)Enum.ToObject(typeof(ObjectTypeEnum), Property(parent, "Type")));
            }, _timeline);
        }

        private JObj ReadContourFlange(PartFeature f, string name, bool suppressed)
        {
            try { return ReadContourFlangeChecked(f, name, suppressed); }
            catch (UnsupportedException) { throw; }
            catch (Exception ex) { throw new UnsupportedException("ContourFlange_read: " + ex.Message); }
        }

        // The name of the first unsuppressed feature before this one, or null when there is none.
        private string ActiveFeatureBefore(PartFeature feature)
        {
            for (int i = 1; i <= _partDefinition.Features.Count; i++)
            {
                PartFeature other = _partDefinition.Features[i];
                if (other.Name == feature.Name) return null;
                if (!other.Suppressed) return other.Name;
            }
            throw new UnsupportedException("ContourFlange_order: the feature is not in the part's feature list");
        }

        private JObj ReadContourFlangeChecked(PartFeature f, string name, bool suppressed)
        {
            ContourFlangeDefinition d = ((ContourFlangeFeature)f).Definition;
            if (d == null) throw new UnsupportedException("ContourFlange_definition: null");
            // The feature list answers this without moving the end of part.
            // With no active feature before it, there is no earlier body and no edge to attach to.
            string earlier = ActiveFeatureBefore(f);
            int attachmentCount = d.Edges == null ? 0 : d.Edges.Count;
            if (earlier != null && attachmentCount == 0)
                throw new UnsupportedException("ContourFlange_attached: " + earlier
                    + " comes before it, so it may be attached to that body; Inventor lists no attachment edges");
            if (attachmentCount != 0)
                throw new UnsupportedException(d.ApplyAutoMitering
                    ? "ContourFlange_auto_miter_edges: auto-mitering across attachment edges"
                    : "ContourFlange_attached: edge-attached contour flange");
            if (_hasBody || (d.Operation != PartFeatureOperationEnum.kNewBodyOperation &&
                d.Operation != PartFeatureOperationEnum.kJoinOperation))
                throw new UnsupportedException("ContourFlange_operation: only standalone sheet bodies are supported");
            if (d.DefaultWidthExtentType != PartFeatureExtentEnum.kDistanceExtent)
                throw new UnsupportedException("ContourFlange_extent: no exact equivalent for " + d.DefaultWidthExtentType);
            DistanceExtent extent = (DistanceExtent)d.DefaultWidthExtent;
            if (extent == null) throw new UnsupportedException("ContourFlange_extent: DefaultWidthExtent is null");
            if (extent.Distance == null) throw new UnsupportedException("ContourFlange_distance: Distance is null");
            string direction = Direction(d.ExtentDirection);
            if (extent.Direction != d.ExtentDirection)
                throw new UnsupportedException("ContourFlange_direction: conflicting width directions");
            SketchBuilder sb = null;
            PlanarSketch sk = null;
            JArr curves = new JArr();
            if (d.Path == null) throw new UnsupportedException("ContourFlange_path: Path is null");
            for (int i = 1; i <= d.Path.Count; i++)
            {
                if (d.Path[i] == null) throw new UnsupportedException("ContourFlange_path: Path item " + i + " is null");
                SketchEntity e = d.Path[i].SketchEntity as SketchEntity;
                if (e == null) throw new UnsupportedException("ContourFlange_path: Path item " + i + " has no sketch entity");
                if (!(e is SketchLine) && !(e is SketchArc))
                    throw new UnsupportedException("ContourFlange_path: only planar sketch lines and arcs");
                PlanarSketch plane = e.Parent as PlanarSketch;
                if (plane == null || (sk != null && plane.Name != sk.Name))
                    throw new UnsupportedException("ContourFlange_path: one planar sketch required");
                sk = plane;
                sb = SketchFor(sk);
                string curve = sb.Find(KeyOf(e));
                if (curve == null) throw new UnsupportedException("ContourFlange_path: unreadable curve");
                curves.Add(curve);
            }
            if (sb == null) throw new UnsupportedException("ContourFlange_path: empty path");
            SheetMetalComponentDefinition sheet = (SheetMetalComponentDefinition)f.Parent;
            object unfold = d.IsUnfoldMethodOverridden ? (object)d.UnfoldMethod : Property(sheet, "UnfoldMethod");
            if (unfold == null) throw new UnsupportedException("ContourFlange_unfold: UnfoldMethod is null");
            if (EnumName(Property(unfold, "UnfoldMethodType"), "UnfoldMethodTypeEnum") != "kLinearUnfoldMethod")
                throw new UnsupportedException("ContourFlange_unfold: linear K-factor required");
            JObj rule = ContourRelief(d, sheet, false);
            rule.Add("thickness", Units.CmToMm(ParameterValue(Property(sheet, "Thickness"))))
                .Add("bend_radius", Units.CmToMm(ParameterValue(d.BendRadius)))
                .Add("k_factor", Convert.ToDouble(Property(unfold, "kFactor")))
                .Add("unfold_method", "k_factor");
            JObj item = new JObj().Add("id", _ctx.NextId()).Add("name", name)
                .Add("kind", "sheet_contour").Add("suppressed", suppressed)
                .Add("sketch", sb.Id).Add("curves", curves).Add("rule", rule)
                .Add("distance_mm", Units.CmToMm(ParameterValue(extent.Distance)))
                .Add("symmetric", direction == "symmetric")
                .Add("reverse", (direction == "negative") != InventorNormalFlipped(sk));
            // An observation beside the replay: the emitter and the script don't use it.
            SourceValues observed = SourceValues.OnReplayedFeature();
            observed.Read("thickness_side", delegate { return ContourThicknessSide(f, item); });
            item.Add("source_values", observed.Build());
            if (!suppressed) _hasBody = true;
            return item;
        }

        private JObj ReadFlangeCore(PartFeature f, string name, bool suppressed, bool contour)
        {
            object d = FlangeProperty(f, "Definition");
            if (contour)
                throw new UnsupportedException("contour flange attachment edges and material side are not mapped exactly");
            // PartFeatureExtent.Type is an ObjectTypeEnum, not the extent kind; the kind is
            // FlangeDefinition.HeightExtentType (PartFeatureExtentEnum). A distance flange
            // carries a DistanceHeightExtent: Distance, FlangeDirection, HeightDatumType.
            FlangeDefinition fd = (FlangeDefinition)d;
            string extentType = fd.HeightExtentType.ToString();
            try { ModelBuilder.FlangeRequireDistanceExtent(extentType); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
            DistanceHeightExtent extent = (DistanceHeightExtent)fd.HeightExtent;
            double height = Convert.ToDouble(extent.Distance.Value, System.Globalization.CultureInfo.InvariantCulture);
            bool flip;
            try { flip = FlangeCompatibility.FlipFromDirection((long)extent.FlangeDirection); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
            double radius = Convert.ToDouble(ReadFlangeField(d, "bend radius", "BendRadius.Value", "BendRadius"), System.Globalization.CultureInfo.InvariantCulture);
            JObj parameters;
            try
            {
                double angleRad = Convert.ToDouble(ReadFlangeField(d, "angle", "FlangeAngle.Value", "Angle.Value", "FlangeAngle", "Angle"), System.Globalization.CultureInfo.InvariantCulture);
                string datum = extent.HeightDatumType.ToString();
                parameters = ModelBuilder.FlangeDimensions(height, angleRad, radius);
                if (!contour)
                {
                    string position;
                    try { position = fd.BendPosition.ToString(); }
                    catch (Exception ex) { throw new UnsupportedException("flange bend position could not be read; not supported yet: " + ex.Message); }
                    parameters.Add("position", ModelBuilder.FlangePosition(position, angleRad));
                    parameters.Add("height_from", ModelBuilder.FlangeOption("height datum", datum));
                }
            }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
            // Relief width/depth and edge overrides cannot be silently inherited from the target rule.
            // Read the source settings before rejecting options without a proven equivalent.
            // BendOptions through the typed property, then its members late-bound on that object.
            object bendOptions = null;
            try { bendOptions = fd.BendOptions; } catch (Exception) { }
            object reliefSource = bendOptions ?? d;
            string reliefPrefix = bendOptions != null ? "" : "BendOptions.";
            string relief = EnumName(ReadFlangeField(reliefSource, "bend relief", reliefPrefix + "BendReliefShape", reliefPrefix + "ReliefShape", "BendReliefShape"), "BendReliefShapeEnum");
            SheetMetalComponentDefinition sheet = (SheetMetalComponentDefinition)f.Parent;
            JObj reliefRule;
            try
            {
                // Corner relief is irrelevant only when the selected edges cannot interact;
                // the clearance proof below also excludes adjacent corners.
                object style = null;
                reliefRule = FlangeCompatibility.ResolveRelief(relief,
                    delegate(string field) { return ReadFlangeField(reliefSource, field,
                        reliefPrefix + field, reliefPrefix + field.Replace("Bend", "")); },
                    delegate(string field) {
                        if (style == null) style = sheet.ActiveSheetMetalStyle;
                        object value = FlangeProperty(style, field);
                        return field == "BendReliefShape" ? (object)EnumName(value, "BendReliefShapeEnum") : value;
                    },
                    delegate(object value) {
                        string expression = value as string;
                        if (expression != null)
                            return Convert.ToDouble(sheet.Parameters.GetValueFromExpression(expression, "cm"), System.Globalization.CultureInfo.InvariantCulture);   // 2016 interop returns object
                        // Parameter.Value is already in Inventor database length units (cm).
                        if (value is IConvertible) return Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
                        return ParameterValue(value);
                    });
            }
            catch (Exception ex) { throw new UnsupportedException("flange relief: " + ex.Message); }
            object unfold = Property(sheet, "UnfoldMethod");
            if (EnumName(Property(unfold, "UnfoldMethodType"), "UnfoldMethodTypeEnum") != "kLinearUnfoldMethod")
                throw new UnsupportedException("flange requires a linear K-factor rule");
            reliefRule.Add("thickness", Units.CmToMm(ParameterValue(Property(sheet, "Thickness"))))
                .Add("bend_radius", Units.CmToMm(radius))
                .Add("k_factor", Convert.ToDouble(Property(unfold, "kFactor"), System.Globalization.CultureInfo.InvariantCulture))
                .Add("unfold_method", "k_factor");
            // The flange consumes its attachment edges, so they exist only with the end of
            // part rolled back to just before the flange. Typed first: the late-bound reads
            // fail on Inventor 2016 even though FlangeDefinition.Edges exists in its interop.
            List<double[]> flangeEnds = new List<double[]>();
            List<bool> partialWidths = new List<bool>();
            JArr points = EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(true); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                    object edges = null;
                    string typedEdges = null;
                    try { edges = fd.Edges; }
                    catch (Exception ex) { typedEdges = ex.GetType().Name + ": " + ex.Message; }
                    if (edges == null)
                    {
                        try { edges = ReadFlangeField(d, "edges", "Edges", "EdgeCollection", "FlangeEdges"); }
                        catch (UnsupportedException ex) { throw new UnsupportedException(ex.Message + "; typed FlangeDefinition.Edges before the flange: " + (typedEdges ?? "null")); }
                    }
                    int edgeCount = Convert.ToInt32(Property(edges, "Count"));
                    if (edgeCount == 0) throw new UnsupportedException("flange Edges is empty");
                    JArr found = new JArr();
                    JArr seen = new JArr();
                    List<double[]> ends = new List<double[]>();
                    for (int i = 1; i <= edgeCount; i++)
                    {
                        Edge edge = EdgeRead("Flange", "selected edge[" + i + "]", delegate { return (Edge)Indexed(edges, i); });
                        bool hasOverride;
                        string widthKind = fd.GetWidthExtentType(edge, out hasOverride).ToString();
                        try { partialWidths.Add(FlangeCompatibility.PartialWidth(widthKind)); }
                        catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
                        if (!(edge.Geometry is LineSegment)) throw new UnsupportedException("flange curved attachment edge");
                        LineSegment line = (LineSegment)edge.Geometry;
                        ends.Add(Coordinates(line.StartPoint));
                        ends.Add(Coordinates(line.EndPoint));
                        flangeEnds.Add(Coordinates(line.StartPoint));
                        flangeEnds.Add(Coordinates(line.EndPoint));
                        double[] point = PointOn(edge);
                        found.Add(Units.Point3Mm(point[0], point[1], point[2]));
                        seen.Add(EdgeValues(edge));
                    }
                    _flangeEdges = seen;
                    if (edgeCount > 1)
                    {
                        double reliefReach = 0;
                        foreach (string field in new[] { "relief_width", "relief_depth" })
                            if (reliefRule.Get(field) != null)
                                reliefReach += Convert.ToDouble(reliefRule.Get(field), System.Globalization.CultureInfo.InvariantCulture) / 10;
                        double reach = height + 2 * radius
                            + 2 * ParameterValue(Property(sheet, "Thickness")) + reliefReach;
                        bool meeting = false;
                        for (int a = 0; a < ends.Count; a += 2)
                            for (int b = a + 2; b < ends.Count; b += 2)
                                meeting |= FlangeCompatibility.Meet(ends[a], ends[a + 1], ends[b], ends[b + 1]);
                        if (meeting && partialWidths.Contains(true))
                            throw new UnsupportedException("flange partial width edges meeting at corners: not supported yet");
                        if (meeting)
                        {
                            try
                            {
                                JObj corner = FlangeCompatibility.ResolveCorner(
                                    delegate(string field) { return ReadFlangeField(d, field, field); },
                                    delegate(object value) { return ParameterValue(value); });
                                reliefRule.Add("gap", corner.Get("gap"));
                                parameters.Add("corner_relief_shape", corner.Get("corner_relief_shape"))
                                    .Add("corner_relief", corner.Get("corner_relief"));
                            }
                            catch (Exception ex) { throw new UnsupportedException("flange corner: " + ex.Message); }
                        }
                        try { FlangeCompatibility.RequireIndependentEdges(ends,
                            Convert.ToDouble(parameters.Get("angle"), System.Globalization.CultureInfo.InvariantCulture) * Math.PI / 180, reach, meeting); }
                        catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
                    }
                    return found;
                });
            if (partialWidths.Contains(true))
            {
                if (partialWidths.Contains(false))
                    throw new UnsupportedException("flange multiple edges with different width extents: not supported yet");
                if ((string)reliefRule.Get("bend_relief_shape") != "tear")
                    throw new UnsupportedException("flange partial width non-Tear bend relief: not supported yet");
                try
                {
                    double[] setbacks = EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(false); },
                        delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                            double[] shared = null;
                            for (int i = 0; i < flangeEnds.Count; i += 2)
                            {
                                double[] a = flangeEnds[i], b = flangeEnds[i + 1];
                                double length = Math.Sqrt(Math.Pow(b[0]-a[0],2) + Math.Pow(b[1]-a[1],2) + Math.Pow(b[2]-a[2],2));
                                double[] axis = new[] { (b[0]-a[0])/length, (b[1]-a[1])/length, (b[2]-a[2])/length };
                                List<double[]> spans = new List<double[]>();
                                foreach (Face face in f.Faces)
                                {
                                    Cylinder cylinder = face.Geometry as Cylinder;
                                    if (cylinder == null) continue;
                                    double dot = cylinder.AxisVector.X*axis[0] + cylinder.AxisVector.Y*axis[1] + cylinder.AxisVector.Z*axis[2];
                                    if (Math.Abs(Math.Abs(dot)-1) > 1e-8) continue;
                                    double bendThickness = ParameterValue(Property(sheet, "Thickness"));
                                    if (Math.Abs(cylinder.Radius - radius) > 1e-7
                                        && Math.Abs(cylinder.Radius - radius - bendThickness) > 1e-7)
                                        throw new InvalidOperationException("flange partial width unexpected bend radius: not supported yet");
                                    double[] origin = Coordinates(cylinder.BasePoint);
                                    double along = 0, distance2 = 0;
                                    for (int k = 0; k < 3; k++) along += (origin[k]-a[k])*axis[k];
                                    for (int k = 0; k < 3; k++) distance2 += Math.Pow(origin[k]-a[k]-along*axis[k],2);
                                    double thickness = ParameterValue(Property(sheet, "Thickness"));
                                    if (Math.Sqrt(distance2) > radius + thickness + 1e-7) continue;
                                    double lo = Double.PositiveInfinity, hi = Double.NegativeInfinity;
                                    foreach (Vertex vertex in face.Vertices)
                                    {
                                        double[] v = Coordinates(vertex.Point);
                                        double t = 0;
                                        for (int k = 0; k < 3; k++) t += (v[k]-a[k])*axis[k];
                                        lo = Math.Min(lo,t); hi = Math.Max(hi,t);
                                    }
                                    spans.Add(new[] { lo, hi });
                                }
                                double[] measured = FlangeCompatibility.MeasuredSetbacks(length, spans, null);
                                if (shared != null && (Math.Abs(shared[0]-measured[0]) > 1e-6 || Math.Abs(shared[1]-measured[1]) > 1e-6))
                                    throw new InvalidOperationException("flange multiple edges with different setbacks: not supported yet");
                                shared = measured;
                            }
                            return shared;
                        });
                    parameters.Add("start_setback", setbacks[0]).Add("end_setback", setbacks[1]);
                }
                catch (Exception ex) { throw new UnsupportedException(name + ": flange partial width: not supported yet; " + ex.Message); }
            }
            parameters.Add("type", "edge").Add("edges", points).Add("flip", flip)
                .Add("bend_relief_shape", reliefRule.Get("bend_relief_shape")).Add("name", name);
            return new JObj().Add("id", _ctx.NextId()).Add("name", name).Add("kind", "sheet_flange")
                .Add("suppressed", suppressed).Add("parameters", parameters).Add("relief_rule", reliefRule);
        }

        private JObj ReadSheetFold(PartFeature feature, string name, bool suppressed, bool refold)
        {
            // Read the feature while it is still in history. Rolling before it can
            // invalidate its Bends selection in Inventor 2016.
            Face stationary;
            List<Bend> selected = null;
            List<int> selectedIds = null;
            List<Bend> unfoldBends = new List<Bend>();
            try
            {
                if (refold)
                {
                    RefoldFeature fold = (RefoldFeature)feature;
                    stationary = fold.StationaryFace;
                    selected = SheetFoldCompatibility.ReadSelection<Bend>(
                        delegate { return fold.Bends.Count; },
                        delegate(int i) { return fold.Bends[i]; }, true);
                }
                else
                {
                    UnfoldFeature unfold = (UnfoldFeature)feature;
                    stationary = unfold.StationaryFace;
                    bool laterRefold = false, after = false;
                    foreach (PartFeature other in _partDefinition.Features)
                    {
                        if (other.Equals(feature)) after = true;
                        else if (after && other is RefoldFeature && !other.Suppressed) laterRefold = true;
                    }
                    SheetMetalComponentDefinition sheet = (SheetMetalComponentDefinition)feature.Parent;
                    selectedIds = SheetFoldCompatibility.ReadUnfold<Bend>(
                        delegate { return unfold.Bends.Count; },
                        delegate(int i) { Bend bend = unfold.Bends[i]; unfoldBends.Add(bend); return bend; },
                        delegate {
                            List<Bend> bends = new List<Bend>();
                            foreach (Bend bend in sheet.Bends) bends.Add(bend);
                            return bends;
                        }, laterRefold, delegate { feature.SetEndOfPart(false); },
                        delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); },
                        delegate {
                            _foldBends = FoldBendValues.See<Bend>(FoldBendReading.AfterFeature,
                                delegate { return unfold.Bends.Count; }, delegate(int i) { return unfold.Bends[i]; },
                                BendName, FoldBendReader.Source, null);
                        });
                }
            }
            catch (Exception ex)
            {
                throw new UnsupportedException(name + ": " + ex.Message);
            }
            Func<JObj> read = delegate {
                    if (stationary == null || stationary.SurfaceType != SurfaceTypeEnum.kPlaneSurface)
                        throw new UnsupportedException("unfold/refold requires a planar stationary face");
                    SurfaceBody body = stationary.SurfaceBody;
                    SheetMetalComponentDefinition sheet = (SheetMetalComponentDefinition)feature.Parent;
                    int count = 0;
                    bool complete = true;
                    int bendId = 0;
                    foreach (Bend bend in sheet.Bends)
                    {
                        bendId++;
                        if (bend.FrontFaces.Count == 0)
                            throw new UnsupportedException("unfold/refold cannot identify a bend body");
                        if (!bend.FrontFaces[1].SurfaceBody.Equals(body)) continue;
                        count++;
                        bool found = selectedIds != null && selectedIds.Contains(bendId);
                        if (selected != null)
                            foreach (Bend picked in selected)
                                if (picked.Equals(bend)) { found = true; break; }
                        if (!found) complete = false;
                    }
                    try { SheetFoldCompatibility.RequireAllBends(count, selectedIds == null ? selected.Count : selectedIds.Count, complete, refold); }
                    catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
                    Point point = stationary.PointOnFace;
                    return new JObj().Add("id", _ctx.NextId()).Add("name", name)
                        .Add("kind", refold ? "sheet_refold" : "sheet_unfold").Add("suppressed", suppressed)
                        .Add("all_bends", true).Add("body", body.Name)
                        .Add("fixed", new JArr(Units.CmToMm(point.X),
                            Units.CmToMm(point.Y), Units.CmToMm(point.Z)));
                };
            return EdgeCompatibility.WithRollback(delegate { feature.SetEndOfPart(true); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                    try { return read(); }
                    catch (Exception)
                    {
                        // The end of part is before the feature right now, so its bends stand as it finds them.
                        _foldBends = refold
                            ? FoldBendValues.See<Bend>(FoldBendReading.BeforeFeature, delegate { return selected.Count; },
                                delegate(int i) { return selected[i - 1]; }, BendName, FoldBendReader.Source, null)
                            : SeeBendsBeforeUnfold((SheetMetalComponentDefinition)feature.Parent, unfoldBends, selectedIds);
                        throw;
                    }
                });
        }

        private List<FoldBendReading> SeeBendsBeforeUnfold(SheetMetalComponentDefinition sheet, List<Bend> picked, List<int> ids)
        {
            List<Bend> part = new List<Bend>();
            try { foreach (Bend bend in sheet.Bends) part.Add(bend); }
            catch (Exception) { part.Clear(); } // then each selected bend answers for itself
            bool byPosition;
            return FoldBendValues.See<Bend>(FoldBendReading.BeforeFeature, delegate { return picked.Count; },
                delegate(int i) { return FoldBendValues.BendBefore<Bend>(picked[i - 1], ids[i - 1], part, out byPosition); },
                BendName, FoldBendReader.Source,
                delegate(int i) { FoldBendValues.BendBefore<Bend>(picked[i - 1], ids[i - 1], part, out byPosition); return byPosition; });
        }

        private JObj ReadHem(HemFeature feature, string name, bool suppressed)
        {
            HemDefinition definition = feature.Definition;
            try
            {
                if ((long)definition.HemType != 75265)
                    throw new UnsupportedException(HemCompatibility.Refusal(name, feature));
                HemCompatibility.RequireVerifiedPlacement(name);
                HemCompatibility.RequireFullEdge(definition.WidthExtentType.ToString());
                object single = definition.HemTypeDefinition;
                JObj parameters = HemCompatibility.Dimensions(
                    ParameterValue(EdgeCompatibility.Property(single, "Length")),
                    ParameterValue(EdgeCompatibility.Property(single, "Gap")),
                    ParameterValue(Property((SheetMetalComponentDefinition)feature.Parent, "Thickness")),
                    definition.IsOnEdgeSide);
                JArr points = EdgeCompatibility.WithRollback(delegate { feature.SetEndOfPart(true); },
                    delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                        EdgeCollection edges = definition.Edges;
                        if (edges.Count == 0) throw new UnsupportedException("hem Edges is empty");
                        JArr found = new JArr();
                        for (int i = 1; i <= edges.Count; i++)
                        {
                            Edge edge = (Edge)edges[i];
                            if (!(edge.Geometry is LineSegment)) throw new UnsupportedException("hem curved attachment edge");
                            double[] point = PointOn(edge);
                            found.Add(Units.Point3Mm(point[0], point[1], point[2]));
                        }
                        return found;
                    });
                parameters.Add("edges", points).Add("name", name);
                HemCompatibility.CorrectUprightFlange(
                    _timeline.Count == 0 ? null : _timeline[_timeline.Count - 1] as JObj,
                    parameters, Units.CmToMm(ParameterValue(Property(
                        (SheetMetalComponentDefinition)feature.Parent, "Thickness"))), suppressed);
                return new JObj().Add("id", _ctx.NextId()).Add("name", name).Add("kind", "sheet_hem")
                    .Add("suppressed", suppressed).Add("parameters", parameters);
            }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private static object Indexed(object source, int index)
        {
            return source.GetType().InvokeMember("Item", System.Reflection.BindingFlags.GetProperty,
                null, source, new object[] { index });
        }

        private static double[] Coordinates(Point p) { return new[] { p.X, p.Y, p.Z }; }
        private static double[] Coordinates(UnitVector v) { return new[] { v.X, v.Y, v.Z }; }

        private static T WorkGeometry<T>(object work, string kind, Action<T> validate,
            params string[] aliases) where T : class
        {
            string name = kind;
            try { name += " '" + Convert.ToString(Property(work, "Name")) + "'"; } catch (Exception) { }
            try { return WorkGeometryCompatibility.Resolve<T>(name, a => Property(work, a), validate, aliases); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private static Plane WorkPlaneGeometry(WorkPlane work)
        {
            return WorkGeometry<Plane>(work, "work plane", p => {
                WorkGeometryCompatibility.Vector(Coordinates(p.RootPoint), false);
                WorkGeometryCompatibility.Vector(Coordinates(p.Normal), true);
            }, "Plane", "Geometry");
        }

        private static Line WorkAxisGeometry(WorkAxis work)
        {
            return WorkGeometry<Line>(work, "work axis", l => {
                WorkGeometryCompatibility.Vector(Coordinates(l.RootPoint), false);
                WorkGeometryCompatibility.Vector(Coordinates(l.Direction), true);
            }, "Line", "Geometry");
        }

        private static Point WorkPointGeometry(WorkPoint work)
        {
            return WorkGeometry<Point>(work, "work point", p =>
                WorkGeometryCompatibility.Vector(Coordinates(p), false), "Point", "Geometry");
        }

        private static double[] PatternVector(object entity, out double[] origin)
        {
            WorkAxis workAxis = entity as WorkAxis;
            SketchLine sketchLine = entity as SketchLine;
            object geometry = workAxis != null ? (object)WorkAxisGeometry(workAxis) :
                sketchLine != null ? (object)sketchLine.Geometry3d : Property(entity, "Geometry");
            Line line = geometry as Line;
            LineSegment segment = geometry as LineSegment;
            UnitVector direction;
            Point point;
            if (line != null) { direction = line.Direction; point = line.RootPoint; }
            else if (segment != null)
            { direction = segment.Direction; point = segment.StartPoint; }
            else throw new UnsupportedException("pattern_curved_path: only straight edges and work axes are supported");
            origin = new double[] { point.X, point.Y, point.Z };
            return new double[] { direction.X, direction.Y, direction.Z };
        }

        private JObj ReadPattern(PartFeature feature, string name, bool suppressed, bool circular)
        {
            string compute = EnumName(EdgeCompatibility.FeatureInput(feature, "ComputeType"), "PatternComputeTypeEnum");
            PatternCompatibility.Compute(compute);
            object collection = EdgeCompatibility.FeatureInput(feature, "ParentFeatures");
            JArr parents = new JArr();
            bool? bodies = null;
            for (int i = 1; i <= Convert.ToInt32(Property(collection, "Count")); i++)
            {
                object parent = Indexed(collection, i);
                bool body = parent is SurfaceBody;
                if (!(parent is PartFeature) && !body)
                    throw new UnsupportedException("pattern_parent_type: only features and solid bodies are supported");
                if (bodies.HasValue && bodies.Value != body)
                    throw new UnsupportedException("pattern_mixed_parents: features and bodies cannot be mixed");
                bodies = body;
                parents.Add(Convert.ToString(Property(parent, "Name")));
            }
            object elements = EdgeCompatibility.FeatureInput(feature, "PatternElements");
            bool[] skipped = new bool[Convert.ToInt32(Property(elements, "Count"))];
            for (int i = 0; i < skipped.Length; i++)
                skipped[i] = Convert.ToBoolean(Property(Indexed(elements, i + 1), "Suppressed"));
            JObj parameters = new JObj().Add("join", !bodies.GetValueOrDefault());
            double[] origin;
            if (circular)
            {
                if (Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "MidPlanePattern")))
                    throw new UnsupportedException("pattern_midplane: circular centered placement is not mapped");
                double[] axis = PatternVector(EdgeCompatibility.FeatureInput(feature, "AxisEntity"), out origin);
                double count = ParameterValue(EdgeCompatibility.FeatureInput(feature, "Count"));
                if (count < 2 || count != Math.Truncate(count) || count > 10000)
                    throw new UnsupportedException("pattern_count: invalid circular count");
                double angle = Units.RadToDeg(ParameterValue(EdgeCompatibility.FeatureInput(feature, "Angle")));
                bool fit = Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "FitWithinAngle"));
                if (!fit)
                {
                    // A full turn has no duplicate endpoint in SolidCraft.
                    angle = Math.Abs(angle * count - 360) < 1e-8 ? 360 : angle * (count - 1);
                }
                if (angle <= 0 || angle > 360)
                    throw new UnsupportedException("pattern_angle: overlapping or invalid angular range");
                parameters.Add("axis", new JObj().Add("origin", Units.Point3Mm(origin[0], origin[1], origin[2]))
                    .Add("dir", Units.Vector3(axis[0], axis[1], axis[2])))
                    .Add("count", (int)count).Add("angle", angle)
                    .Add("reversed", !Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "NaturalAxisDirection")));
            }
            else
            {
                if (EnumName(EdgeCompatibility.FeatureInput(feature, "OrientationMethod"), "PatternOrientationEnum") != "kIdentical")
                    throw new UnsupportedException("pattern_orientation: only identical orientation is mapped");
                foreach (string axis in new string[] { "X", "Y" })
                {
                    var rectangular = (RectangularPatternFeature)feature;
                    // A one-direction pattern has no second-direction parameters: the
                    // YCount parameter is null, which is the same as a count of one.
                    Parameter countParameter = axis == "X" ? rectangular.XCount : rectangular.YCount;
                    if (countParameter == null)
                    {
                        if (axis == "Y") continue;
                        throw new UnsupportedException("pattern_count: XCount is not readable");
                    }
                    double count = ParameterValue(countParameter);
                    if (axis == "Y" && count == 1) continue;
                    ModelBuilder.RectangularPatternOptions(compute,
                        Convert.ToBoolean(PathCompatibility.Read(feature, "RectangularPatternFeature",
                            axis + "DirectionMidPlanePattern", axis + "MidPlanePattern")));
                    // Inventor 2016 spells it XDirectionSpacingType; later releases use XSpacingType.
                    string mode = EnumName(PathCompatibility.Read(feature, "RectangularPatternFeature",
                        axis + "DirectionSpacingType", axis + "SpacingType"), "PatternSpacingTypeEnum");
                    bool extent = ModelBuilder.RectangularPatternExtent(mode);
                    double[] vector = PatternVector(EdgeCompatibility.FeatureInput(feature, axis + "DirectionEntity"), out origin);
                    JObj d = ModelBuilder.PatternDirection(vector, count,
                        ParameterValue(EdgeCompatibility.FeatureInput(feature, axis + "Spacing")), extent,
                        Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "Natural" + axis + "Direction")));
                    string suffix = axis == "X" ? "1" : "2";
                    foreach (KeyValuePair<string, object> pair in d.Items)
                        parameters.Add(pair.Key + suffix, pair.Value);
                }
            }
            // Parent bounds enclose all selected seed geometry. Work in emitted millimetres.
            double[] seedMin = { double.PositiveInfinity, double.PositiveInfinity, double.PositiveInfinity };
            double[] seedMax = { double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity };
            try
            {
                for (int i = 1; i <= Convert.ToInt32(Property(collection, "Count")); i++)
                {
                    object box = Property(Indexed(collection, i), "RangeBox");
                    Point lo = (Point)Property(box, "MinPoint"), hi = (Point)Property(box, "MaxPoint");
                    double[] low = Coordinates(lo), high = Coordinates(hi);
                    for (int a = 0; a < 3; a++)
                    {
                        seedMin[a] = Math.Min(seedMin[a], Units.CmToMm(low[a]));
                        seedMax[a] = Math.Max(seedMax[a], Units.CmToMm(high[a]));
                    }
                }
            }
            catch (Exception ex) { throw new UnsupportedException("pattern_geometry: seed RangeBox unavailable: " + ex.Message); }
            PatternCompatibility.Separate(seedMin, seedMax, parameters, circular);
            JArr skip = ModelBuilder.PatternSkips(skipped,
                Convert.ToInt32(parameters.Get(circular ? "count" : "count1")),
                circular || parameters.Get("count2") == null ? 1 : Convert.ToInt32(parameters.Get("count2")));
            if (skip.Count > 0) parameters.Add("skip", skip);
            return ModelBuilder.Pattern(_ctx.NextId(), name, suppressed, circular,
                bodies.GetValueOrDefault(), parents, parameters);
        }

        private JObj ReadMirror(PartFeature feature, string name, bool suppressed)
        {
            // Inventor 2016 exposes MirrorPlaneEntity on MirrorFeature itself.
            object entity = EdgeCompatibility.FeatureInput(feature, "MirrorPlaneEntity");
            WorkPlane work = entity as WorkPlane;
            Face face = entity as Face;
            Plane plane = work != null ? WorkPlaneGeometry(work) : face == null ? null : face.Geometry as Plane;
            if (plane == null) throw new UnsupportedException("Mirror_plane: expected a work plane or planar face");
            JObj mapped = ModelBuilder.MirrorPlane(
                new[] { plane.RootPoint.X, plane.RootPoint.Y, plane.RootPoint.Z },
                new[] { plane.Normal.X, plane.Normal.Y, plane.Normal.Z });
            object collection = EdgeCompatibility.FeatureInput(feature, "ParentFeatures");
            var parents = new JArr();
            var parentTypes = new List<string>();
            bool? bodies = null;
            for (int i = 1; i <= Convert.ToInt32(Property(collection, "Count")); i++)
            {
                object parent = Indexed(collection, i);
                bool body = parent is SurfaceBody;
                if (!(parent is PartFeature) && !body)
                    throw new UnsupportedException("Mirror_parent_type: only features and solid bodies are supported");
                if (bodies.HasValue && bodies.Value != body)
                    throw new UnsupportedException("Mirror_mixed_parents: features and bodies cannot be mixed");
                bodies = body;
                parents.Add(Convert.ToString(Property(parent, "Name")));
                if (!body) ModelBuilder.MirrorExportedSource(Convert.ToString(Property(parent, "Name")), _timeline);
                if (!body) parentTypes.Add(parent is ExtrudeFeature ? "ExtrudeFeature" :
                    parent is RevolveFeature ? "RevolveFeature" : TypeName(((PartFeature)parent).Type));
            }
            if (parents.Count == 0) throw new UnsupportedException("Mirror_parents: empty source selection");
            if (!bodies.GetValueOrDefault())
            {
                try
                {
                    ModelBuilder.MirrorFeatureSources(
                        EnumName(EdgeCompatibility.FeatureInput(feature, "ComputeType"), "PatternComputeTypeEnum"), parentTypes);
                }
                catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
            }
            JObj result = new JObj().Add("id", _ctx.NextId()).Add("name", name).Add("suppressed", suppressed)
                .Add("kind", "mirror").Add(bodies.GetValueOrDefault() ? "bodies" : "features", parents)
                .Add("plane", mapped);
            if (bodies.GetValueOrDefault())
            {
                try
                {
                    bool remove = Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "RemoveOriginal"));
                    bool create = Convert.ToBoolean(EdgeCompatibility.FeatureInput(feature, "NewBodyOperation"));
                    result.Add("combine", ModelBuilder.MirrorBodyCombine(remove, create));
                }
                catch (InvalidOperationException ex) { throw new UnsupportedException("Mirror_body_options: " + ex.Message); }
            }
            return result;
        }

        private JObj ReadSheetFace(PartFeature f, string name, bool suppressed)
        {
            if (_hasBody) throw new UnsupportedException("sheet-metal face joining an existing body requires bend and junction translation");
            object definition = Property(f, "Definition");
            Profile profile = (Profile)Property(definition, "Profile");
            SketchBuilder sb; PlanarSketch sk;
            IList<Region> regions = ReadProfile(profile, out sb, out sk);
            string direction = Direction((PartFeatureExtentDirectionEnum)Property(definition, "Direction"));
            if (direction == "symmetric") throw new UnsupportedException("symmetric sheet-metal face thickness is not translated");
            SheetMetalComponentDefinition sheet = (SheetMetalComponentDefinition)sk.Parent;
            double thickness = ParameterValue(Property(sheet, "Thickness"));
            double radius = ParameterValue(Property(sheet, "BendRadius"));
            object unfold = Property(sheet, "UnfoldMethod");
            // Table and custom equations cannot be represented by one constant K-factor.
            string method = EnumName(Property(unfold, "UnfoldMethodType"), "UnfoldMethodTypeEnum");
            if (method != "kLinearUnfoldMethod") throw new UnsupportedException("sheet-metal unfold rule is not a linear K-factor: " + method);
            double k = Convert.ToDouble(Property(unfold, "kFactor"), System.Globalization.CultureInfo.InvariantCulture);
            if (!(thickness > 0) || radius < 0 || !(k >= 0 && k <= 1))
                throw new UnsupportedException("invalid sheet-metal thickness, bend radius, or K-factor");
            bool flip = (direction == "negative") != InventorNormalFlipped(sk);
            JObj item = new JObj().Add("id", _ctx.NextId()).Add("name", name).Add("kind", "sheet_face")
                .Add("suppressed", suppressed).Add("sketch", sb.Id).Add("profiles", ModelBuilder.Profiles(regions))
                .Add("thickness_mm", Units.CmToMm(thickness)).Add("bend_radius_mm", Units.CmToMm(radius))
                .Add("k_factor", k).Add("flip", flip);
            if (!suppressed) _hasBody = true;
            return item;
        }

        private JObj ReadThread(PartFeature f, string name, bool suppressed)
        {
            try
            {
                object info = ThreadChamferCompatibility.Read(name + ": ThreadFeature", f, "ThreadInfo", "ThreadInformation");
                string designation = Convert.ToString(ThreadChamferCompatibility.Read(name + ": ThreadFeature.ThreadInfo", info,
                    "ThreadDesignation", "Designation"), System.Globalization.CultureInfo.InvariantCulture);
                // Inventor ThreadFeature is cosmetic. A release exposing a modeled flag must
                // not silently have that flag discarded; modeled geometry needs a full profile.
                bool modeled = false;
                foreach (string flag in new[] { "Modeled", "IsModeled" })
                {
                    object value;
                    try { value = Property(f, flag); }
                    catch (Exception) { continue; }
                    if (!(value is bool)) throw new UnsupportedException(name + ": ThreadFeature." + flag + ": expected boolean");
                    modeled |= (bool)value;
                }
                object selected = ThreadChamferCompatibility.Read(name + ": ThreadFeature", f, "ThreadedFace", "ThreadedFaces");
                Face face = selected as Face;
                if (face == null)
                {
                    if (Convert.ToInt32(Property(selected, "Count")) != 1)
                        throw new UnsupportedException(name + ": ThreadFeature.ThreadedFaces: exactly one cylindrical face required");
                    face = Indexed(selected, 1) as Face;
                }
                if (face == null || !(face.Geometry is Cylinder))
                    throw new UnsupportedException(name + ": ThreadFeature.ThreadedFace: cylindrical face required");
                // Restrict to the sole replay body, whose identity is established by the
                // primitive readers. Multi-body source names are not replay identifiers.
                int solids = 0;
                foreach (SurfaceBody body in _partDefinition.SurfaceBodies) if (body.IsSolid) solids++;
                if (solids != 1) throw new UnsupportedException(name + ": ThreadFeature: unique replay body required");
                Point p = face.PointOnFace;
                JObj thread = ThreadChamferCompatibility.Thread(_ctx.NextId(), name, suppressed, designation,
                    modeled, "Body1", new[] { p.X, p.Y, p.Z });
                if (thread == null) _ctx.Warn(ThreadChamferCompatibility.CosmeticLoss(name, designation));
                return thread;
            }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private JObj ReadChamfer(PartFeature f, string name, bool suppressed)
        {
            // ChamferedEdges refers to input topology, which is consumed at the
            // end of the history. Materialize selectors before restoring it.
            return EdgeCompatibility.WithRollback(delegate {
                EdgeRead("Chamfer", "SetEndOfPart(true)", delegate { f.SetEndOfPart(true); return true; });
            }, delegate {
                EdgeRead("Chamfer", "SetEndOfPartToTopOrBottom(false)", delegate {
                    _partDefinition.SetEndOfPartToTopOrBottom(false); return true;
                });
            }, delegate { return ReadChamferInputs(f, name, suppressed); });
        }

        private JObj ReadChamferInputs(PartFeature f, string name, bool suppressed)
        {
            object definition = EdgeRead("Chamfer", "Definition", delegate { return Property(f, "Definition"); });
            EdgeRead("Chamfer", "corner setbacks", delegate {
                ThreadChamferCompatibility.CheckSetback(name, definition); return true; });
            var failures = new List<string>();
            string type = EdgeRead("Chamfer", "type fallback chain", delegate {
                return EdgeCompatibility.ChamferKind(f, definition, delegate(object value) {
                    return EdgeCompatibility.ChamferDefinitionKind(value.GetType().IsEnum
                        ? value.ToString() : EnumName(value, "ChamferDefinitionTypeEnum")); }, failures); });
            foreach (string failure in failures) _ctx.Warn(name + ": Chamfer_read: " + failure);
            failures.Clear();
            if (type == "kDistanceChamfer") type = "kEqualDistanceChamfer";
            bool two = type == "kTwoDistancesChamfer", angle = type == "kDistanceAndAngleChamfer";
            if (!two && !angle && type != "kEqualDistanceChamfer")
                throw new UnsupportedException("Chamfer_definition: " + type);
            // Use the real 2016 subtype interfaces: the base ChamferDefinition
            // dispatch does not expose these members.
            double distance;
            double? second = null;
            object reference = null;
            if (two)
            {
                var def = (TwoDistancesChamferDef)definition;
                distance = EdgeRead("Chamfer", "TwoDistancesChamferDef.DistanceOne", delegate { return ParameterValue(def.DistanceOne); });
                second = EdgeRead("Chamfer", "TwoDistancesChamferDef.DistanceTwo", delegate { return ParameterValue(def.DistanceTwo); });
                reference = EdgeRead("Chamfer", "TwoDistancesChamferDef.Face", delegate { return def.Face; });
            }
            else if (angle)
            {
                var def = (DistanceAndAngleChamferDef)definition;
                distance = EdgeRead("Chamfer", "DistanceAndAngleChamferDef.Distance", delegate { return ParameterValue(def.Distance); });
                second = EdgeRead("Chamfer", "DistanceAndAngleChamferDef.Angle", delegate { return ParameterValue(def.Angle); });
                reference = EdgeRead("Chamfer", "DistanceAndAngleChamferDef.Face", delegate { return def.Face; });
            }
            else
            {
                var def = (DistanceChamferDef)definition;
                distance = EdgeRead("Chamfer", "DistanceChamferDef.Distance", delegate { return ParameterValue(def.Distance); });
            }
            bool? flip = null;
            object edges = EdgeRead("Chamfer", "edge fallback chain", delegate {
                return EdgeCompatibility.SelectedEdges(f, definition, failures); });
            foreach (string failure in failures) _ctx.Warn(name + ": Chamfer_read: " + failure);
            var points = new List<double[]>();
            int count = EdgeRead("Chamfer", "Feature.ChamferedEdges.Count", delegate { return Convert.ToInt32(Property(edges, "Count")); });
            for (int i = 1; i <= count; i++)
            {
                Edge edge = (Edge)Indexed(edges, i);
                points.Add(EdgeRead("Chamfer", "Feature.ChamferedEdges.PointOnEdge", delegate { return PointOn(edge); }));
                if (reference != null)
                {
                    bool selectedFlip = EdgeRead("Chamfer", "reference face ordering", delegate {
                        object faces = Property(edge, "Faces");
                        if (Convert.ToInt32(Property(faces, "Count")) != 2)
                            throw new UnsupportedException("Chamfer_reference_face: edge must have two adjacent faces");
                        object first = Indexed(faces, 1), other = Indexed(faces, 2);
                        return EdgeCompatibility.ChamferReferenceFlip(reference, first, other,
                            delegate(object face) { return Property(face, "TransientKey"); }, ChamferFaceNormalZ);
                    });
                    if (flip.HasValue && flip.Value != selectedFlip)
                        throw new UnsupportedException("Chamfer_reference_face: mixed face ordering requires different flip values");
                    flip = selectedFlip;
                }
            }
            try { return ModelBuilder.Chamfer(_ctx.NextId(), name, suppressed, type, distance, points, second, flip); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private static double ChamferFaceNormalZ(object face)
        {
            Plane plane = Property(face, "Geometry") as Plane;
            if (plane == null) throw new UnsupportedException("Chamfer_reference_face: non-planar adjacent faces are not mapped exactly");
            return plane.Normal.Z * (Convert.ToBoolean(Property(face, "IsParamReversed")) ? -1 : 1);
        }

        private static T EdgeRead<T>(string feature, string path, Func<T> read)
        {
            try { return ModelBuilder.RequiredEdgeValue(feature, path, read); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private static JArr FacePoints(object collection)
        {
            JArr points = new JArr();
            foreach (Face face in (System.Collections.IEnumerable)collection)
            {
                Point p = face.PointOnFace;
                points.Add(Units.Point3Mm(p.X, p.Y, p.Z));
            }
            return points;
        }

        private JObj ReadCombine(PartFeature f, string name, bool suppressed)
        {
            // Candidate names are probed through both API layouts. Failure is named;
            // no missing operation or keep-tools flag receives a default.
            // The tools are used up by the feature, so the bodies are read before it.
            var tools = new List<string>();
            string target = EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(true); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                SurfaceBody baseBody = SolidFeatureCompatibility.RequiredInput(f, "BaseBody") as SurfaceBody;
                if (baseBody == null || !baseBody.IsSolid)
                    throw new UnsupportedException("CombineFeature.BaseBody: expected a solid body");
                object collection = SolidFeatureCompatibility.RequiredInput(f, "ToolBodies");
                for (int i = 1; i <= Convert.ToInt32(Property(collection, "Count")); i++)
                {
                    SurfaceBody body = Indexed(collection, i) as SurfaceBody;
                    if (body == null || !body.IsSolid)
                        throw new UnsupportedException("CombineFeature.ToolBodies: expected solid bodies");
                    tools.Add(body.Name);
                }
                return baseBody.Name;
            });
            string operation = Operation((PartFeatureOperationEnum)Convert.ToInt32(
                SolidFeatureCompatibility.RequiredInput(f, "Operation")));
            bool keep = Convert.ToBoolean(SolidFeatureCompatibility.RequiredInput(f, "KeepToolBodies"));
            try
            {
                JObj item = BodyChanges.Combine(_ctx.NextId(), name, suppressed, target, tools, operation, keep, Solids(f, false), _namedBodies);
                if (!keep && !suppressed) foreach (string tool in tools) _namedBodies.Remove(tool);
                return item;
            }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private JObj ReadMoveBodies(PartFeature f, string name, bool suppressed)
        {
            try { return LastOf(BodyChanges.Move(name, suppressed, Solids(f, true), Solids(f, false), _namedBodies, delegate { return _ctx.NextId(); })); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        // None of the feature's own inputs are needed: the solids before and after it show what it did.
        private JObj ReadFaceEdit(PartFeature f, string name, bool suppressed, string typeName)
        {
            SolidState before = Solids(f, true), after = Solids(f, false);
            if (typeName == "DeleteFaceFeature") return FaceChanges.Deleted(typeName, _ctx.NextId(), name, suppressed, before, after, _namedBodies);
            return LastOf(FaceChanges.Moved(typeName, typeName == "ReplaceFaceFeature", name, suppressed, before, after, _namedBodies,
                delegate { return _ctx.NextId(); }));
        }

        // A direct edit is any of these, or several of them at once. Each one is taken only when it explains every change.
        private JObj ReadDirectEdit(PartFeature f, string name, bool suppressed)
        {
            SolidState before = Solids(f, true), after = Solids(f, false);
            Func<string> nextId = delegate { return _ctx.NextId(); };
            var ways = new Func<JObj>[] {
                delegate { return LastOf(BodyChanges.Move(name, suppressed, before, after, _namedBodies, nextId)); },
                delegate { return BodyChanges.Scale(_ctx.NextId(), name, suppressed, before, after, _namedBodies); },
                delegate { return FaceChanges.Deleted("Delete", _ctx.NextId(), name, suppressed, before, after, _namedBodies); },
                delegate { return LastOf(FaceChanges.Moved("Move or size", false, name, suppressed, before, after, _namedBodies, nextId)); } };
            var reasons = new List<string>();
            foreach (Func<JObj> way in ways)
            {
                try { return way(); }
                catch (InvalidOperationException ex) { reasons.Add(ex.Message); }
            }
            throw new UnsupportedException("DirectEditFeature: " + String.Join("; ", reasons.ToArray()));
        }

        // One feature that takes several steps: all but the last go to the timeline here, the last one is returned.
        private JObj LastOf(List<JObj> steps)
        {
            for (int i = 0; i < steps.Count - 1; i++) _timeline.Add(steps[i]);
            return steps[steps.Count - 1];
        }

        // Every read is named, so a release that lacks a member refuses with that member's name
        // rather than a bare DISP_E_UNKNOWNNAME. Faces are read with the feature rolled back: the
        // removed faces are then faces of the body the shell was applied to.
        private JObj ReadShell(PartFeature f, string name, bool suppressed)
        {
            try
            {
                double thickness = 0;
                int direction = 0;
                JArr removed = null;
                var sets = new List<KeyValuePair<double, List<FaceRecord>>>();
                EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(true); },
                    delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                    object d = ShellStep("Definition", delegate { return Property(f, "Definition"); });
                    int count = ShellStep("Definition.FaceSetCount", delegate { return SolidFeatureCompatibility.ShellFaceSetCount(d); });
                    direction = ShellStep("Definition.Direction", delegate { return Convert.ToInt32(Property(d, "Direction")); });
                    thickness = ShellStep("Definition.Thickness", delegate { return ParameterValue(Property(d, "Thickness")); });
                    removed = ShellStep("Definition.InputFaces", delegate { return FacePoints(SolidFeatureCompatibility.ShellInputFaces(d)); });
                    for (int i = 1; i <= count; i++)
                    {
                        int index = i;
                        object set = ShellStep("Definition.FaceSetItem " + index, delegate {
                            return d.GetType().InvokeMember("FaceSetItem", System.Reflection.BindingFlags.GetProperty, null, d, new object[] { index }); });
                        double own = ShellStep("Definition.FaceSetItem.Thickness", delegate { return ParameterValue(Property(set, "Thickness")); });
                        object faces = ShellStep("Definition.FaceSetItem.Faces", delegate { return ShellSetFaces(set); });
                        sets.Add(new KeyValuePair<double, List<FaceRecord>>(own, FaceRecords((System.Collections.IEnumerable)faces)));
                    }
                    return true;
                });
                JObj shell = SolidFeatureCompatibility.Shell(_ctx.NextId(), name, suppressed, Units.CmToMm(thickness), direction, removed);
                if (sets.Count == 0) return shell;
                List<FaceRecord> finished = EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(false); },
                    delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate { return FaceRecords(f.Faces); });
                List<JObj> walls = SolidFeatureCompatibility.ShellWalls(name, suppressed, thickness, direction, sets, finished, _ctx.NextId);
                // The caller adds the last step; nothing is added before every wall is known.
                _timeline.Add(shell);
                for (int i = 0; i + 1 < walls.Count; i++) _timeline.Add(walls[i]);
                return walls[walls.Count - 1];
            }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private static object ShellSetFaces(object set)
        {
            try { return Property(set, "Faces"); }
            catch (Exception) { return Property(set, "InputFaces"); }
        }

        // The solids just before a step (its end of part mark above it), or just after it.
        private SolidState Solids(PartFeature f, bool before)
        {
            return EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(before); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                var state = new SolidState();
                foreach (SurfaceBody body in _partDefinition.SurfaceBodies)
                {
                    if (!body.IsSolid) continue;
                    state.Bodies.Add(body.Name);
                    state.Faces.AddRange(FaceRecords(body.Faces));
                    double volume = body.get_Volume(0.000001);
                    state.Volume += volume;
                    state.Volumes[body.Name] = volume;
                }
                return state;
            });
        }

        private JObj ReadFaceDraft(PartFeature f, string name, bool suppressed)
        {
            try { return FaceChanges.Draft(_ctx.NextId(), name, suppressed, Solids(f, true), Solids(f, false), _namedBodies); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private static T ShellStep<T>(string step, Func<T> read)
        {
            try { return read(); }
            catch (InvalidOperationException) { throw; }
            catch (Exception ex) { throw new InvalidOperationException("Shell: " + step + " could not be read: " + ex.Message, ex); }
        }

        // Inventor Thicken/Offset on solid faces. Member names are the 2016 read-back (DE-01 job):
        // Direction, Distance, Operation, InputFaces, AutomaticFaceChain, CreateVerticalSurfaces, AutomaticBlending.
        private JObj ReadThicken(PartFeature f, string name, bool suppressed)
        {
            // A surface is only known to be where the finished feature has it.
            FaceRecord finished = null;
            try { if (Convert.ToInt32(Property(f, "Operation")) == 20484) finished = SingleFace(f); }
            catch (Exception) { } // the offset is refused by it below
            JObj result = EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(true); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                try
                {
                    int direction = ShellStep("Direction", delegate { return Convert.ToInt32(Property(f, "Direction")); });
                    double distance = ShellStep("Distance", delegate { return ParameterValue(Property(f, "Distance")); });
                    int operation = ShellStep("Operation", delegate { return Convert.ToInt32(Property(f, "Operation")); });
                    bool chain = ShellStep("AutomaticFaceChain", delegate { return Convert.ToBoolean(Property(f, "AutomaticFaceChain")); });
                    bool vertical = ShellStep("CreateVerticalSurfaces", delegate { return Convert.ToBoolean(Property(f, "CreateVerticalSurfaces")); });
                    bool blending = ShellStep("AutomaticBlending", delegate { return Convert.ToBoolean(Property(f, "AutomaticBlending")); });
                    object inputFaces = ShellStep("InputFaces", delegate { return Property(f, "InputFaces"); });
                    JObj surface = ReadThickenSurface(f, name, suppressed, inputFaces, distance, direction, operation, chain, blending, finished);
                    if (surface != null) return surface;
                    if (operation == 20485)
                    {
                        // Only a single replayed extrusion has a proven body identity here.
                        // Name that producer explicitly instead of relying on kernel auto-naming.
                        JObj producer = null;
                        Face firstFace = InputFace(inputFaces, 1);
                        bool established = _namedBodies.Contains(firstFace.SurfaceBody.Name);
                        foreach (object item in established ? new JArr() : _timeline)
                        {
                            JObj row = item as JObj;
                            if (row == null || Object.Equals(row.Get("suppressed"), true) || Object.Equals(row.Get("kind"), "sketch")) continue;
                            if (producer != null || !Object.Equals(row.Get("kind"), "extrude") || !Object.Equals(row.Get("operation"), "new"))
                                throw new InvalidOperationException("ThickenFeature: source body identity requires one preceding new extrusion");
                            producer = row;
                        }
                        if (producer == null && !established) throw new InvalidOperationException("ThickenFeature: no replayed source body; surface-body producers are not mapped");
                        JArr profiles = established ? null : producer.Get("profiles") as JArr;
                        if (!established && (profiles == null || profiles.Count != 1 || _partDefinition.SurfaceBodies.Count != 1))
                            throw new InvalidOperationException("ThickenFeature: source extrusion must produce exactly one solid body");
                        JArr sources = new JArr();
                        for (int i = 1; i <= Convert.ToInt32(Property(inputFaces, "Count")); i++)
                        {
                            Face face = InputFace(inputFaces, i);
                            if (face == null || !face.SurfaceBody.IsSolid)
                                throw new InvalidOperationException("ThickenFeature: InputFaces must belong to the replayed solid; unreplayed surface body refused");
                            Point point = face.PointOnFace;
                            sources.Add(new JObj().Add("body", face.SurfaceBody.Name)
                                .Add("point", Units.Point3Mm(point.X, point.Y, point.Z)));
                        }
                        JObj thick = SurfaceCompatibility.Thicken(_ctx.NextId(), name, suppressed,
                            Units.CmToMm(distance), direction, operation, chain, blending, sources);
                        if (producer != null) producer.Add("body_name", ((JObj)sources[0]).Get("body"));
                        return thick;
                    }
                    JArr faces = ShellStep("InputFaces", delegate { return FacePoints(inputFaces); });
                    return SolidFeatureCompatibility.ThickenAsOffset(_ctx.NextId(), name, suppressed, Units.CmToMm(distance),
                        direction, operation, chain, vertical, blending, faces);
                }
                catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message.Replace("Shell:", "Thicken:")); }
            });
            string kind = (string)result.Get("kind");
            if (!suppressed && (kind == "surface_offset" || Object.Equals(result.Get("operation"), "new"))) NameNewBody(f, result);
            if (!suppressed && result.Get("surface_bodies") != null && result.Get("source_faces") == null)
                _namedBodies.Remove((string)((JArr)result.Get("surface_bodies"))[0]); // the thickened surface is used up
            return result;
        }

        // Inventor 2016 exposes indexed access as get_Item on interop collections.
        private static Face InputFace(object faces, int index)
        {
            try { return faces.GetType().InvokeMember("get_Item", System.Reflection.BindingFlags.InvokeMethod, null, faces, new object[] { index }) as Face; }
            catch (Exception) { return Indexed(faces, index) as Face; }
        }

        private FaceRecord SingleFace(PartFeature f)
        {
            List<FaceRecord> faces = EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(false); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate { return FaceRecords(f.Faces); });
            return faces.Count == 1 ? faces[0] : null;
        }

        // An offset face as a surface, or a thickened surface body; null for the cases on solid faces.
        private JObj ReadThickenSurface(PartFeature f, string name, bool suppressed, object inputFaces, double distance,
            int direction, int operation, bool chain, bool blending, FaceRecord finished)
        {
            int count = CountOf(inputFaces);
            if (count == 0) throw new InvalidOperationException("ThickenFeature: InputFaces is empty");
            Face first = InputFace(inputFaces, 1);
            if (first == null) throw new InvalidOperationException("ThickenFeature: InputFaces holds something that is not a face");
            SurfaceBody body = first.SurfaceBody;
            if (operation != 20484 && body.IsSolid) return null;
            if (!_namedBodies.Contains(body.Name))
                throw new InvalidOperationException("ThickenFeature: body " + body.Name + " has no established replay body name");
            if (operation == 20484)
            {
                if (count != 1) throw new InvalidOperationException("ThickenFeature: an offset surface of " + count + " faces has no exact mapping: how they are joined at their edges differs");
                if (!body.IsSolid && distance != 0)
                    throw new InvalidOperationException("ThickenFeature: the offset of a face of surface " + body.Name + ": which side is outward in the rebuilt surface is not established");
                return SurfaceCompatibility.Offset(_ctx.NextId(), name, suppressed, distance, direction, chain, blending,
                    FaceRecords(new[] { first })[0], finished);
            }
            for (int i = 2; i <= count; i++)
                if (InputFace(inputFaces, i).SurfaceBody.Name != body.Name)
                    throw new InvalidOperationException("ThickenFeature: InputFaces are on several surface bodies");
            if (operation != 20485)
            {
                int solids = 0;
                foreach (SurfaceBody other in _partDefinition.SurfaceBodies) if (other.IsSolid) solids++;
                if (solids != 1) throw new InvalidOperationException("ThickenFeature: a thickened surface joins or cuts one of " + solids + " solids; which one is not established");
            }
            return SurfaceCompatibility.ThickenBody(_ctx.NextId(), name, suppressed, body.Name, count, body.Faces.Count,
                Units.CmToMm(distance), direction, Operation((PartFeatureOperationEnum)operation), chain, blending);
        }

        private static readonly string[] SplitToolNames = { "SplitTool", "Tool", "ToolEntity", "SplittingTool", "SplitToolEntity" };
        private static readonly string[] SplitModeNames = { "SplitType", "SplitMethod", "SplitOperation", "SplitBody", "IsSplitBody", "Operation" };
        private static readonly string[] SplitModeEnums = { "SplitTypeEnum", "SplitMethodEnum", "SplitOperationEnum", "SplitOperationTypeEnum" };

        private JObj ReadSplit(PartFeature f, string name, bool suppressed)
        {
            try
            {
                string used;
                object mode = SolidFeatureCompatibility.FirstInput(f, "Split mode", SplitModeNames, out used);
                string kind = SolidFeatureCompatibility.SplitMode(mode, delegate(object v) {
                    foreach (string e in SplitModeEnums)
                    {
                        Type t = typeof(PartFeature).Assembly.GetType("Inventor." + e, false);
                        if (t != null) return Enum.ToObject(t, v).ToString();
                    }
                    return null; });
                if (kind != "body" && kind != "trim" && kind != "face") SolidFeatureCompatibility.SplitBody("", name, suppressed, kind, "x", null, null); // throws by name
                object tool = SolidFeatureCompatibility.FirstInput(f, "Split tool", SplitToolNames, out used);
                if (kind == "face") return ReadSplitFace(f, name, suppressed, tool);
                WorkPlane work = tool as WorkPlane;
                string refused;
                JObj split = ReadNamedSplit(f, name, suppressed, kind == "trim", work, tool, out refused);
                if (split != null) return split;
                if (work == null) throw new UnsupportedException(refused);
                // The replay names its bodies Body1, Body2...; Inventor's own body
                // names (Solid2) are not replay identifiers. Count the solids before
                // and after the feature so the split's own effect is checked, not assumed.
                string inputBody = "Body1";
                int before = EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(true); },
                    delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); },
                    delegate {
                        foreach (SurfaceBody solid in _partDefinition.SurfaceBodies)
                            if (solid.IsSolid && _namedBodies.Contains(solid.Name)) inputBody = solid.Name;
                        return CountSolidBodies(); });
                Plane plane = WorkPlaneGeometry(work);
                if (kind == "trim")
                {
                    return EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(false); },
                        delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                        if (before != 1 || CountSolidBodies() != 1)
                            throw new UnsupportedException("Split_trim: requires exactly one input and retained solid");
                        SurfaceBody retained = null;
                        foreach (SurfaceBody body in _partDefinition.SurfaceBodies) if (body.IsSolid) retained = body;
                        Box bounds = retained.RangeBox;
                        double[] origin = { Units.CmToMm(plane.RootPoint.X), Units.CmToMm(plane.RootPoint.Y), Units.CmToMm(plane.RootPoint.Z) };
                        double[] normal = { plane.Normal.X, plane.Normal.Y, plane.Normal.Z };
                        string side = SolidFeatureCompatibility.TrimSide(origin, normal,
                            new[] { Units.CmToMm(bounds.MinPoint.X), Units.CmToMm(bounds.MinPoint.Y), Units.CmToMm(bounds.MinPoint.Z) },
                            new[] { Units.CmToMm(bounds.MaxPoint.X), Units.CmToMm(bounds.MaxPoint.Y), Units.CmToMm(bounds.MaxPoint.Z) });
                        return SolidFeatureCompatibility.SplitBody(_ctx.NextId(), name, suppressed, "body", inputBody, origin, normal)
                            .Add("keep_side", side);
                    });
                }
                SolidFeatureCompatibility.CheckSplitBodies(before, CountSolidBodies());
                return SolidFeatureCompatibility.SplitBody(_ctx.NextId(), name, suppressed, kind, inputBody,
                    new[] { Units.CmToMm(plane.RootPoint.X), Units.CmToMm(plane.RootPoint.Y), Units.CmToMm(plane.RootPoint.Z) },
                    new[] { plane.Normal.X, plane.Normal.Y, plane.Normal.Z });
            }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }


        // Face split: the faces are input topology, so their points are read with the
        // feature rolled back. The tool is a work plane or a planar sketch; any other
        // tool (surface, face, quilt) is refused by its type name.
        private JObj ReadSplitFace(PartFeature f, string name, bool suppressed, object tool)
        {
            WorkPlane work = tool as WorkPlane;
            PlanarSketch sketch = tool as PlanarSketch;
            if (work == null && sketch == null)
                throw new UnsupportedException(SolidFeatureCompatibility.SplitFaceToolRefusal(
                    tool == null ? "null" : tool.GetType().Name));
            SplitFeature split = (SplitFeature)f;
            // Faces is the feature's result collection, not the consumed input selection.
            // 2016 exposes SplitAll but no getter for SetToSplitFaces' FacesOrBody. So chosen
            // faces are those that came apart.
            string faceInputBody = "Body1";
            JArr faces = null;
            if (!split.FaceSplitSplitAll)
            {
                try
                {
                    SolidState whole = Solids(f, true);
                    faces = BodyChanges.SplitFaces(whole, Solids(f, false), out faceInputBody);
                    if (!_namedBodies.Contains(faceInputBody))
                    {
                        if (whole.Bodies.Count != 1)
                            throw new InvalidOperationException("Split: body " + faceInputBody + " has no established replay body name");
                        faceInputBody = "Body1";
                    }
                }
                catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
            }
            else faces = EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(true); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); },
                delegate {
                    if (CountSolidBodies() != 1)
                        throw new UnsupportedException("Split: all-face split needs exactly one input solid body");
                    foreach (SurfaceBody solid in _partDefinition.SurfaceBodies)
                        if (solid.IsSolid)
                        {
                            if (_namedBodies.Contains(solid.Name)) faceInputBody = solid.Name;
                            return FacePoints(solid.Faces);
                        }
                    throw new UnsupportedException("Split: all-face split has no input solid body");
                });
            try
            {
                if (sketch != null)
                    return SolidFeatureCompatibility.SplitFace(_ctx.NextId(), name, suppressed, faceInputBody, faces, null, null, SketchFor(sketch).Id);
                Plane plane = WorkPlaneGeometry(work);
                return SolidFeatureCompatibility.SplitFace(_ctx.NextId(), name, suppressed, faceInputBody, faces,
                    new[] { Units.CmToMm(plane.RootPoint.X), Units.CmToMm(plane.RootPoint.Y), Units.CmToMm(plane.RootPoint.Z) },
                    new[] { plane.Normal.X, plane.Normal.Y, plane.Normal.Z }, null);
            }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        // A split or trim of a solid whose name is known, by a plane or by a whole surface body whose name is known.
        // Null, with the reason, when the names or the pieces don't allow it.
        private JObj ReadNamedSplit(PartFeature f, string name, bool suppressed, bool trim, WorkPlane work, object tool, out string refused)
        {
            refused = null;
            try
            {
                double[] origin = null, normal = null, toolPoint = null;
                string toolBody = null;
                if (work != null)
                {
                    Plane plane = WorkPlaneGeometry(work);
                    origin = Coordinates(plane.RootPoint);
                    normal = Coordinates(plane.Normal);
                }
                else
                {
                    SurfaceBody sheet = tool as SurfaceBody;
                    WorkSurface surface = tool as WorkSurface;
                    if (surface != null && surface.SurfaceBodies.Count == 1) sheet = surface.SurfaceBodies[1];
                    if (sheet == null || sheet.IsSolid)
                        throw new InvalidOperationException("Split: tool " + EntityTypeName(tool) + " is not mapped (a work plane or a whole surface body is)");
                    if (!_namedBodies.Contains(sheet.Name))
                        throw new InvalidOperationException("Split: tool surface " + sheet.Name + " has no established replay body name");
                    toolBody = sheet.Name;
                    toolPoint = Coordinates(sheet.Faces[1].PointOnFace);
                }
                SolidState before = Solids(f, true), after = Solids(f, false);
                if (trim)
                    return LastOf(BodyChanges.Trim(name, suppressed, before, after, _namedBodies, origin, normal, toolBody, toolPoint, delegate { return _ctx.NextId(); }));
                string other;
                JObj item = BodyChanges.Split(_ctx.NextId(), name, suppressed, before, after, _namedBodies, origin, normal, toolBody, toolPoint, out other);
                if (!suppressed) _namedBodies.Add(other);
                return item;
            }
            catch (LumpException) { throw; }
            catch (Exception ex) { refused = ex.Message; return null; }
        }

        private int CountSolidBodies()
        {
            int solids = 0;
            foreach (SurfaceBody body in _partDefinition.SurfaceBodies) if (body.IsSolid) solids++;
            return solids;
        }

        private static object SourceAlias(object source, string feature, params string[] paths)
        {
            try { return ModelBuilder.ReadAlias(feature,
                delegate(string path) { return FeatureProperty(source, path); }, paths); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private JObj ReadCornerRound(PartFeature f, string name, bool suppressed)
        {
            // Resolve the input selections with the feature rolled back, as for fillets.
            // Restoration must succeed even when a source member is unavailable.
            return EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(true); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                CornerRoundDefinition definition = ((CornerRoundFeature)f).Definition;
                try
                {
                    var groups = EdgeCompatibility.CornerRoundGroups(definition.EdgeSetCount,
                        delegate(int index) {
                            CornerRoundEdgeSet set = definition.EdgeSetItem[index];
                            var points = new List<double[]>();
                            EdgeCollection edges = set.Edges;
                            for (int i = 1; i <= edges.Count; i++)
                                points.Add(PointOn((Edge)edges[i]));
                            return new KeyValuePair<double, List<double[]>>(
                                ParameterValue(set.Radius), points);
                        });
                    return ModelBuilder.Fillet(_ctx.NextId(), name, suppressed, groups);
                }
                catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
            });
        }

        private object ExtrusionInput(object extent, params string[] names)
        {
            try { return ModelBuilder.ExtrusionProperty(delegate(string n) { return Property(extent, n); }, names); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private static string EntityTypeName(object entity)
        {
            if (entity == null) return "null entity";
            try
            {
                // Late-bound COM properties can return an integer rather than the enum.
                int value = Convert.ToInt32(Property(entity, "Type"));
                string name = Enum.GetName(typeof(ObjectTypeEnum), value);
                return name ?? ("unknown ObjectTypeEnum (0x" + value.ToString("X8") + ")");
            }
            catch (Exception) { return entity.GetType().Name; }
        }

        private object ExtrusionTarget(object extent)
        {
            // QueryInterface through typed interop: IDispatch can hide ToEntity in 2016.
            ToExtent typed = extent as ToExtent;
            if (typed != null)
            {
                object entity = typed.ToEntity;
                Face face = entity as Face;
                if (face != null) return face;
                WorkPlane plane = entity as WorkPlane;
                if (plane != null) return plane;
                SurfaceBody body = entity as SurfaceBody;
                if (body != null && body.Faces.Count == 1) return body.Faces[1];
                // A vertex or work point ends the extrusion on the plane through it,
                // parallel to the sketch: the same point extent a face uses.
                if (entity is Vertex || entity is WorkPoint) return entity;
                // Faces and FaceCollection are distinct Inventor interfaces.
                Faces bodyFaces = entity as Faces;
                if (bodyFaces != null && bodyFaces.Count == 1) return bodyFaces[1];
                FaceCollection toFaces = entity as FaceCollection;
                if (toFaces != null && toFaces.Count == 1) return toFaces[1];
                throw new UnsupportedException("kToExtent: ToEntity is a " + EntityTypeName(entity) +
                    (body != null ? " with " + body.Faces.Count + " faces" :
                        bodyFaces != null ? " with " + bodyFaces.Count + " faces" :
                        toFaces != null ? " with " + toFaces.Count + " faces" : "") +
                    "; only a face, work plane, single-face surface body, vertex, or work point is mapped exactly");
            }
            string[] names = { "ToEntity", "ToFace", "ToPlane", "Entity", "Face" };
            foreach (string name in names)
            {
                try
                {
                    object value = Property(extent, name);
                    if (value is Face || value is WorkPlane) return value;
                    // Some interop versions expose the termination as a face collection.
                    Faces bodyFaces = value as Faces;
                    if (bodyFaces != null && bodyFaces.Count == 1) return bodyFaces[1];
                    FaceCollection faces = value as FaceCollection;
                    if (faces != null && faces.Count == 1) return faces[1];
                }
                catch (Exception) { }
            }
            throw new UnsupportedException("kToExtent: no single face or work plane from " + String.Join(", ", names));
        }

        // A parallel infinite work plane has an exact fixed offset representation.
        // Finite faces keep the existing face selection path; never flatten them.
        private double ExtrusionPlaneOffset(WorkPlane work, PlanarSketch sketch)
        {
            Plane plane = WorkPlaneGeometry(work);
            double[] normal = SketchNormal(sketch);
            if (Math.Abs(Math.Abs(Geo.Dot(normal, new[] { plane.Normal.X, plane.Normal.Y, plane.Normal.Z })) - 1) > 1e-9)
                throw new UnsupportedException("Extrusion: slanted work plane has no fixed distance mapping");
            Point origin = sketch.SketchToModelSpace(_tg.CreatePoint2d(0, 0));
            return Geo.Dot(normal, new[] { plane.RootPoint.X - origin.X, plane.RootPoint.Y - origin.Y, plane.RootPoint.Z - origin.Z });
        }

        // The bodies of the part, solids and surfaces, before or after a feature.
        private List<SheetRecord> Sheets(PartFeature f, bool before)
        {
            return EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(before); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                var bodies = new List<SheetRecord>();
                foreach (SurfaceBody body in _partDefinition.SurfaceBodies) bodies.Add(Sheet(body));
                return bodies;
            });
        }

        private static SheetRecord Sheet(SurfaceBody body)
        {
            var sheet = new SheetRecord { Name = body.Name, Solid = body.IsSolid, Faces = FaceRecords(body.Faces) };
            foreach (Edge edge in body.Edges)
            {
                PathCurve curve = null;
                try { curve = SpaceCurve(edge.Geometry, "edge"); }
                catch (UnsupportedException) { } // a step that needs this curve is refused by it
                sheet.Edges.Add(new SheetEdge { Curve = curve, On = PointOn(edge), Open = edge.Faces.Count == 1 });
            }
            return sheet;
        }

        // None of these need their own inputs: the bodies before and after show what they did.
        private JObj ReadSheetChange(PartFeature f, string name, bool suppressed, string typeName)
        {
            List<SheetRecord> before = Sheets(f, true), after = Sheets(f, false);
            if (typeName == "BoundaryPatchFeature") return ReadPatch(f, name, suppressed, before, after);
            if (typeName == "TrimFeature" || typeName == "TrimSurfaceFeature")
                return SheetChanges.Trim(_ctx.NextId(), name, suppressed, before, after, _namedBodies);
            if (typeName == "ExtendFeature" || typeName == "ExtendSurfaceFeature")
                return SheetChanges.Extend(_ctx.NextId(), name, suppressed, before, after, _namedBodies);
            var used = new List<string>();
            JObj item;
            if (typeName == "SculptFeature") item = SheetChanges.Sculpt(_ctx.NextId(), name, suppressed, before, after, _namedBodies, out used);
            else
            {
                item = SheetChanges.Stitch(_ctx.NextId(), name, suppressed, before, after, _namedBodies);
                foreach (object body in (JArr)item.Get("bodies")) used.Add((string)body);
            }
            if (suppressed) return item;
            foreach (string body in used) _namedBodies.Remove(body);
            string made = (string)item.Get("body_name");
            _namedBodies.Add(made);
            foreach (SheetRecord body in after)
                if (body.Name == made && body.Solid) { _hasBody = true; _newBodyOperations++; }
            return item;
        }

        // A flat patch depends on nothing but its outline: on edges of a named body, or on curves of one flat sketch.
        private JObj ReadPatch(PartFeature f, string name, bool suppressed, List<SheetRecord> before, List<SheetRecord> after)
        {
            SheetRecord made = null;
            foreach (SheetRecord body in after)
            {
                if (before.Exists(delegate(SheetRecord old) { return old.Name == body.Name; })) continue;
                if (made != null) throw new InvalidOperationException("BoundaryPatchFeature: more than one new body");
                made = body;
            }
            if (made == null) throw new InvalidOperationException("BoundaryPatchFeature: no new body");
            List<PathCurve> loop = SheetChanges.PatchLoop(made);
            JObj item = SheetChanges.PatchOnEdges(_ctx.NextId(), name, suppressed, loop, before, _namedBodies);
            if (item == null) item = ReadSketchPatch(name, suppressed, loop);
            if (item == null) throw new InvalidOperationException("BoundaryPatchFeature: the outline is neither edges of one named body nor curves of one flat sketch");
            if (!suppressed) NameNewBody(f, item);
            return item;
        }

        private JObj ReadSketchPatch(string name, bool suppressed, List<PathCurve> loop)
        {
            foreach (PlanarSketch sketch in _partDefinition.Sketches)
            {
                var entities = new List<SketchEntity>();
                var curves = new List<PathCurve>();
                foreach (SketchEntity entity in sketch.SketchEntities)
                {
                    if (!(entity is SketchLine) && !(entity is SketchArc) && !(entity is SketchCircle)) continue;
                    try { curves.Add(FlatCurve(entity, sketch)); }
                    catch (Exception) { continue; }
                    entities.Add(entity);
                }
                int[] match = SheetChanges.Match(loop, curves);
                if (match == null) continue;
                SketchBuilder built = SketchFor(sketch);
                var ids = new List<string>();
                foreach (int index in match) ids.Add(built.Find(KeyOf(entities[index])));
                if (ids.Contains(null)) continue;
                return SheetChanges.PatchOnSketch(_ctx.NextId(), name, suppressed, built.Id, ids);
            }
            return null;
        }

        // The whole sketch curves of a surface's profile: one chain, open or closed.
        private List<string> SurfaceCurves(Profile profile, out SketchBuilder sketch, out PlanarSketch planar)
        {
            if (profile == null) throw new UnsupportedException("feature-selected profile is null (consumed or unavailable)");
            planar = profile.Parent as PlanarSketch;
            if (planar == null) throw new UnsupportedException("the profile is not on a planar sketch");
            if (profile.Count != 1) throw new UnsupportedException("a surface of " + profile.Count + " separate chains of curves: whether it is one body differs");
            sketch = SketchFor(planar);
            var ids = new List<string>();
            for (int j = 1; j <= profile[1].Count; j++)
            {
                ProfileEntity piece = profile[1][j];
                string key = piece.SketchEntity == null ? null : KeyOf(piece.SketchEntity);
                string id = key == null ? null : sketch.Find(key);
                if (id == null) throw new UnsupportedException("a curve of the surface's profile is not a line, arc, or circle of its sketch");
                LineSegment2d line = piece.Curve as LineSegment2d;
                Arc2d arc = piece.Curve as Arc2d;
                string whole = line != null ? SketchBuilder.LineKey(line.StartPoint.X, line.StartPoint.Y, line.EndPoint.X, line.EndPoint.Y)
                    : arc != null ? SketchBuilder.ArcKey(arc.Center.X, arc.Center.Y, arc.Radius, arc.StartPoint.X, arc.StartPoint.Y, arc.EndPoint.X, arc.EndPoint.Y)
                    : piece.Curve is Circle2d ? key : null;
                if (whole != key) throw new UnsupportedException("the surface's profile uses only a part of a sketch curve");
                ids.Add(id);
            }
            return ids;
        }

        private JObj ReadSurfaceExtrude(ExtrudeFeature f, string name, bool suppressed)
        {
            SketchBuilder sb; PlanarSketch sk;
            List<string> curves = SurfaceCurves(f.Profile, out sb, out sk);
            if (f.ExtentType != PartFeatureExtentEnum.kDistanceExtent)
                throw new UnsupportedException("a surface extrusion with extent type " + f.ExtentType + " is not mapped");
            bool flip = InventorNormalFlipped(sk);
            DistanceExtent first = (DistanceExtent)f.Extent;
            double distance = (double)first.Distance.Value, taper = (double)f.TaperAngle.Value;
            string direction = Direction(first.Direction);
            try
            {
                JObj extent;
                if (f.IsTwoDirectional)
                {
                    if (f.ExtentTwoType != PartFeatureExtentEnum.kDistanceExtent) throw new UnsupportedException("the second extent is not a distance");
                    extent = ModelBuilder.InventorTwoSidesExtent(distance, (double)((DistanceExtent)f.ExtentTwo).Distance.Value, direction, flip);
                    taper = Math.Max(Math.Abs(taper), Math.Abs((double)f.TaperAngleTwo.Value));
                }
                else extent = ModelBuilder.DistanceExtent(distance, flip ? ModelBuilder.FlipDirection(direction) : direction);
                JObj item = SurfaceCompatibility.Extrude(_ctx.NextId(), name, suppressed, sb.Id, curves, extent, Units.RadToDeg(taper));
                if (!suppressed) NameNewBody(f, item);
                return item;
            }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
        }

        private JObj ReadExtrude(ExtrudeFeature f, string name, bool suppressed)
        {
            if (Convert.ToInt32(Property(Property(f, "Definition"), "Operation"), System.Globalization.CultureInfo.InvariantCulture) == 20484)
                return ReadSurfaceExtrude(f, name, suppressed);
            Profile profile = f.Profile;
            SketchBuilder sb; PlanarSketch sk;
            IList<Region> sourceRegions;
            _extrudeTargets = null;
            IList<Region> regions = ReadProfile(profile, out sb, out sk, out sourceRegions);
            // Read the definition's operation, not the feature wrapper's cached value.
            object definition = Property(f, "Definition");
            PartFeatureOperationEnum sourceOperation = (PartFeatureOperationEnum)Convert.ToInt32(
                Property(definition, "Operation"), System.Globalization.CultureInfo.InvariantCulture);
            string op;
            try { op = ModelBuilder.CheckedExtrudeOperation(Operation(sourceOperation, ExtrudeAffectsAllBodies(f, sourceOperation)), sourceRegions); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
            bool flip = InventorNormalFlipped(sk);

            bool reverseTaperSides = false;
            double startOffset = 0;
            JObj extent;
            if (f.ExtentType == PartFeatureExtentEnum.kDistanceExtent)
            {
                DistanceExtent de = (DistanceExtent)f.Extent;
                double d = (double)de.Distance.Value;
                string dir = Direction(de.Direction);
                if (f.IsTwoDirectional)
                {
                    if (f.ExtentTwoType != PartFeatureExtentEnum.kDistanceExtent) throw new UnsupportedException("the second extent is not a distance");
                    reverseTaperSides = (dir == "positive") == flip;
                    DistanceExtent d2 = (DistanceExtent)f.ExtentTwo;
                    try { extent = ModelBuilder.InventorTwoSidesExtent(d, (double)d2.Distance.Value, dir, flip); }
                    catch (InvalidOperationException ex) { throw new UnsupportedException("two-sided extrusion: " + ex.Message); }
                }
                else
                {
                    extent = ModelBuilder.DistanceExtent(d, flip ? ModelBuilder.FlipDirection(dir) : dir);
                }
            }
            else if (f.ExtentType == PartFeatureExtentEnum.kThroughAllExtent)
            {
                if (f.IsTwoDirectional) throw new UnsupportedException("two-directional through-all extrusion");
                ThroughAllExtent ta = (ThroughAllExtent)f.Extent;
                string dir = Direction(ta.Direction);
                extent = ModelBuilder.ThroughAllExtent(flip ? ModelBuilder.FlipDirection(dir) : dir);
            }
            else if (f.ExtentType == PartFeatureExtentEnum.kToExtent)
            {
                if (f.IsTwoDirectional) throw new UnsupportedException("kToExtent: two-directional To extents are not mapped exactly");
                object to = f.Extent;
                object entity = ExtrusionTarget(to);
                WorkPlane work = entity as WorkPlane;
                if (work != null)
                {
                    extent = ModelBuilder.ParallelPlaneExtent(0, ExtrusionPlaneOffset(work, sk));
                }
                else
                {
                    Face target = entity as Face;
                    Vertex endVertex = entity as Vertex;
                    WorkPoint endPoint = entity as WorkPoint;
                    if (target == null && endVertex == null && endPoint == null)
                        throw new UnsupportedException("kToExtent: " + EntityTypeName(entity) + " is not a face, vertex, or work point");
                    Point point = target != null ? target.PointOnFace : endVertex != null ? endVertex.Point : endPoint.Point;
                    string dir = Direction((PartFeatureExtentDirectionEnum)ExtrusionInput(to, "Direction"));
                    extent = ModelBuilder.ToFaceExtent(new[] { Units.CmToMm(point.X), Units.CmToMm(point.Y), Units.CmToMm(point.Z) },
                        target != null && Convert.ToBoolean(ExtrusionInput(to, "ExtendToFace")),
                        flip ? ModelBuilder.FlipDirection(dir) : dir);
                }
            }
            else if (f.ExtentType.ToString() == "kFromToExtent")
            {
                object fromTo = f.Extent;
                if (f.IsTwoDirectional) throw new UnsupportedException("FromToExtent: two-directional extent");
                object from = ExtrusionInput(fromTo, "FromEntity", "FromFace", "FromPlane");
                object to = ExtrusionInput(fromTo, "ToEntity", "ToFace", "ToPlane");
                if (!(from is WorkPlane) || !(to is WorkPlane))
                    throw new UnsupportedException("FromToExtent: only parallel work planes are mapped; finite/curved faces require exact start-surface support");
                startOffset = ExtrusionPlaneOffset((WorkPlane)from, sk);
                extent = ModelBuilder.ParallelPlaneExtent(startOffset, ExtrusionPlaneOffset((WorkPlane)to, sk));
            }
            else if (f.ExtentType.ToString() == "kDistanceFromFaceExtent")
            {
                if (f.IsTwoDirectional) throw new UnsupportedException("DistanceFromFaceExtent: two-directional extent");
                object source = f.Extent;
                object from = ExtrusionInput(source, "FromFace", "FromEntity", "FromPlane", "Face");
                if (!(from is WorkPlane))
                    throw new UnsupportedException("DistanceFromFaceExtent: finite/curved start face has no verified exact mapping");
                startOffset = ExtrusionPlaneOffset((WorkPlane)from, sk);
                double distance = ParameterValue(ExtrusionInput(source, "Distance"));
                string direction = Direction((PartFeatureExtentDirectionEnum)ExtrusionInput(source, "Direction"));
                if (direction == "symmetric") throw new UnsupportedException("DistanceFromFaceExtent: symmetric direction");
                extent = ModelBuilder.DistanceExtent(distance, flip ? ModelBuilder.FlipDirection(direction) : direction);
            }
            else
            {
                throw new UnsupportedException("the extent type " + f.ExtentType + " is not supported");
            }

            double taper;
            double? taperTwo = null;
            try
            {
                // Parameter.Value is radians. Keep the sign and side identity even
                // when the sketch normal reverses the extrusion direction.
                taper = Units.RadToDeg((double)f.TaperAngle.Value);
                if (f.IsTwoDirectional)
                    taperTwo = Units.RadToDeg((double)f.TaperAngleTwo.Value);
            }
            catch (Exception ex) { throw new UnsupportedException("the extrusion side taper could not be read: " + ex.Message); }

            JObj item;
            try { item = ModelBuilder.Extrude(_ctx.NextId(), name, suppressed, sb.Id, regions, op, extent, taper, taperTwo, reverseTaperSides); }
            catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
            if (startOffset != 0) item.Add("start_offset_mm", Units.CmToMm(startOffset));
            if (_extrudeTargets != null)
            {
                var targetNames = new JArr();
                foreach (string target in _extrudeTargets) targetNames.Add(target);
                item.Add("targets", targetNames);
            }
            if (!suppressed && op == "new") NameNewBody(f, item);
            if (!suppressed) _hasBody = true;
            return item;
        }

        // Give a new body its Inventor name so later body-scoped steps (subset
        // booleans, a fillet, a split) can name it. An unreadable or ambiguous body
        // stays unnamed and those steps keep refusing.
        private void NameNewBody(PartFeature f, JObj item)
        {
            try
            {
                ExtrudeFeature extrusion = f as ExtrudeFeature;
                SurfaceBodies made = extrusion != null ? extrusion.SurfaceBodies : (SurfaceBodies)Property(f, "SurfaceBodies");
                if (made == null || made.Count != 1) return;
                string bodyName = made[1].Name;
                if (SolidFeatureCompatibility.ReplayBodyNameAllowed(bodyName, _namedBodies))
                {
                    item.Add("body_name", bodyName);
                    _namedBodies.Add(bodyName);
                }
            }
            catch (Exception ex)
            {
                // Only an extrusion's list of bodies is known to be readable. Elsewhere the body just stays unnamed,
                // and a later step that needs its name is refused by it.
                if (f is ExtrudeFeature) _ctx.Warn(f.Name + ": new body name not read: " + ex.Message);
            }
        }

        private JObj ReadCoil(PartFeature f, string name, bool suppressed)
        {
            Profile profile = (Profile)CoilCompatibility.Read(f, "Profile");
            SketchBuilder sb; PlanarSketch sk;
            IList<Region> regions = ReadProfile(profile, out sb, out sk);
            if (regions.Count != 1 || regions[0].Loops.Count != 1)
                throw new UnsupportedException("CoilFeature: Profile requires one closed section without holes");
            double[] origin;
            double[] axis;
            try { axis = PatternVector(CoilCompatibility.Read(f, "AxisEntity"), out origin); }
            catch (Exception ex) { throw new UnsupportedException("CoilFeature: unreadable AxisEntity: " + ex.Message); }
            double[] corner = Coordinates(sk.SketchToModelSpace(_tg.CreatePoint2d(0, 0)));
            CoilCompatibility.CheckAxialSection(corner, SketchNormal(sk), origin, axis);
            // Any point of the axis will do for a section from a sketch: the section itself sets the start.
            double[] frame = CoilCompatibility.Frame(origin, axis, corner);
            double[] dimensions = CoilCompatibility.Dimensions(
                Convert.ToInt32(CoilCompatibility.Read(f, "ExtentType", "CoilType")),
                delegate(string member) {
                    return ParameterValue(CoilCompatibility.Dimension(f, member));
                });
            // Read end conditions before emission; never silently discard transitions.
            CoilCompatibility.CheckOptions(ParameterValue(CoilCompatibility.Taper(f)),
                Convert.ToBoolean(CoilCompatibility.Read(f, "FlatStartType", "FlatStart")),
                Convert.ToBoolean(CoilCompatibility.Read(f, "FlatEndType", "FlatEnd")));
            bool clockwise = Convert.ToBoolean(CoilCompatibility.Read(f, "ClockwiseRotation"));
            // The volume check can't tell a mirrored coil, so the finished faces decide where they show the winding.
            int hand = suppressed ? 0 : CoilHand(f, profile, sk, origin, axis, dimensions[0]);
            if (hand != 0) clockwise = hand < 0;
            // A sketch section preserves the axial plane and radial phase. Built-in
            // sections are not interchangeable with Inventor's evaluated profile.
            JObj item = ModelBuilder.Coil(_ctx.NextId(), name, suppressed, sb.Id,
                regions, "", dimensions[0], dimensions[1],
                clockwise,
                Convert.ToBoolean(CoilCompatibility.Read(f, "AxisDirectionReversed")), 0,
                Operation((PartFeatureOperationEnum)CoilCompatibility.Read(f, "Operation")));
            item.Add("axis", new JObj()
                .Add("origin", Units.Point3Mm(frame[0], frame[1], frame[2]))
                .Add("dir", new JArr(frame[3], frame[4], frame[5])));
            if (!suppressed && Object.Equals(item.Get("operation"), "new")) NameNewBody(f, item);
            if (!suppressed) _hasBody = true;
            return item;
        }


        private int CoilHand(PartFeature f, Profile profile, PlanarSketch sk, double[] origin, double[] axis, double pitch)
        {
            List<double[]> outline = new List<double[]>(), points = new List<double[]>();
            for (int j = 1; j <= profile[1].Count; j++)
            {
                object curve = profile[1][j].Curve;
                LineSegment2d line = curve as LineSegment2d;
                Arc2d arc = curve as Arc2d;
                Circle2d circle = curve as Circle2d;
                if (line != null)
                {
                    double[] a = Coordinates(sk.SketchToModelSpace(line.StartPoint)), b = Coordinates(sk.SketchToModelSpace(line.EndPoint));
                    outline.Add(new[] { a[0], a[1], a[2], b[0], b[1], b[2] });
                }
                else if (arc != null || circle != null)
                {
                    double[] c = Coordinates(sk.SketchToModelSpace(arc != null ? arc.Center : circle.Center));
                    outline.Add(new[] { c[0], c[1], c[2], arc != null ? arc.Radius : circle.Radius });
                }
                else return 0;
            }
            return EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(false); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                foreach (Face face in f.Faces)
                    if (!(face.Geometry is Plane)) points.Add(Coordinates(face.PointOnFace));
                return CoilCompatibility.Hand(origin, axis, SketchNormal(sk), outline, pitch, points);
            });
        }

        private JObj ReadSweep(PartFeature f, string name, bool suppressed)
        {
            string mode = PathCompatibility.SweepMode(
                EnumName(PathCompatibility.Read(f, "SweepFeature", "SweepType"), "SweepTypeEnum"));
            string mapped = "perpendicular";
            double twist = 0, taper = 0;
            if (mode == "path")
            {
                string orientation = EnumName(PathCompatibility.Read(f, "SweepFeature", "Orientation", "ProfileOrientation"), "SweepProfileOrientationEnum");
                mapped = orientation == "kNormalToPath" ? "perpendicular" :
                    orientation == "kParallelToOriginalProfile" ? "parallel" : null;
                if (mapped == null) throw new UnsupportedException("SweepFeature: Orientation/ProfileOrientation " + orientation);
            }
            // With a guide rail the finished end is measured, which rules out both angles.
            if (mode != "rail")
            {
                twist = ParameterValue(PathCompatibility.Read(f, "SweepFeature", "TwistAngle"));
                taper = ParameterValue(PathCompatibility.Read(f, "SweepFeature", "TaperAngle"));
            }
            bool twisted = PathCompatibility.HasAngle("TwistAngle", twist), tapered = PathCompatibility.HasAngle("TaperAngle", taper);
            if ((twisted || tapered) && (mode != "path" || mapped != "perpendicular" || (twisted && tapered)))
                throw new UnsupportedException("SweepFeature: TwistAngle/TaperAngle together, with a guide, or with a fixed orientation has no verified exact mapping");
            SketchBuilder sb; PlanarSketch sk;
            Profile profile = (Profile)PathCompatibility.Read(f, "SweepFeature", "Profile");
            IList<Region> regions = ReadProfile(profile, out sb, out sk);
            List<PathCurve> path = new List<PathCurve>();
            JArr entries = ReadSweepPath(f, "Path", name + " path ", path);
            JObj item = PathCompatibility.Sweep(null, name, suppressed, sb.Id, regions, entries, mapped,
                Operation((PartFeatureOperationEnum)PathCompatibility.Read(f, "SweepFeature", "Operation")));
            if (mode == "surface")
            {
                Plane guide = GuideFace(PathCompatibility.Read(f, "SweepFeature", "GuideSurface")).Geometry as Plane;
                if (guide == null) throw new UnsupportedException("SweepFeature: GuideSurface: only a flat guide face has an exact mapping");
                PathCompatibility.FlatGuide(Coordinates(guide.RootPoint), Coordinates(guide.Normal), path);
            }
            else if (mode == "rail" || twisted || tapered)
            {
                StraightSweep straight = StraightSweepOf(f, profile, sk, path);
                if (twisted) item.Add("twist_deg", PathCompatibility.TwistDegrees(straight, twist));
                if (tapered) item.Add("end_scale", PathCompatibility.TaperEndScale(straight, taper));
                if (mode == "rail")
                {
                    List<PathCurve> rail = new List<PathCurve>();
                    JArr rails = ReadSweepPath(f, "GuideRail", name + " rail ", rail);
                    if (rail.Count != 1 || !rail[0].Straight)
                        throw new UnsupportedException("SweepFeature: GuideRail: only one straight rail beside a straight path has an exact mapping");
                    JObj curve = (JObj)rails[0];
                    PathCompatibility.Railed(item, (string)curve.Get("sketch"), (string)curve.Get("curve"),
                        PathCompatibility.RailFit(straight, rail[0].Start, rail[0].End));
                }
            }
            item.Add("id", _ctx.NextId()); // after the sketches of its path
            if (!suppressed && Object.Equals(item.Get("operation"), "new")) NameNewBody(f, item);
            if (!suppressed) _hasBody = true;
            return item;
        }

        private static Face GuideFace(object guide)
        {
            Face face = guide as Face;
            if (face != null) return face;
            SurfaceBody body = guide as SurfaceBody;
            object faces = body != null ? (object)body.Faces : guide;
            if (CountOf(faces) != 1) throw new UnsupportedException("SweepFeature: GuideSurface has " + CountOf(faces) + " faces; one flat face is mapped");
            face = Indexed(faces, 1) as Face;
            if (face == null) throw new UnsupportedException("SweepFeature: GuideSurface is not a face");
            return face;
        }

        // The curves of a sweep's path or rail, as entries for the export and as curves in space. A curve of a flat
        // sketch refers to that sketch; a 3D curve or a model edge gets a sketch of its own, in its own plane.
        private JArr ReadSweepPath(PartFeature f, string member, string label, List<PathCurve> curves)
        {
            Path path = (Path)PathCompatibility.Read(f, "SweepFeature", member);
            JArr entries = new JArr();
            for (int i = 1; i <= path.Count; i++)
            {
                object source = path[i].SketchEntity;
                SketchEntity entity = source as SketchEntity;
                PlanarSketch plane = entity == null ? null : entity.Parent as PlanarSketch;
                SketchBuilder current;
                string curve;
                if (plane != null)
                {
                    current = SketchFor(plane);
                    string key = KeyOf(entity);
                    curve = key == null ? null : current.Find(key);
                    if (curve == null) throw new UnsupportedException("SweepFeature: " + member + " curve is not an exact line, arc, or circle");
                    curves.Add(FlatCurve(entity, plane));
                }
                else
                {
                    PathCurve space = SpaceCurve(f, path, i, source, member);
                    current = new SketchBuilder(_ctx.NextId(), label + i, false);
                    curve = PathCompatibility.AddCurve(current, space);
                    curves.Add(space);
                    _timeline.Add(current.Build());
                }
                entries.Add(new JObj().Add("sketch", current.Id).Add("curve", curve));
            }
            if (entries.Count == 0) throw new UnsupportedException("SweepFeature: empty " + member);
            return entries;
        }

        // A line, arc, or circle of a flat sketch, in model space.
        private PathCurve FlatCurve(SketchEntity entity, PlanarSketch plane)
        {
            SketchLine line = entity as SketchLine;
            if (line != null)
                return new PathCurve { Start = Coordinates(plane.SketchToModelSpace(line.Geometry.StartPoint)),
                    End = Coordinates(plane.SketchToModelSpace(line.Geometry.EndPoint)) };
            SketchArc arc = entity as SketchArc;
            if (arc != null)
                return new PathCurve { Start = Coordinates(plane.SketchToModelSpace(arc.StartSketchPoint.Geometry)),
                    End = Coordinates(plane.SketchToModelSpace(arc.EndSketchPoint.Geometry)),
                    Center = Coordinates(plane.SketchToModelSpace(arc.CenterSketchPoint.Geometry)),
                    Normal = SketchNormal(plane), Sweep = arc.SweepAngle, Radius = arc.Radius };
            SketchCircle circle = (SketchCircle)entity;
            double[] center = Coordinates(plane.SketchToModelSpace(circle.CenterSketchPoint.Geometry));
            return new PathCurve { Start = center, End = center, Center = center,
                Normal = SketchNormal(plane), Sweep = 2 * Math.PI, Radius = circle.Radius };
        }

        // A 3D sketch curve, or an edge of the model as it was before the sweep changed it.
        private PathCurve SpaceCurve(PartFeature f, Path path, int index, object source, string member)
        {
            SketchLine3D line3 = source as SketchLine3D;
            if (line3 != null) return SpaceCurve(line3.Geometry, member);
            SketchArc3D arc3 = source as SketchArc3D;
            if (arc3 != null) return SpaceCurve(arc3.Geometry, member);
            if (source != null && !(source is Edge))
                throw new UnsupportedException("SweepFeature: " + member + ": 3D path entity " + EntityTypeName(source) +
                    " is not an exact SketchLine3D, SketchArc3D, or edge; fitted splines have no identical control-point/knot mapping");
            return EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(true); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                Edge edge = source as Edge;
                return SpaceCurve(edge != null ? edge.Geometry : Property(path[index], "Curve"), member);
            });
        }

        private static PathCurve SpaceCurve(object geometry, string member)
        {
            LineSegment line = geometry as LineSegment;
            if (line != null) return new PathCurve { Start = Coordinates(line.StartPoint), End = Coordinates(line.EndPoint) };
            Arc3d arc = geometry as Arc3d;
            if (arc != null)
                return new PathCurve { Start = Coordinates(arc.StartPoint), End = Coordinates(arc.EndPoint),
                    Center = Coordinates(arc.Center), Normal = Coordinates(arc.Normal), Sweep = arc.SweepAngle, Radius = arc.Radius };
            Circle circle = geometry as Circle;
            if (circle != null)
                return new PathCurve { Start = Coordinates(circle.Center), End = Coordinates(circle.Center),
                    Center = Coordinates(circle.Center), Normal = Coordinates(circle.Normal), Sweep = 2 * Math.PI, Radius = circle.Radius };
            throw new UnsupportedException("SweepFeature: " + member + ": an edge that is no line, arc, or circle has no exact mapping");
        }

        // What the finished end of a sweep along one line is compared with.
        private StraightSweep StraightSweepOf(PartFeature f, Profile profile, PlanarSketch sk, IList<PathCurve> path)
        {
            if (path.Count != 1 || !path[0].Straight)
                throw new UnsupportedException("SweepFeature: twist, taper, and a guide rail are only measured along one straight line");
            StraightSweep sweep = new StraightSweep { Profile = ProfileMarks(profile, sk), Result = ResultMarks(f),
                Normal = SketchNormal(sk), From = path[0].Start, To = path[0].End };
            // The path runs from its end on the profile, whichever way it was drawn.
            double[] origin = Coordinates(sk.SketchToModelSpace(_tg.CreatePoint2d(0, 0)));
            Func<double[], double> away = delegate(double[] p) {
                return Math.Abs(Geo.Dot(sweep.Normal, new[] { p[0] - origin[0], p[1] - origin[1], p[2] - origin[2] })); };
            if (away(sweep.To) < away(sweep.From)) { sweep.From = path[0].End; sweep.To = path[0].Start; }
            return sweep;
        }

        private static SectionMarks ProfileMarks(Profile profile, PlanarSketch sk)
        {
            SectionMarks marks = new SectionMarks();
            for (int i = 1; i <= profile.Count; i++)
                for (int j = 1; j <= profile[i].Count; j++)
                {
                    object curve = profile[i][j].Curve;
                    LineSegment2d line = curve as LineSegment2d;
                    Arc2d arc = curve as Arc2d;
                    Circle2d circle = curve as Circle2d;
                    if (circle != null)
                    {
                        double[] c = Coordinates(sk.SketchToModelSpace(circle.Center));
                        marks.Circles.Add(new[] { c[0], c[1], c[2], circle.Radius });
                    }
                    else if (line != null || arc != null)
                    {
                        marks.Points.Add(Coordinates(sk.SketchToModelSpace(line != null ? line.StartPoint : arc.StartPoint)));
                        marks.Points.Add(Coordinates(sk.SketchToModelSpace(line != null ? line.EndPoint : arc.EndPoint)));
                    }
                    else throw new UnsupportedException("SweepFeature: a profile curve that is no line, arc, or circle can't be measured at the sweep's end");
                }
            return marks;
        }

        // The corners and full circles on the faces a feature made, with every later step rolled back.
        private SectionMarks ResultMarks(PartFeature f)
        {
            return EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(false); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate {
                SectionMarks marks = new SectionMarks();
                foreach (Face face in f.Faces)
                {
                    foreach (Vertex vertex in face.Vertices) marks.Points.Add(Coordinates(vertex.Point));
                    foreach (Edge edge in face.Edges)
                    {
                        Circle circle = edge.Geometry as Circle;
                        if (circle != null)
                            marks.Circles.Add(new[] { circle.Center.X, circle.Center.Y, circle.Center.Z, circle.Radius });
                    }
                }
                return marks;
            });
        }

        // ---- loft, rib/web, emboss (shared loft / rib / web / emboss kinds) ----

        private static object Need(string feature, object source, params string[] names)
        {
            return LoftWallCompatibility.Read(feature, source, Property, names);
        }

        private static object Maybe(object source, params string[] names)
        {
            return LoftWallCompatibility.Optional(source, Property, names);
        }

        /// <summary>An enum label from a late-bound value: the interop name when it maps, else the number.</summary>
        private static string Label(object value, string enumType)
        {
            if (value == null) return "";
            try { return EnumName(value, enumType); }
            catch (Exception) { return value.ToString(); }
        }

        private static int CountOf(object collection) { return Convert.ToInt32(Property(collection, "Count")); }

        private static bool IsTrue(object value)
        {
            return value != null && Convert.ToBoolean(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        private void RequireFreeCondition(string what, object holder)
        {
            object condition = Maybe(holder, "Condition", "EndCondition", "SectionCondition");
            if (condition == null) return;
            object kind = condition.GetType().IsEnum ? condition : (Maybe(condition, "ConditionType", "Type") ?? condition);
            LoftWallCompatibility.RequireFreeCondition("LoftFeature", what, Label(kind, "LoftConditionEnum"));
        }

        /// <summary>Sketch curves of a rail or center line (a Path, or a single sketch entity) on one planar sketch.</summary>
        private JObj ReadLoftPath(object item, string what)
        {
            List<SketchEntity> entities = new List<SketchEntity>();
            SketchEntity single = item as SketchEntity;
            if (single != null) entities.Add(single);
            else
            {
                int n = CountOf(item);
                for (int i = 1; i <= n; i++)
                {
                    SketchEntity e = Property(Indexed(item, i), "SketchEntity") as SketchEntity;
                    if (e == null) throw new UnsupportedException("LoftFeature: " + what + " has a non-sketch curve (model edge or 3D spline)");
                    entities.Add(e);
                }
            }
            SketchBuilder builder = null;
            List<string> curves = new List<string>();
            foreach (SketchEntity e in entities)
            {
                PlanarSketch plane = e.Parent as PlanarSketch;
                if (plane == null) throw new UnsupportedException("LoftFeature: " + what + " is on a non-planar sketch");
                SketchBuilder current = SketchFor(plane);
                if (builder != null && current != builder) throw new UnsupportedException("LoftFeature: " + what + " spans multiple sketches");
                builder = current;
                string key = KeyOf(e);
                string id = key == null ? null : current.Find(key);
                if (id == null) throw new UnsupportedException("LoftFeature: " + what + " curve is not an exact line, arc, or circle");
                curves.Add(id);
            }
            if (builder == null) throw new UnsupportedException("LoftFeature: " + what + " is empty");
            return LoftWallCompatibility.Rail(builder.Id, curves);
        }

        // What the documented API gives about a loft, whether or not the loft can be exported.
        private JObj LoftValues(PartFeature feature, bool suppressed)
        {
            return LoftSourceValues.Read(feature, new LoftSourceHost {
                EnumName = EnumName,
                Profile = delegate(object section) {
                    return _state.SourceSection(delegate(out SketchBuilder sb) {
                        return ReadSelectedProfile((Profile)section, out sb);
                    });
                },
                Path = ReadSourcePath,
                Curve = delegate(object entity) {
                    SketchEntity curve = entity as SketchEntity;
                    if (curve == null) throw new InvalidOperationException("the map point is not on a planar sketch curve");
                    return _state.SourceCurve(delegate { return SourceSketch(curve); },
                        delegate(SketchBuilder sb) { return SourceCurve(sb, curve); });
                },
                ResultNote = delegate {
                    if (suppressed) return "the loft is suppressed, so it has no result";
                    string later = ActiveFeatureAfter(feature);
                    return later == null ? null : later + " comes after the loft and may have changed its result;"
                        + " the end of part isn't moved to measure before it";
                }
            });
        }

        // The name of the first unsuppressed feature after this one, or null when there is none.
        private string ActiveFeatureAfter(PartFeature feature)
        {
            bool found = false;
            for (int i = 1; i <= _partDefinition.Features.Count; i++)
            {
                PartFeature other = _partDefinition.Features[i];
                if (found && !other.Suppressed) return other.Name;
                if (other.Name == feature.Name) found = true;
            }
            if (!found) throw new InvalidOperationException("the loft is not in the part's feature list");
            return null;
        }

        // A sketch with curves that can't be exported still gives the ones that can.
        private SketchBuilder SourceSketch(SketchEntity curve)
        {
            PlanarSketch planar = curve.Parent as PlanarSketch;
            if (planar == null) throw new InvalidOperationException("the curve is not on a planar sketch");
            bool before = _profileOnly;
            _profileOnly = true;
            try { return SketchFor(planar); }
            finally { _profileOnly = before; }
        }

        private static string SourceCurve(SketchBuilder sb, SketchEntity curve)
        {
            string key = KeyOf(curve);
            string id = key != null ? sb.Find(key)
                : sb.FindSpline(SketchCurveCompatibility.Read(curve, TypeName(curve.Type)));
            if (id == null) throw new InvalidOperationException("the curve is not in the exported sketch " + sb.Name);
            return id;
        }

        // LoftRails_Add.htm: a rail can be a Profile. Its entities may be pieces of longer sketch curves.
        private static string SourceCurve(SketchBuilder sb, ProfileEntity entity)
        {
            object curve = entity.Curve;
            if (curve == null) throw new InvalidOperationException("ProfileEntity.Curve is null");
            int code = (int)entity.CurveType;
            string id;
            if (code == 5254 || code == 5255 || code == 5256)
                id = sb.FindSpline(SketchCurveCompatibility.ReadProfile(curve, code, false));
            else
            {
                string type = EnumName(entity.CurveType, "Curve2dTypeEnum"), key;
                if (type == "kLineSegmentCurve2d")
                {
                    LineSegment2d line = (LineSegment2d)curve;
                    key = SketchBuilder.LineKey(line.StartPoint.X, line.StartPoint.Y, line.EndPoint.X, line.EndPoint.Y);
                }
                else if (type == "kCircularArcCurve2d")
                {
                    Arc2d arc = (Arc2d)curve;
                    key = SketchBuilder.ArcKey(arc.Center.X, arc.Center.Y, arc.Radius,
                        arc.StartPoint.X, arc.StartPoint.Y, arc.EndPoint.X, arc.EndPoint.Y);
                }
                else if (type == "kCircleCurve2d")
                {
                    Circle2d circle = (Circle2d)curve;
                    key = SketchBuilder.CircleKey(circle.Center.X, circle.Center.Y, circle.Radius);
                }
                else throw new InvalidOperationException("ProfileEntity.CurveType: " + type);
                id = sb.Find(key);
            }
            if (id == null) throw new InvalidOperationException("the path uses only a piece of a curve of " + sb.Name);
            return id;
        }

        private JObj ReadSourcePath(object item)
        {
            return _state.SourcePath(delegate(IList<string> curves) { return ReadSourceCurves(item, curves); });
        }

        private SketchBuilder ReadSourceCurves(object item, IList<string> curves)
        {
            SketchBuilder sb = null;
            Profile profile = item as Profile;
            if (profile != null && profile.Count != 1)
                throw new InvalidOperationException("the path has " + profile.Count + " separate parts");
            object entities = profile != null ? (object)profile[1] : item;
            int count = CountOf(entities);
            for (int i = 1; i <= count; i++)
            {
                object entry = Indexed(entities, i);
                SketchEntity entity = Property(entry, "SketchEntity") as SketchEntity;
                if (entity == null) throw new InvalidOperationException("the path has a curve that is not on a planar sketch");
                SketchBuilder current = SourceSketch(entity);
                if (sb != null && current != sb) throw new InvalidOperationException("the path uses more than one sketch");
                sb = current;
                curves.Add(profile != null ? SourceCurve(sb, (ProfileEntity)entry) : SourceCurve(sb, entity));
            }
            return sb;
        }

        private IList<Region> ReadSelectedProfile(Profile profile, out SketchBuilder sb)
        {
            PlanarSketch sk;
            IList<Region> regions;
            _profileOnly = true;
            try { regions = ReadProfile(profile, out sb, out sk); }
            finally { _profileOnly = false; }
            foreach (Region region in regions)
                if (region.Point == null) region.Point = ModelBuilder.InteriorPoint(region);
            return regions;
        }

        private static double LoftPointDistance(Point a, Point b)
        {
            double x = a.X - b.X, y = a.Y - b.Y, z = a.Z - b.Z;
            return Math.Sqrt(x * x + y * y + z * z);
        }

        private JArr ReadLoftConnectors(object source, IList<Profile> profiles)
        {
            if (source == null || CountOf(source) == 0) return null;
            JArr result = new JArr();
            for (int i = 1; i <= CountOf(source); i++)
            {
                MapPointCurve map = (MapPointCurve)Indexed(source, i);
                if (map.PointCount != profiles.Count)
                    throw new UnsupportedException("LoftFeature: MapPointCurve " + i + " PointCount differs from Sections.Count");
                JArr connector = new JArr();
                for (int j = 1; j <= profiles.Count; j++)
                {
                    Profile profile = profiles[j - 1];
                    PlanarSketch sketch = profile.Parent as PlanarSketch;
                    Point point = map.GetPositionPoint(j);
                    JObj anchor = null;
                    foreach (ProfilePath path in profile)
                        foreach (ProfileEntity entity in path)
                        {
                            SketchLine line = entity.SketchEntity as SketchLine;
                            if (line == null) continue;
                            double a = LoftPointDistance(point, sketch.SketchToModelSpace(line.StartSketchPoint.Geometry));
                            double b = LoftPointDistance(point, sketch.SketchToModelSpace(line.EndSketchPoint.Geometry));
                            if (a > 1e-8 && b > 1e-8) continue;
                            anchor = LoftWallCompatibility.EndpointConnector(SketchFor(sketch).Find(KeyOf((SketchEntity)line)), a, b);
                            break;
                        }
                    if (anchor == null)
                        throw new UnsupportedException("LoftFeature: MapPointCurve " + i + " section " + j + " is not an exported profile line endpoint (interior, arc, spline, and 3D map points have no verified parameter mapping)");
                    connector.Add(anchor);
                }
                result.Add(connector);
            }
            return result;
        }

        private JObj ReadLoft(PartFeature f, string name, bool suppressed)
        {
            object definition = Property(f, "Definition");
            LoftWallCompatibility.RegularLoftOptions(
                Label(Property(definition, "LoftType"), "LoftTypeEnum"),
                Label(Property(definition, "FirstSectionCondition"), "LoftConditionEnum"),
                Label(Property(definition, "LastSectionCondition"), "LoftConditionEnum"),
                Convert.ToBoolean(Property(definition, "Closed")),
                null, Property(definition, "Centerline"));
            string mergeNote = LoftWallCompatibility.MergeTangentFacesNote(name, Convert.ToBoolean(Property(definition, "MergeTangentFaces")));
            object sections = Property(definition, "Sections");
            int count = CountOf(sections);
            List<JObj> outSections = new List<JObj>();
            List<Profile> profiles = new List<Profile>();
            List<int> sectionEdges = new List<int>();
            for (int i = 1; i <= count; i++)
            {
                object section = Indexed(sections, i);
                Profile profile = section as Profile;
                if (profile == null) throw new UnsupportedException("LoftFeature: section " + i + " is a point, face, or edge section, not a sketch profile");
                profiles.Add(profile);
                int edges = 0;
                foreach (ProfilePath path in profile) edges += path.Count;
                sectionEdges.Add(edges);
                SketchBuilder sb;
                IList<Region> regions = ReadSelectedProfile(profile, out sb);
                outSections.Add(LoftWallCompatibility.Section(sb.Id, ModelBuilder.Profiles(regions)));
            }
            LoftWallCompatibility.RequireMatchingSectionEdges(sectionEdges);
            List<JObj> rails = new List<JObj>();
            object sourceRails = Property(definition, "LoftRails");
            for (int i = 1; i <= CountOf(sourceRails); i++)
            {
                object rail = Indexed(sourceRails, i);
                if (Convert.ToBoolean(Property(rail, "HasConditions")))
                    LoftWallCompatibility.RequireFreeCondition("LoftFeature", "rail " + i, Label(Property(rail, "Condition"), "LoftConditionEnum"));
                rails.Add(ReadLoftPath(Property(rail, "Rail"), "rail " + i));
            }
            if (Label(Property(definition, "LoftType"), "LoftTypeEnum") == "kLoftWithRails" && rails.Count == 0)
                throw new UnsupportedException("LoftFeature: kLoftWithRails has no rails");
            JArr connectors = ReadLoftConnectors(Property(definition, "MapPointCurves"), profiles);
            JObj item = LoftWallCompatibility.Loft(_ctx.NextId(), name, suppressed, outSections,
                rails, null, false,
                Operation((PartFeatureOperationEnum)Convert.ToInt32(Property(definition, "Operation"))));
            if (connectors != null) item.Add("connectors", connectors);
            if (mergeNote != null) _ctx.Warn(mergeNote);
            if (!suppressed) _hasBody = true;
            return item;
        }

        private JObj ReadRib(PartFeature f, string name, bool suppressed)
        {
            Profile profile = Need("RibFeature", f, "Profile") as Profile;
            if (profile == null) throw new UnsupportedException("RibFeature: Profile is not a sketch profile");
            PlanarSketch planar = profile.Parent as PlanarSketch;
            if (planar == null) throw new UnsupportedException("RibFeature: Profile is not on a planar sketch");
            CheckBooleanBodyScope("join");
            _profileOnly = true;
            SketchBuilder sb;
            try { sb = SketchFor(planar); }
            finally { _profileOnly = false; }
            List<string> curves = new List<string>();
            List<PathCurve> drawn = new List<PathCurve>();
            for (int p = 1; p <= profile.Count; p++)
            {
                ProfilePath path = profile[p];
                if (profile.Count > 1 && path.Count != 1)
                    throw new UnsupportedException("RibFeature: Profile has several paths and path " + p + " has " + path.Count + " curves; SolidCraft gives each curve of a web a wall of its own");
                for (int i = 1; i <= path.Count; i++)
                {
                    SketchEntity e = path[i].SketchEntity;
                    if (!(e is SketchLine || e is SketchArc)) throw new UnsupportedException("RibFeature: a profile curve is not an exact line or arc");
                    curves.Add(SourceCurve(sb, path[i]));
                    drawn.Add(FlatCurve(e, planar));
                }
            }
            object operation = Maybe(f, "Operation");
            if (operation != null && Label(operation, "PartFeatureOperationEnum") != "kJoinOperation")
                throw new UnsupportedException("RibFeature: Operation " + Label(operation, "PartFeatureOperationEnum") + " has no exact mapping");
            bool separate = profile.Count > 1 || (curves.Count == 1 && IsTrue(Need("RibFeature", f, "IsWeb", "Web", "IsWebFeature")));
            double thickness = ParameterValue(Need("RibFeature", f, "Thickness", "RibThickness"));
            string side = Label(Need("RibFeature", f, "ThicknessDirection"), "PartFeatureExtentDirectionEnum");
            if (side != "kSymmetricExtentDirection")
                throw new UnsupportedException("RibFeature: ThicknessDirection " + side + " puts the thickness on one side of the sketch; SolidCraft always centers it");
            string extentType = Label(Need("RibFeature", f, "ExtentType"), "PartFeatureExtentEnum");
            double? depth = null;
            if (extentType == "kDistanceExtent")
                depth = ParameterValue(Need("RibFeature", Need("RibFeature", f, "Extent"), "Distance"));
            else if (extentType != "kToNextExtent")
                throw new UnsupportedException("RibFeature: ExtentType " + extentType + " has no exact mapping");
            bool normal = !IsTrue(Need("RibFeature", f, "ParallelToSketchPlane", "IsParallelToSketchPlane", "ParallelToSketch"));
            bool extend = IsTrue(Need("RibFeature", f, "ExtendProfile", "ExtendProfileToBody", "Extend"));
            // Draft, its hold, and bosses show in the finished faces, whatever names this release reads them by.
            List<FaceRecord> faces = EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(false); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, delegate { return FaceRecords(f.Faces); });
            RibShape shape = SolidFeatureCompatibility.RibWalls(normal, thickness,
                Coordinates(planar.SketchToModelSpace(_tg.CreatePoint2d(0, 0))), SketchNormal(planar), drawn, faces);
            JObj item = SolidFeatureCompatibility.Rib(_ctx.NextId(), name, suppressed, sb.Id, curves, separate, shape, depth, normal, extend);
            if (!suppressed) _hasBody = true;
            return item;
        }

        // These surfaces' members have not been read here before. A face whose size can't be read stays "other".
        private static void Surface(FaceRecord record, string kind, object surface, string point, string radius, string second)
        {
            try
            {
                double[] at = Coordinates((Point)Property(surface, point));
                double[] axis = kind == "sphere" ? null : Coordinates((UnitVector)Property(surface, "AxisVector"));
                double size = Convert.ToDouble(Property(surface, radius));
                double other = second == null ? 0 : Convert.ToDouble(Property(surface, second));
                record.Point = at; record.Direction = axis; record.Radius = size; record.Second = other;
                record.Kind = kind;
            }
            catch (Exception) { record.Kind = "other"; }
        }

        // Faces with their exact surfaces. One with any other surface is still listed, as "other".
        private static List<FaceRecord> FaceRecords(System.Collections.IEnumerable faces)
        {
            var records = new List<FaceRecord>();
            foreach (Face face in faces)
            {
                var record = new FaceRecord { Kind = "other", Body = face.SurfaceBody.Name, On = Coordinates(face.PointOnFace),
                    Area = face.Evaluator.Area };
                foreach (Vertex vertex in face.Vertices) record.Corners.Add(Coordinates(vertex.Point));
                object surface = face.Geometry;
                Plane plane = surface as Plane;
                Cylinder cylinder = surface as Cylinder;
                if (plane != null)
                {
                    record.Kind = "plane";
                    record.Point = Coordinates(plane.RootPoint);
                    double[] n = Coordinates(plane.Normal);
                    record.Direction = face.IsParamReversed ? Geo.Negate(n) : n;
                }
                else if (cylinder != null)
                {
                    record.Kind = "cylinder";
                    record.Point = Coordinates(cylinder.BasePoint);
                    record.Direction = Coordinates(cylinder.AxisVector);
                    record.Radius = cylinder.Radius;
                }
                else if (surface is Cone) Surface(record, "cone", surface, "BasePoint", "Radius", "HalfAngle");
                else if (surface is Sphere) Surface(record, "sphere", surface, "CenterPoint", "Radius", null);
                else if (surface is Torus) Surface(record, "torus", surface, "CenterPoint", "MajorRadius", "MinorRadius");
                records.Add(record);
            }
            return records;
        }

        private JObj ReadEmboss(PartFeature f, string name, bool suppressed)
        {
            Profile profile = Need("EmbossFeature", f, "Profile") as Profile;
            string type = Label(Need("EmbossFeature", f, "EmbossType", "Type"), "EmbossTypeEnum");
            string mode = LoftWallCompatibility.EmbossMode(type);
            object wrap = Maybe(f, "WrapFace", "Wrap", "IsWrapped");
            if (wrap != null && !(wrap is bool && !(bool)wrap))
                throw new UnsupportedException("EmbossFeature: wrapped emboss (WrapFace/Wrap/IsWrapped present) has no exact mapping");
            double depth = ParameterValue(Need("EmbossFeature", f, "Depth", "EmbossDepth"));
            object face = Need("EmbossFeature", f, "Face", "FromFace", "EmbossFace");
            string surface = Label(Property(face, "SurfaceType"), "SurfaceTypeEnum");
            if (surface != "kPlaneSurface") throw new UnsupportedException("EmbossFeature: face SurfaceType " + surface + " is not planar");
            object point = Need("EmbossFeature", face, "PointOnFace");
            double[] faceCm = { Convert.ToDouble(Property(point, "X")), Convert.ToDouble(Property(point, "Y")), Convert.ToDouble(Property(point, "Z")) };
            SketchBuilder sb;
            IList<Region> regions = ReadSelectedProfile(profile, out sb);
            List<IList<string>> profiles = new List<IList<string>>();
            foreach (Region region in regions)
            {
                if (region.Loops.Count != 1) throw new UnsupportedException("EmbossFeature: a profile region with islands has no exact mapping");
                profiles.Add(region.Loops[0].Curves);
            }
            JObj item = LoftWallCompatibility.Emboss(_ctx.NextId(), name, suppressed, sb.Id, profiles, faceCm, depth, mode);
            LoftWallCompatibility.EmbossReversed(item, regions);
            if (!suppressed) _hasBody = true;
            return item;
        }

        private JObj ReadRevolve(RevolveFeature f, string name, bool suppressed)
        {
            Profile profile = f.Profile;
            SketchBuilder sb; PlanarSketch sk;
            bool surface = (int)f.Operation == 20484;
            IList<Region> regions = null;
            List<string> curves = null;
            string op = null;
            if (surface) curves = SurfaceCurves(profile, out sb, out sk);
            else
            {
                _profileOnly = true;
                // f.Profile enumerates only the feature-selected ProfilePaths.
                try { regions = ReadProfile(profile, out sb, out sk); }
                finally { _profileOnly = false; }
                foreach (Region region in regions)
                    if (region.Point == null) region.Point = ModelBuilder.InteriorPoint(region);
                op = Operation(f.Operation);
            }
            SketchLine axis = f.AxisEntity as SketchLine;
            if (axis == null) throw new UnsupportedException("the revolve axis is not a sketch line");
            PlanarSketch axisSketch = axis.Parent as PlanarSketch;
            if (axisSketch == null || axisSketch.Name != sk.Name)
                throw new UnsupportedException("the revolve axis is not in the profile sketch");
            LineSegment2d axisGeometry = axis.Geometry;
            if (axisGeometry == null) throw new UnsupportedException("SketchLine.Geometry: null revolve axis");
            Point2d a = axisGeometry.StartPoint, b = axisGeometry.EndPoint;
            string axisId = sb.Find(SketchBuilder.LineKey(a.X, a.Y, b.X, b.Y));
            if (axisId == null) throw new UnsupportedException("the revolve axis is not a line of the profile's sketch");
            double angle, second = 0;
            bool symmetric = false;
            if (f.ExtentType == PartFeatureExtentEnum.kFullSweepExtent) angle = 2 * Math.PI;
            else if (f.ExtentType == PartFeatureExtentEnum.kAngleExtent)
            {
                AngleExtent extent = (AngleExtent)f.Extent;
                if (extent == null) throw new UnsupportedException("RevolveFeature.Extent: null angle extent");
                string direction = EnumName(extent.Direction, "PartFeatureExtentDirectionEnum");
                symmetric = direction == "kSymmetricExtentDirection";
                if (!symmetric && direction != "kPositiveExtentDirection" && direction != "kNegativeExtentDirection")
                    throw new UnsupportedException("RevolveFeature: Extent.Direction " + direction);
                angle = PathCompatibility.RevolveAngle(ParameterValue(extent.Angle), direction);
                if (f.IsTwoDirectional)
                {
                    if (f.ExtentTwoType != PartFeatureExtentEnum.kAngleExtent)
                        throw new UnsupportedException("RevolveFeature.ExtentTwoType: " + f.ExtentTwoType);
                    if (symmetric) throw new UnsupportedException("RevolveFeature: symmetric extent with ExtentTwo");
                    AngleExtent extentTwo = (AngleExtent)f.ExtentTwo;
                    if (extentTwo == null) throw new UnsupportedException("RevolveFeature.ExtentTwo: null angle extent");
                    string directionTwo = EnumName(extentTwo.Direction, "PartFeatureExtentDirectionEnum");
                    if (directionTwo != (angle < 0 ? "kPositiveExtentDirection" : "kNegativeExtentDirection"))
                        throw new UnsupportedException("RevolveFeature: ExtentTwo.Direction " + directionTwo);
                    second = ParameterValue(extentTwo.Angle);
                    if (angle < 0) second = -second;
                }
            }
            else throw new UnsupportedException("RevolveFeature: ExtentType " + f.ExtentType + ": to/from face extents lack an exact angular boundary mapping");
            if (InventorNormalFlipped(sk)) throw new UnsupportedException("a revolve on a sketch whose normal is flipped");
            if (surface)
            {
                try
                {
                    JObj sheet = PathCompatibility.RevolveAngles(
                        SurfaceCompatibility.Revolve(_ctx.NextId(), name, suppressed, sb.Id, curves, axisId, angle), angle, second, symmetric);
                    if (!suppressed) NameNewBody(f, sheet);
                    return sheet;
                }
                catch (InvalidOperationException ex) { throw new UnsupportedException(ex.Message); }
            }
            JObj item = PathCompatibility.RevolveAngles(
                ModelBuilder.Revolve(_ctx.NextId(), name, suppressed, sb.Id, regions, axisId, angle, op),
                angle, second, symmetric);
            if (!suppressed) _hasBody = true;
            return item;
        }

        private JObj ReadFillet(FilletFeature f, string name, bool suppressed)
        {
            var failures = new List<string>();
            // Inventor 2016 cannot dispatch GetEndOfPartPosition. The exporter reads
            // the complete history; restore the marker to the bottom in finally.
            {
                // A restoration failure must escape: do not continue exporting a modified history.
                bool restored = false;
                try { return EdgeCompatibility.WithRollback(delegate {
                    EdgeRead("Fillet", "SetEndOfPart(true) (rollback)", delegate { f.SetEndOfPart(true); return true; });
                }, delegate {
                    EdgeRead("Fillet", "SetEndOfPartToTopOrBottom(false) (restore bottom)", delegate {
                        _partDefinition.SetEndOfPartToTopOrBottom(false);
                        return true;
                    });
                    restored = true;
                }, delegate {
                    return ReadFilletVariant(f, name, suppressed);
                }); }
                catch (Exception ex)
                {
                    if (!restored) throw;
                    failures.Add(ex.Message);
                }
            }
            // Feature input edges are safe only for a single constant-radius set.
            try
            {
                FilletDefinition fd = EdgeRead("Fillet", "FilletDefinition (input fallback)", delegate { return f.FilletDefinition; });
                int count = EdgeRead("Fillet", "EdgeSetCount (input fallback)", delegate { return fd.EdgeSetCount; });
                if (count != 1) throw new UnsupportedException("FilletFeature.Edges fallback requires one constant-radius EdgeSet");
                var es = EdgeRead("Fillet", "EdgeSetItem[1] (input fallback)", delegate { return fd.EdgeSetItem[1]; }) as FilletConstantRadiusEdgeSet;
                if (es == null) throw new UnsupportedException("Fillet EdgeSetItem[1]: variable radius input fallback unsupported");
                var edges = EdgeRead("Fillet", "FilletFeature.Edges (input fallback)", delegate { return (EdgeCollection)Property(f, "Edges"); });
                var points = new List<double[]>();
                int n = EdgeRead("Fillet", "FilletFeature.Edges.Count (input fallback)", delegate { return edges.Count; });
                for (int i = 1; i <= n; i++)
                    points.Add(EdgeRead("Fillet", "FilletFeature.Edges.PointOnEdge (input fallback)", delegate { return PointOn((Edge)edges[i]); }));
                double radius = EdgeRead("Fillet", "EdgeSet.Radius.Value (input fallback)", delegate { return (double)es.Radius.Value; });
                foreach (string failure in failures) _ctx.Warn(name + ": " + failure);
                return FilletCompatibility.Setbacks(ModelBuilder.Fillet(_ctx.NextId(), name, suppressed,
                    new List<KeyValuePair<double, List<double[]>>> { new KeyValuePair<double, List<double[]>>(radius, points) }),
                    FilletCompatibility.SetbackVertices(fd), FilletPoint);
            }
            catch (Exception ex)
            {
                throw new UnsupportedException(string.Join("; ", failures) + "; " + ex.Message +
                    "; FilletFeature.Faces fallback refused: generated face boundaries do not identify consumed input edges exactly");
            }
        }

        // The solid body an edge belongs to (by Inventor name), or null when unreadable.
        private static string EdgeOwnerBody(Edge edge)
        {
            try { return edge.Faces[1].SurfaceBody.Name; }
            catch (Exception) { return null; }
        }

        private static double[] FilletPoint(object value)
        {
            var vertex = value as Vertex;
            Point p = vertex != null ? vertex.Point : value as Point;
            if (p == null) throw new UnsupportedException("Fillet: input vertex/point is not readable");
            return new[] { p.X, p.Y, p.Z };
        }

        private JObj ReadFilletVariant(FilletFeature f, string name, bool suppressed)
        {
            FilletDefinition fd = EdgeRead("Fillet", "FilletDefinition", delegate { return f.FilletDefinition; });
            if (fd.FilletType != FilletTypeEnum.kEdgeFillet)
                throw new UnsupportedException("FilletDefinition.FilletType=" + fd.FilletType +
                    ": face/full-round fillet has no verified exact input edge-list mapping");
            var sets = new List<KeyValuePair<double, List<double[]>>>();
            JObj variable = null;
            var ownerBodies = new List<string>();
            int n = fd.EdgeSetCount;
            for (int i = 1; i <= n; i++)
            {
                object set = fd.EdgeSetItem[i];
                var constant = set as FilletConstantRadiusEdgeSet;
                var typedVariable = set as FilletVariableRadiusEdgeSet;
                object edges = constant != null ? (object)constant.Edges
                    : typedVariable != null ? (object)typedVariable.Edges
                    : FilletCompatibility.Read(set, "Edges", "InputEdges", "EdgeCollection");
                var points = new List<double[]>();
                for (int k = 1; k <= FilletCompatibility.Count(edges); k++)
                {
                    var edge = FilletCompatibility.Item(edges, k) as Edge;
                    if (edge == null) throw new UnsupportedException("Fillet: selected input is not an Edge");
                    points.Add(PointOn(edge));
                    string owner = EdgeOwnerBody(edge);
                    if (owner != null && !ownerBodies.Contains(owner)) ownerBodies.Add(owner);
                }
                if (constant != null)
                    sets.Add(new KeyValuePair<double, List<double[]>>((double)constant.Radius.Value, points));
                else
                {
                    if (n != 1) throw new UnsupportedException("Variable-radius fillet: mixed/multiple edge sets");
                    if (typedVariable != null)
                    {
                        // Typed read: late-bound IntermediateRadii does not exist in 2016.
                        string continuity = typedVariable.ContinuityType.ToString();
                        if (continuity.IndexOf("Tangent", StringComparison.OrdinalIgnoreCase) < 0)
                            throw new UnsupportedException("Variable-radius fillet: continuity " + continuity + " is not tangent and has no exact replay mapping");
                        var edge1 = FilletCompatibility.Item(edges, 1) as Edge;
                        if (edge1 == null) throw new UnsupportedException("Fillet: selected input is not an Edge");
                        variable = FilletCompatibility.VariableEnds(_ctx.NextId(), name, suppressed,
                            typedVariable.IntermediateRadiusCount,
                            Convert.ToDouble(typedVariable.StartRadius.Value),
                            Convert.ToDouble(typedVariable.EndRadius.Value),
                            FilletPoint(edge1.StartVertex), points);
                        continue;
                    }
                    variable = FilletCompatibility.Variable(_ctx.NextId(), name, suppressed, set, points, FilletPoint);
                }
            }
            JObj result = variable ?? ModelBuilder.Fillet(_ctx.NextId(), name, suppressed, sets);
            if (ownerBodies.Count == 1 && _namedBodies.Contains(ownerBodies[0])) result.Add("body", ownerBodies[0]);
            else if (ownerBodies.Count > 1)
                throw new UnsupportedException("Fillet: the selected edges lie on " + ownerBodies.Count + " bodies (" + string.Join(", ", ownerBodies.ToArray()) + ")");
            // Missing metadata must not silently turn a setback into a plain fillet.
            object setbacks = FilletCompatibility.SetbackVertices(fd);
            return FilletCompatibility.Setbacks(result, setbacks, FilletPoint);
        }

        /// <summary>A point on an edge: Inventor's own pick point, else the middle of the curve, else its start vertex.</summary>
        private static double[] PointOn(Edge e)
        {
            try
            {
                Point p = e.PointOnEdge;
                return new double[] { p.X, p.Y, p.Z };
            }
            catch (Exception) { }
            try
            {
                CurveEvaluator ev = e.Evaluator;
                double lo, hi;
                ev.GetParamExtents(out lo, out hi);
                double[] param = new double[] { (lo + hi) / 2 };
                double[] pt = new double[3];
                ev.GetPointAtParam(ref param, ref pt);
                return pt;
            }
            catch (Exception) { }
            throw new UnsupportedException("an interior edge pick point could not be read; a vertex is ambiguous");
        }

        private JObj ReadHole(HoleFeature f, string name, bool suppressed)
        {
            if (f.PlacementType != HolePlacementTypeEnum.kSketchPlacementType) throw new UnsupportedException("HoleFeature.PlacementType " + f.PlacementType + ": linear, concentric, and on-point placement require an evaluated entry plane; only sketch placement is supported");
            PlanarSketch sk = f.Sketch;
            string holeType;
            switch (f.HoleType)
            {
                case HoleTypeEnum.kDrilledHole: holeType = "simple"; break;
                case HoleTypeEnum.kCounterBoreHole: holeType = "counterbore"; break;
                case HoleTypeEnum.kCounterSinkHole: holeType = "countersink"; break;
                default:
                    if (f.HoleType.ToString() == "kSpotFaceHole") holeType = "counterbore";
                    else throw new UnsupportedException("HoleFeature.HoleType " + f.HoleType);
                    break;
            }
            CheckBooleanBodyScope("cut");
            if (f.Tapped) throw new UnsupportedException("a tapped hole requires thread geometry that is not translated");

            List<double[]> positions = new List<double[]>();
            foreach (object o in f.HoleCenterPoints)
            {
                SketchPoint sp = o as SketchPoint;
                if (sp == null) throw new UnsupportedException("a hole center that is not a sketch point");
                Point p = sp.Geometry3d;
                positions.Add(new double[] { p.X, p.Y, p.Z });
            }
            double[] normal = SketchNormal(sk);
            if (InventorNormalFlipped(sk)) normal = Geo.Negate(normal);
            string dir;
            JObj extent;
            if (f.ExtentType == PartFeatureExtentEnum.kThroughAllExtent)
            {
                dir = Direction(((ThroughAllExtent)f.Extent).Direction);
                extent = new JObj().Add("type", "through_all");
            }
            else if (f.ExtentType == PartFeatureExtentEnum.kDistanceExtent)
            {
                DistanceExtent de = (DistanceExtent)f.Extent;
                dir = Direction(de.Direction);
                extent = new JObj().Add("type", "distance").Add("distance_mm", Units.CmToMm(Math.Abs((double)de.Distance.Value)));
            }
            else throw new UnsupportedException("the hole extent type " + f.ExtentType + " is not supported");
            if (dir == "symmetric") throw new UnsupportedException("a symmetric hole");
            // For a hole, Inventor's positive direction runs into the material, against the sketch normal that points out of the face.
            double[] direction = dir == "positive" ? Geo.Negate(normal) : normal;

            double cbd = 0, cbh = 0, csd = 0, csa = 0;
            if (holeType == "counterbore")
            {
                if (f.HoleType.ToString() == "kSpotFaceHole")
                {
                    try
                    {
                        cbd = Convert.ToDouble(HoleCompatibility.Read(HoleCompatibility.Read(f, "SpotFaceDiameter", "CBoreDiameter"), "Value"));
                        cbh = Convert.ToDouble(HoleCompatibility.Read(HoleCompatibility.Read(f, "SpotFaceDepth", "CBoreDepth"), "Value"));
                    }
                    catch (Exception ex) { throw new UnsupportedException(ex.Message); }
                }
                else { cbd = (double)f.CBoreDiameter.Value; cbh = (double)f.CBoreDepth.Value; }
            }
            if (holeType == "countersink") { csd = (double)f.CSinkDiameter.Value; csa = (double)f.CSinkAngle.Value; }
            JObj hole = ModelBuilder.Hole(_ctx.NextId(), name, suppressed, holeType, positions, direction, (double)f.HoleDiameter.Value, extent, cbd, cbh, csd, csa);
            if (f.ExtentType == PartFeatureExtentEnum.kDistanceExtent)
            {
                try { hole.Add("tip_angle_deg", HoleCompatibility.TipAngleDegrees(f, holeType)); }
                catch (Exception ex) { throw new UnsupportedException(ex.Message); }
            }
            return hole;
        }

        // ---- parameters, bodies, work geometry ----

        private void ReadParameters(PartComponentDefinition def, JArr outList)
        {
            foreach (UserParameter p in def.Parameters.UserParameters)
            {
                outList.Add(ModelBuilder.Parameter(p.Name, "user", p.Expression, (string)p.get_Units(), (double)p.Value, p.Comment));
            }
            foreach (ModelParameter p in def.Parameters.ModelParameters)
            {
                outList.Add(ModelBuilder.Parameter(p.Name, "model", p.Expression, (string)p.get_Units(), (double)p.Value, p.Comment));
            }
        }

        private void ReadBodies(PartComponentDefinition def, JArr outList)
        {
            int solids = 0;
            foreach (SurfaceBody body in def.SurfaceBodies) if (body.IsSolid) solids++;
            foreach (SurfaceBody body in def.SurfaceBodies)
            {
                if (!body.IsSolid) continue;
                double area = 0;
                foreach (Face face in body.Faces) area += face.Evaluator.Area;
                double volume = body.get_Volume(0.000001);
                // SurfaceBody has no center-of-mass API. The part's center is the body's only when
                // the part has one solid body, and its volume is that body's volume.
                double[] center = solids == 1 ? SingleBodyCenter(def, volume) : null;
                outList.Add(ModelBuilder.Body(body.Name, volume, area, center).Add("visible", body.Visible));
            }
        }

        /// <summary>The part's center of mass in cm, or null when Inventor cannot state it for this one body.</summary>
        private double[] SingleBodyCenter(PartComponentDefinition def, double volume)
        {
            try
            {
                MassProperties mass = def.MassProperties;
                try { mass.Accuracy = MassPropertiesAccuracyEnum.k_VeryHigh; } catch (Exception) { }
                if (Math.Abs(mass.Volume - volume) > 1e-4 * Math.Abs(volume)) return null; // overridden or not this body
                Point c = mass.CenterOfMass;
                return new double[] { c.X, c.Y, c.Z };
            }
            catch (Exception ex)
            {
                _ctx.Warn("center of mass could not be read: " + ex.Message);
                return null;
            }
        }

        private void ReadWorkGeometry(PartComponentDefinition def, JArr outList)
        {
            foreach (WorkPlane w in def.WorkPlanes)
            {
                try
                {
                    Plane p = WorkPlaneGeometry(w);
                    outList.Add(ModelBuilder.WorkGeometry("work_plane", w.Name, false,
                        new double[] { p.RootPoint.X, p.RootPoint.Y, p.RootPoint.Z }, new double[] { p.Normal.X, p.Normal.Y, p.Normal.Z }));
                }
                catch (Exception ex) { _ctx.Warn(w.Name + ": " + ex.Message); }
            }
            foreach (WorkAxis w in def.WorkAxes)
            {
                try
                {
                    Line l = WorkAxisGeometry(w);
                    outList.Add(ModelBuilder.WorkGeometry("work_axis", w.Name, false,
                        new double[] { l.RootPoint.X, l.RootPoint.Y, l.RootPoint.Z }, new double[] { l.Direction.X, l.Direction.Y, l.Direction.Z }));
                }
                catch (Exception ex) { _ctx.Warn(w.Name + ": " + ex.Message); }
            }
            foreach (WorkPoint w in def.WorkPoints)
            {
                try
                {
                    Point p = WorkPointGeometry(w);
                    outList.Add(ModelBuilder.WorkGeometry("work_point", w.Name, false, new double[] { p.X, p.Y, p.Z }, null));
                }
                catch (Exception ex) { _ctx.Warn(w.Name + ": " + ex.Message); }
            }
        }
    }

    public sealed class UnsupportedException : Exception
    {
        public UnsupportedException(string message) : base(message) { }
    }
}
