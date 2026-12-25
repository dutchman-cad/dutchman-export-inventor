using System;
using System.Collections.Generic;
using Inventor;

namespace Dutchman.Export.Inv
{
    // Sheet metal read from the finished faces. Inventor's names for bend positions, height datums, and widths
    // aren't trusted here: the faces a feature leaves say where its bends start and how long its walls are.
    // Everything that decides is in addin/core (SheetSection, SheetPanels, SheetSteps, SheetFoldLine, SheetOutline,
    // SheetCut) and tested there. Members that no earlier code of this add-in used are read late-bound, so a wrong
    // name refuses the feature instead of breaking the build. docs/inventor-sheet-measuring.md lists them.
    public sealed partial class Extractor
    {
        private readonly SheetPanels _sheet = new SheetPanels();
        // Features that became several steps: a pattern of the name would repeat only one of them.
        private readonly HashSet<string> _severalSteps = new HashSet<string>();

        // The bend relief of the part's sheet-metal style, for the first face's rule.
        private JObj _styleRelief;

        // The style's name and relief go on the rule. Its corner relief stays an observation: SolidCraft measures one differently.
        private void ReadStyle(SheetMetalComponentDefinition sheet, JObj item)
        {
            Func<object> style = delegate { return SheetSetting(sheet, "ActiveSheetMetalStyle"); };
            try
            {
                string name = Convert.ToString(Property(style(), "Name"), System.Globalization.CultureInfo.InvariantCulture);
                if (!String.IsNullOrEmpty(name)) item.Add("rule_name", name);
            }
            catch (Exception ex) { _ctx.Warn("the sheet-metal style's name could not be read: " + ex.Message); }
            try
            {
                _styleRelief = SheetRules.Relief((string)ReliefSetting(sheet, style(), "relief_shape"),
                    delegate { return SheetLengthMm(sheet, Property(style(), "BendReliefWidth")); },
                    delegate { return SheetLengthMm(sheet, Property(style(), "BendReliefDepth")); });
            }
            catch (Exception ex) { _ctx.Warn("the sheet-metal style's bend relief could not be read: " + ex.Message); }
            SourceValues values = SourceValues.OnReplayedFeature();
            values.Read("style.corner_relief_shape", delegate { return EnumName(SheetSetting(style(), "CornerReliefShape"), "CornerReliefShapeEnum"); });
            values.Read("style.corner_relief_mm", delegate { return SheetLengthMm(sheet, SheetSetting(style(), "CornerReliefSize")); });
            item.Add("source_values", values.Build());
        }

        // ---- reading faces ----

        private static double[] MmPoint(Point p) { return new[] { p.X * 10, p.Y * 10, p.Z * 10 }; }

        private static SheetPlane ReadPlaneFace(Face face)
        {
            Plane plane = face.Geometry as Plane;
            if (plane == null) return null;
            var found = new SheetPlane { Point = MmPoint(plane.RootPoint), Normal = Coordinates(plane.Normal) };
            foreach (Vertex vertex in face.Vertices) found.Vertices.Add(MmPoint(vertex.Point));
            foreach (Edge edge in face.Edges)
            {
                LineSegment line = edge.Geometry as LineSegment;
                if (line == null) found.Straight = false;
                else found.Segments.Add(new[] { MmPoint(line.StartPoint), MmPoint(line.EndPoint) });
            }
            return found;
        }

        private static SheetCylinder ReadCylinderFace(Face face)
        {
            Cylinder cylinder = face.Geometry as Cylinder;
            if (cylinder == null) return null;
            var found = new SheetCylinder { Point = MmPoint(cylinder.BasePoint), Axis = Coordinates(cylinder.AxisVector),
                Radius = cylinder.Radius * 10, Inside = MmPoint(face.PointOnFace) };
            foreach (Vertex vertex in face.Vertices) found.Vertices.Add(MmPoint(vertex.Point));
            foreach (Edge edge in face.Edges)
            {
                object geometry = edge.Geometry;
                if (geometry is LineSegment || geometry is Arc3d) continue;
                try
                {
                    if (EnumName(Property(edge, "GeometryType"), "CurveTypeEnum") != "kCircleCurve") throw new InvalidOperationException("not a circle");
                    found.Rims.Add(MmPoint((Point)Property(geometry, "Center")));
                }
                catch (Exception) { found.Square = false; }
            }
            return found;
        }

        private static void AddFaces(SheetFaces found, object faces)
        {
            foreach (object item in (System.Collections.IEnumerable)faces)
            {
                Face face = (Face)item;
                SheetPlane plane = ReadPlaneFace(face);
                SheetCylinder cylinder = plane == null ? ReadCylinderFace(face) : null;
                if (plane != null) found.Add(plane);
                else if (cylinder != null) found.Add(cylinder);
                else found.Others++;
            }
        }

        private T BeforeFeature<T>(PartFeature f, Func<T> read)
        {
            return EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(true); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, read);
        }

        private T AfterFeature<T>(PartFeature f, Func<T> read)
        {
            return EdgeCompatibility.WithRollback(delegate { f.SetEndOfPart(false); },
                delegate { _partDefinition.SetEndOfPartToTopOrBottom(false); }, read);
        }

        // The feature's own faces as it left them. A face feature's bend can be a feature of its own.
        private SheetFaces MadeFaces(PartFeature f)
        {
            return AfterFeature(f, delegate {
                var found = new SheetFaces();
                AddFaces(found, f.Faces);
                FaceFeature face = f as FaceFeature;
                if (face != null && face.BendFeature != null) AddFaces(found, Property(face.BendFeature, "Faces"));
                return found;
            });
        }

        // Every face of the part's solids, at the history position that is current.
        private SheetFaces BodyFaces()
        {
            var found = new SheetFaces();
            foreach (SurfaceBody body in _partDefinition.SurfaceBodies) if (body.IsSolid) AddFaces(found, body.Faces);
            return found;
        }

        private static SheetEdge ReadSheetEdge(Edge edge)
        {
            LineSegment line = edge.Geometry as LineSegment;
            if (line == null) throw new InvalidOperationException("a curved attachment edge");
            var found = new SheetEdge { A = MmPoint(line.StartPoint), B = MmPoint(line.EndPoint) };
            Faces sides = edge.Faces;
            if (sides.Count == 2) { found.First = ReadPlaneFace(sides[1]); found.Second = ReadPlaneFace(sides[2]); }
            double[] point = PointOn(edge);
            found.Pick = Units.Point3Mm(point[0], point[1], point[2]);
            return found;
        }

        // The part's straight edges for which the quick check holds. The end of part must be before the feature.
        private List<SheetEdge> SheetEdges(Func<double[], double[], bool> wanted)
        {
            var found = new List<SheetEdge>();
            foreach (SurfaceBody body in _partDefinition.SurfaceBodies)
            {
                if (!body.IsSolid) continue;
                foreach (Edge edge in body.Edges)
                {
                    LineSegment line = edge.Geometry as LineSegment;
                    if (line != null && wanted(MmPoint(line.StartPoint), MmPoint(line.EndPoint))) found.Add(ReadSheetEdge(edge));
                }
            }
            return found;
        }

        // ---- the rule ----

        private static double ThicknessMm(PartFeature f) { return Units.CmToMm(ParameterValue(Property(f.Parent, "Thickness"))); }

        private static double KFactor(PartFeature f, object definition)
        {
            object unfold = null;
            try { if (definition != null && Convert.ToBoolean(Property(definition, "IsUnfoldMethodOverridden"))) unfold = Property(definition, "UnfoldMethod"); }
            catch (Exception) { }
            if (unfold == null) unfold = Property(f.Parent, "UnfoldMethod");
            string method = EnumName(Property(unfold, "UnfoldMethodType"), "UnfoldMethodTypeEnum");
            if (method != "kLinearUnfoldMethod") throw new InvalidOperationException(SheetRules.NotLinear(method, delegate { return Property(unfold, "Name"); }));
            return Convert.ToDouble(Property(unfold, "kFactor"), System.Globalization.CultureInfo.InvariantCulture);
        }

        // Thickness, K factor, and whether the bend tears. A relief's size is measured, so only "tear" has to be known by name.
        private JObj MeasuredRule(PartFeature f, object definition)
        {
            JObj rule = new JObj().Add("thickness", ThicknessMm(f)).Add("k_factor", KFactor(f, definition)).Add("unfold_method", "k_factor");
            try
            {
                string shape = EnumName(Property(Property(definition, "BendOptions"), "BendReliefShape"), "BendReliefShapeEnum");
                if (shape == "kDefaultBendReliefShape")
                    shape = EnumName(Property(Property(f.Parent, "ActiveSheetMetalStyle"), "BendReliefShape"), "BendReliefShapeEnum");
                if (shape == "kTearReliefShape" || shape == "kTearBendReliefShape") rule.Add("bend_relief_shape", "tear");
            }
            catch (Exception) { } // then a free end of the bend needs a relief cut that can be measured
            return rule;
        }

        // ---- flanges, contour flanges, hems, and joined faces ----

        private T Measured<T>(string name, Func<T> read)
        {
            try { return read(); }
            catch (UnsupportedException) { throw; }
            catch (Exception ex) { throw new UnsupportedException(name + ": measured from its faces: " + ex.Message); }
        }

        // The steps for a feature with bends. All but the last go into the timeline here.
        private JObj ReadMeasured(PartFeature f, string name, bool suppressed, object definition, bool search)
        {
            return Measured(name, delegate {
                if (suppressed) throw new InvalidOperationException("the feature is suppressed, so it has no faces");
                CheckBooleanBodyScope("join");
                double thickness = ThicknessMm(f);
                JObj rule = MeasuredRule(f, definition);
                SheetFaces made = MadeFaces(f);
                List<SheetEdge> edges = BeforeFeature(f, delegate {
                    if (search) return new List<SheetEdge> { SheetSection.Choose(SheetEdges(delegate(double[] a, double[] b) {
                        return SheetSection.MayCarry(a, b, made, thickness); }), made, thickness) };
                    return PickedEdges(definition);
                });
                List<MeasuredWall> walls = SheetSection.Read(edges, made, thickness);
                var shortened = new List<SheetPanel>();
                var before = new List<JObj>();
                double strip = 0;
                List<JObj> items = SheetSteps.Build(walls, made, _sheet, rule, name, suppressed, delegate { return _ctx.NextId(); },
                    delegate(MeasuredWall wall, double by) {
                        strip = by;
                        if (!SheetSteps.ShortenWall(_sheet, wall, by, shortened)) before.AddRange(TrimEdge(wall, by, name, thickness));
                        double[] pick = SheetSection.Plus(SheetSection.Plus(wall.Edge.A, wall.Along, wall.Edge.Length / 2), wall.Outward, -by);
                        return new JArr(Units.Clean(pick[0]), Units.Clean(pick[1]), Units.Clean(pick[2]));
                    });
                // Nothing before this line changed the export, so a refusal leaves it as it was.
                foreach (SheetPanel panel in shortened)
                {
                    JObj parameters = (JObj)panel.Flange.Get("parameters");
                    parameters.Add("height", Units.Clean(Convert.ToDouble(parameters.Get("height"), System.Globalization.CultureInfo.InvariantCulture) - strip));
                }
                foreach (MeasuredWall wall in walls) _sheet.AddWall(wall, walls.Count == 1 ? items : null);
                if (items.Count > 1 || before.Count > 0) _severalSteps.Add(name);
                foreach (JObj item in before) _timeline.Add(item);
                for (int i = 0; i < items.Count - 1; i++) _timeline.Add(items[i]);
                return items[items.Count - 1];
            });
        }

        // A hem that starts inside the sheet's edge: Inventor uses that strip up, SolidCraft's hem starts at the edge.
        private IList<JObj> TrimEdge(MeasuredWall wall, double by, string name, double thickness)
        {
            if (!SheetSteps.SquareBehind(wall, by))
                throw new InvalidOperationException("the hem starts " + SheetSection.Mm(by) + " inside its edge, and the sheet's sides don't run straight back there");
            return CutSteps(SheetOutline.Strip(wall, by), name + " (edge trim)", false, thickness);
        }

        private IList<JObj> CutSteps(SheetOutline outline, string name, bool suppressed, double thickness)
        {
            IList<Region> regions;
            SketchBuilder sketch = outline.Sketch(_ctx.NextId(), name + " (outline)", suppressed, out regions);
            return new List<JObj> { sketch.Build(), outline.Cut(_ctx.NextId(), name, suppressed, sketch, regions, thickness) };
        }

        private JObj AddAllButLast(IList<JObj> items)
        {
            for (int i = 0; i < items.Count - 1; i++) _timeline.Add(items[i]);
            return items[items.Count - 1];
        }

        // The edges of a flange or hem that was exported without measuring it.
        private void RememberEdges(PartFeature f, object definition)
        {
            try
            {
                foreach (SheetEdge edge in BeforeFeature(f, delegate { return PickedEdges(definition); })) _sheet.AddFlanged(edge.A, edge.B);
            }
            catch (Exception) { _sheet.AddUnread(f.Name); }
        }

        private static List<SheetEdge> PickedEdges(object definition)
        {
            object picked = Property(definition, "Edges");
            var found = new List<SheetEdge>();
            for (int i = 1; i <= CountOf(picked); i++) found.Add(ReadSheetEdge((Edge)Indexed(picked, i)));
            return found;
        }

        // An exported flange as its own values have it: remember its walls, and refuse it when its faces say otherwise.
        private void CheckFlange(PartFeature f, JObj item, bool suppressed)
        {
            if (suppressed) return;
            List<SheetEdge> edges;
            List<MeasuredWall> walls;
            double thickness = ThicknessMm(f);
            try { edges = BeforeFeature(f, delegate { return PickedEdges(((FlangeFeature)f).Definition); }); }
            catch (Exception) { _sheet.AddUnread(f.Name); return; }
            try { walls = SheetSection.Read(edges, MadeFaces(f), thickness); }
            catch (Exception)
            {
                foreach (SheetEdge edge in edges) _sheet.AddFlanged(edge.A, edge.B);
                return;
            }
            if (!SheetSteps.Agrees((JObj)item.Get("parameters"), walls, thickness))
                throw new UnsupportedException("the flange's faces don't lie where its position, height, and angle put them");
            foreach (MeasuredWall wall in walls) _sheet.AddWall(wall, walls.Count == 1 ? new List<JObj> { item } : null);
        }

        // A face that joins a sheet: beside a panel in its own plane, or at a bend.
        private JObj ReadJoinedFace(PartFeature f, string name, bool suppressed)
        {
            FaceFeature face = (FaceFeature)f;
            FaceFeatureDefinition definition = (FaceFeatureDefinition)face.Definition;
            object bend = Measured(name, delegate { return (object)face.BendFeature; });
            if (bend != null) return ReadMeasured(f, name, suppressed, definition.BendDefinition, true);
            SketchBuilder sb; PlanarSketch sk;
            IList<Region> regions = ReadProfile(definition.Profile, out sb, out sk);
            return Measured(name, delegate {
                CheckBooleanBodyScope("join");
                if (definition.Operation != PartFeatureOperationEnum.kJoinOperation)
                    throw new InvalidOperationException("the face doesn't join the sheet: " + definition.Operation);
                string direction = Direction(definition.Direction);
                if (direction == "symmetric") throw new InvalidOperationException("the face is symmetric about its sketch");
                double[] normal = SketchNormal(sk);
                bool down = (direction == "negative") != InventorNormalFlipped(sk);
                if (!_sheet.Holds(MmPoint(sk.SketchToModelSpace(_tg.CreatePoint2d(0, 0))), down ? Geo.Negate(normal) : normal))
                    throw new InvalidOperationException("the face lies in no panel of the exported sheet, and it has no bend");
                return new JObj().Add("id", _ctx.NextId()).Add("name", name).Add("kind", "sheet_tab").Add("suppressed", suppressed)
                    .Add("sketch", sb.Id).Add("profiles", ModelBuilder.Profiles(regions));
            });
        }

        // ---- folds ----

        private JObj ReadFold(PartFeature f, string name, bool suppressed)
        {
            return Measured(name, delegate {
                if (suppressed) throw new InvalidOperationException("the feature is suppressed, so it has no faces");
                CheckBooleanBodyScope("join");
                SheetFaces made = MadeFaces(f);
                SheetFaces before = BeforeFeature<SheetFaces>(f, BodyFaces), after = AfterFeature<SheetFaces>(f, BodyFaces);
                object definition = null;
                try { definition = Property(f, "Definition"); } catch (Exception) { }
                JObj parameters = SheetFoldLine.Read(made, before, after, _sheet, ThicknessMm(f), KFactor(f, definition));
                return new JObj().Add("id", _ctx.NextId()).Add("name", name).Add("kind", "sheet_fold").Add("suppressed", suppressed)
                    .Add("parameters", parameters.Add("name", name));
            });
        }

        // ---- cuts ----

        // A cut whose sides run straight along the sketch's normal is an ordinary extruded cut, whatever its options say.
        // One that follows the sheet around a bend is unfolded, cut, and folded back; its corners must fit when laid flat.
        private JObj ReadSheetCut(PartFeature f, string name, bool suppressed)
        {
            object definition = Property(f, "Definition");
            SketchBuilder sb; PlanarSketch sk;
            IList<Region> outline;
            IList<Region> regions = ReadProfile((Profile)Property(definition, "Profile"), out sb, out sk, out outline);
            return Measured(name, delegate {
                if (suppressed) throw new InvalidOperationException("the feature is suppressed, so it has no faces");
                CheckBooleanBodyScope("cut");
                string kind = EnumName(Property(definition, "ExtentType"), "PartFeatureExtentEnum");
                object source = Property(definition, "Extent");
                string direction = Direction((PartFeatureExtentDirectionEnum)Property(source, "Direction"));
                if (InventorNormalFlipped(sk)) direction = ModelBuilder.FlipDirection(direction);
                JObj extent;
                double depth = Double.PositiveInfinity;
                if (kind == "kDistanceExtent")
                {
                    double distance = ParameterValue(Property(source, "Distance"));
                    depth = distance * 10;
                    extent = ModelBuilder.DistanceExtent(distance, direction);
                }
                else if (kind == "kThroughAllExtent") extent = ModelBuilder.ThroughAllExtent(direction);
                else throw new InvalidOperationException("the cut's extent " + kind + " isn't mapped");
                SheetFaces made = MadeFaces(f);
                double[] normal = SketchNormal(sk);
                JObj cut = ModelBuilder.Extrude(_ctx.NextId(), name, suppressed, sb.Id, regions, "cut", extent, 0);
                if (SheetCut.IsStraight(made, normal, kind == "kDistanceExtent")) return cut;
                bool across;
                try { across = (bool)Property(definition, "CutAcrossBends"); }
                catch (Exception ex) { throw new InvalidOperationException("CutAcrossBends: " + ex.Message); }
                if (!across) throw new InvalidOperationException("its sides aren't straight, and it isn't a cut across bends");
                return AddAllButLast(CutAcrossBends(f, name, suppressed, sk, outline, cut, made, normal, direction, depth));
            });
        }

        private IList<JObj> CutAcrossBends(PartFeature f, string name, bool suppressed, PlanarSketch sk, IList<Region> outline, JObj cut,
            SheetFaces made, double[] normal, string direction, double depth)
        {
            double thickness = ThicknessMm(f);
            double[] origin = MmPoint(sk.SketchToModelSpace(_tg.CreatePoint2d(0, 0)));
            double[] x = Geo.Normalize(SheetSection.Minus(MmPoint(sk.SketchToModelSpace(_tg.CreatePoint2d(1, 0))), origin));
            double[] y = Geo.Normalize(SheetSection.Minus(MmPoint(sk.SketchToModelSpace(_tg.CreatePoint2d(0, 1))), origin));
            if (direction == "symmetric" || depth < thickness - SheetSection.Tol) throw new InvalidOperationException("a cut across bends that doesn't go through the sheet");
            if (!_sheet.Holds(origin, direction == "negative" ? Geo.Negate(normal) : normal))
                throw new InvalidOperationException("the sketch isn't on a face of the exported sheet, with the cut going into it");
            double error = 0;
            foreach (Region region in outline) foreach (Loop loop in region.Loops) error = Math.Max(error, loop.BoundaryError);
            string body = null;
            JArr stays = null;
            SheetFaces before = BeforeFeature(f, delegate {
                foreach (SurfaceBody solid in _partDefinition.SurfaceBodies)
                {
                    if (!solid.IsSolid) continue;
                    body = solid.Name;
                    foreach (Face face in solid.Faces)
                    {
                        Plane plane = face.Geometry as Plane;
                        if (plane == null || !SheetSection.Parallel(Coordinates(plane.Normal), normal)
                            || Math.Abs(Geo.Dot(SheetSection.Minus(MmPoint(plane.RootPoint), origin), normal)) > SheetSection.Tol) continue;
                        if (stays != null) throw new InvalidOperationException("the sketch's plane holds several faces of the sheet");
                        Point p = face.PointOnFace;
                        stays = Units.Point3Mm(p.X, p.Y, p.Z);
                    }
                }
                return BodyFaces();
            });
            if (stays == null) throw new InvalidOperationException("the sketch isn't on a flat face of the sheet");
            if (body == null || !_namedBodies.Contains(body)) throw new InvalidOperationException("the sheet's body has no name in the export, so it can't be unfolded");
            SheetCut.RequireUnrolled(made, before, origin, normal, thickness, KFactor(f, null), delegate(double[] p) {
                double[] d = SheetSection.Minus(p, origin);
                return 10 * SheetCut.ToOutline(Geo.Dot(d, x) / 10, Geo.Dot(d, y) / 10, outline);
            }, SheetSection.Tol + 10 * error);
            _severalSteps.Add(name);
            Func<string, string, JObj> turn = delegate(string kind, string step) {
                return new JObj().Add("id", _ctx.NextId()).Add("name", name + " (" + step + ")").Add("kind", kind).Add("suppressed", suppressed)
                    .Add("all_bends", true).Add("body", body).Add("fixed", stays); };
            return new List<JObj> { turn("sheet_unfold", "unfold"), cut, turn("sheet_refold", "refold") };
        }

        // Punches, rips, and chamfered corners, each as the cut its sides show.
        private JObj ReadOutlineCut(PartFeature f, string name, bool suppressed, Func<SheetFaces, double, SheetOutline> read)
        {
            return Measured(name, delegate {
                if (suppressed) throw new InvalidOperationException("the feature is suppressed, so it has no faces");
                CheckBooleanBodyScope("cut");
                double thickness = ThicknessMm(f);
                SheetOutline outline = read(MadeFaces(f), thickness);
                return AddAllButLast(CutSteps(outline, name, suppressed, thickness));
            });
        }

        // ---- contour rolls ----

        // One straight line rolled around an axis is a piece of a tube. The same sheet is a contour flange along an arc.
        private JObj ReadContourRoll(PartFeature f, string name, bool suppressed)
        {
            return Measured(name, delegate {
                if (suppressed) throw new InvalidOperationException("the feature is suppressed, so it has no faces");
                if (_hasBody) throw new InvalidOperationException("a contour roll that joins a sheet isn't mapped");
                double thickness = ThicknessMm(f);
                double radius = Units.CmToMm(ParameterValue(Property(f.Parent, "BendRadius")));
                SketchBuilder sketch;
                JObj item = SheetRoll.Read(MadeFaces(f), thickness, _ctx.NextId(), name, suppressed, out sketch);
                item.Add("id", _ctx.NextId()).Add("rule", new JObj().Add("thickness", thickness).Add("bend_radius", radius)
                    .Add("k_factor", KFactor(f, null)).Add("unfold_method", "k_factor").Add("bend_relief_shape", "tear"));
                _timeline.Add(sketch.Build());
                NameNewBody(f, item);
                _hasBody = true;
                return item;
            });
        }
    }
}
