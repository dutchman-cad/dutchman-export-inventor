using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Dutchman.Export
{
    /// <summary>The parts of a loft read that need Inventor's own types. Each may throw; the reason is then listed in unread.</summary>
    public sealed class LoftSourceHost
    {
        /// <summary>The name of an enum value: (value, enum type name).</summary>
        public Func<object, string, string> EnumName;
        /// <summary>A sketch profile used as a section.</summary>
        public Func<object, JObj> Profile;
        /// <summary>A planar face used as a section, by its place in the list from 0: its outline as it was before the loft.</summary>
        public Func<int, JObj> Face;
        /// <summary>A corner of the body used as a section, by its place from 0: where it was before the loft, in cm, or null.</summary>
        public Func<int, double[]> Corner;
        /// <summary>A sketch path or open profile used as a rail or center line.</summary>
        public Func<object, JObj> Path;
        /// <summary>The model's sketch and curve ids of one sketch curve.</summary>
        public Func<object, JObj> Curve;
        /// <summary>Why Inventor can't state the loft's own result now, or null when it can.</summary>
        public Func<string> ResultNote;
    }

    /// <summary>
    /// What Inventor's documented API gives about a loft's sections, rails, center line, operation, end conditions,
    /// point mapping, and result, each value read on its own.
    /// See docs/inventor-loft-mapping.md. Members, from the Inventor 2024 API reference
    /// (https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/ + page):
    /// LoftDefinition.htm, LoftFeatures_CreateLoftDefinition.htm (what a section can be), LoftRail.htm,
    /// LoftConditionEnum.htm, LoftTypeEnum.htm, PartFeatureOperationEnum.htm, ObjectTypeEnum.htm.
    /// Numbers are in database units, centimeters and radians: UOM_Overview.htm, Parameter_Value.htm.
    /// </summary>
    public static class LoftSourceValues
    {
        public static JObj Read(object feature, LoftSourceHost host)
        {
            SourceValues values = new SourceValues();
            object definition = null;
            try
            {
                definition = Member(feature, "Definition"); // LoftFeature_Definition.htm
            }
            catch (Exception ex) { values.Unread("definition", ex); }

            string loftType = null;
            values.Read("loft_type", delegate { return loftType = Named(host, Member(definition, "LoftType"), "LoftTypeEnum"); });
            values.Read("operation", delegate { return Named(host, Member(definition, "Operation"), "PartFeatureOperationEnum"); });
            values.Read("closed", delegate { return Flag(definition, "Closed"); });
            values.Read("merge_tangent_faces", delegate { return Flag(definition, "MergeTangentFaces"); });

            JArr sections = null;
            values.Read("sections", delegate {
                return sections = Items(values, "sections", Member(definition, "Sections"), // LoftDefinition_Sections.htm
                    delegate(object section, int index, string path) { return Section(host, section, index); });
            });
            values.Read("rails", delegate {
                object rails = EdgeCompatibility.Property(definition, "LoftRails"); // LoftDefinition_LoftRails.htm
                if (rails == null)
                {
                    if (loftType == null || loftType == "kLoftWithRails") throw new InvalidOperationException("LoftRails is null");
                    return new JArr(); // LoftTypeEnum.htm: no other type has rails
                }
                JArr result = Items(values, "rails", rails,
                    delegate(object rail, int index, string path) { return Rail(values, host, rail, path); });
                if (result.Count == 0 && loftType == "kLoftWithRails")
                    throw new InvalidOperationException("the loft type is kLoftWithRails, but LoftRails is empty");
                return result;
            });
            // LoftTypeEnum.htm: only these two types have a center line. An unknown type is already in unread.
            if (loftType == "kLoftWithCenterline" || loftType == "kLoftWithAreaGraphSections")
                values.Read("centerline", delegate { return SketchPath(host, Member(definition, "Centerline")); });
            if (loftType == "kLoftWithAreaGraphSections")
                values.Read("section_dimensions", delegate {
                    throw new InvalidOperationException("the placed sections of an area graph loft are not exported");
                });

            End(values, host, definition, "First", "first");
            End(values, host, definition, "Last", "last");

            values.Read("map_curves", delegate { return MapCurves(values, host, definition, sections); });
            Result(values, host, feature);
            return values.Build();
        }

        /// <summary>
        /// The sketches a refused loft puts in the export: the section profiles, then the rails, read in the order and
        /// as earlier versions read them, so that the timeline stays the same. An entry that fails is passed over here;
        /// <see cref="Read"/> names what it can't give.
        /// </summary>
        public static void ExportSketches(object feature, Action<object> section, Action<object> rail)
        {
            object definition = null;
            Attempt(delegate { definition = Member(feature, "Definition"); });
            if (definition == null) return;
            Attempt(delegate {
                object sections = Member(definition, "Sections");
                int count = Convert.ToInt32(Member(sections, "Count"));
                for (int i = 1; i <= count; i++)
                {
                    object item = Item(sections, i);
                    Attempt(delegate { section(item); });
                }
            });
            Attempt(delegate {
                object rails = Member(definition, "LoftRails");
                int count = Convert.ToInt32(Member(rails, "Count"));
                for (int i = 1; i <= count; i++)
                {
                    int index = i;
                    Attempt(delegate { rail(EdgeCompatibility.Property(Item(rails, index), "Rail")); });
                }
            });
        }

        private static void Attempt(Action read)
        {
            try { read(); }
            catch (Exception) { }
        }

        /// <summary>A section or rail that is its whole sketch needs only the sketch; anything else names the region or curves.</summary>
        public static JObj Profile(SketchBuilder sketch, IList<Region> regions, bool partialSketch)
        {
            JObj result = new JObj().Add("sketch", sketch.Id);
            bool whole = !partialSketch && regions.Count == 1 && regions[0].Loops.Count == 1
                && !regions[0].Loops[0].Trimmed && sketch.HasExactly(regions[0].Loops[0].Curves);
            return whole ? result : result.Add("profiles", ModelBuilder.Profiles(regions));
        }

        /// <summary>A rail or center line, with its curves in connected order when it is not its whole sketch.</summary>
        public static JObj Path(SketchBuilder sketch, IList<string> curves, bool partialSketch)
        {
            if (curves.Count == 0) throw new InvalidOperationException("the path is empty");
            JObj result = new JObj().Add("sketch", sketch.Id);
            if (!partialSketch && sketch.HasExactly(curves)) return result;
            JArr ids = new JArr();
            foreach (string id in curves) ids.Add(id);
            return result.Add("profiles", new JArr(new object[] { new JObj().Add("curves", ids) }));
        }

        private static object Member(object source, string name)
        {
            object value = EdgeCompatibility.Property(source, name);
            if (value == null) throw new InvalidOperationException(name + " is null");
            return value;
        }

        private static bool Flag(object source, string name)
        {
            object value = Member(source, name);
            if (!(value is bool)) throw new InvalidOperationException(name + " is not true or false");
            return (bool)value;
        }

        private static double Finite(object value, string name)
        {
            double number = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
            if (Double.IsNaN(number) || Double.IsInfinity(number)) throw new InvalidOperationException(name + " is not finite");
            return number;
        }

        private static string Named(LoftSourceHost host, object value, string enumType)
        {
            string name = host.EnumName(value, enumType);
            if (name == null || !name.StartsWith("k", StringComparison.Ordinal))
                throw new InvalidOperationException(enumType + " has no name for " + name);
            // LoftConditionEnum.htm gives both names the value 34307, so .NET may return either.
            return name == "kAngleLoftCondition" ? "kDirectionLoftCondition" : name;
        }

        private static string TypeOf(LoftSourceHost host, object source)
        {
            return Named(host, Member(source, "Type"), "ObjectTypeEnum");
        }

        private static object Item(object collection, int index)
        {
            return collection.GetType().InvokeMember("Item", BindingFlags.GetProperty, null, collection, new object[] { index });
        }

        // An entry that can't be read stays in the list, so the others keep their place.
        private static JArr Items(SourceValues values, string name, object collection, Func<object, int, string, JObj> read)
        {
            int count = Convert.ToInt32(Member(collection, "Count"));
            JArr result = new JArr();
            for (int i = 0; i < count; i++)
            {
                string path = name + "[" + i + "]";
                JObj entry = new JObj();
                try
                {
                    object item = Item(collection, i + 1);
                    if (item == null) throw new InvalidOperationException("the entry is null");
                    entry = read(item, i, path);
                }
                catch (Exception ex) { values.Unread(path, ex); }
                result.Add(entry);
            }
            return result;
        }

        private static JArr PointMm(object point, string name)
        {
            return Units.Point3Mm(Finite(Member(point, "X"), name), Finite(Member(point, "Y"), name), Finite(Member(point, "Z"), name));
        }

        // The member that gives a point section in model space.
        private static string PointMember(string type)
        {
            switch (type)
            {
                case "kSketchPointObject": return "Geometry3d"; // SketchPoint_Geometry3d.htm
                case "kSketchPoint3DObject": return "Geometry"; // SketchPoint3D_Geometry.htm
                case "kWorkPointObject": return "Point"; // WorkPoint_Point.htm
                case "kVertexObject": return "Point"; // Vertex_Point.htm
                default: return null;
            }
        }

        /// <summary>The place of a point section in cm, or null when a section of this type isn't a point.</summary>
        public static double[] PointCm(string type, object section)
        {
            string member = PointMember(type);
            if (member == null) return null;
            object point = Member(section, member);
            return new[] { Finite(Member(point, "X"), member), Finite(Member(point, "Y"), member), Finite(Member(point, "Z"), member) };
        }

        /// <summary>The weight of an end: "First" or "Last".</summary>
        public static double EndWeight(object definition, string end)
        {
            return Number(Member(definition, end + "SectionImpact"), end + "SectionImpact");
        }

        /// <summary>Whether an end's direction is reversed: "First" or "Last".</summary>
        public static bool EndReversed(object definition, string end) { return Flag(definition, end + "SectionDirectionReversed"); }

        private static JObj Section(LoftSourceHost host, object section, int index)
        {
            string type = TypeOf(host, section);
            string member = PointMember(type);
            // The finished part may not have the corner any more.
            double[] corner = type == "kVertexObject" && host.Corner != null ? host.Corner(index) : null;
            if (corner != null) return new JObj().Add("point", Units.Point3Mm(corner[0], corner[1], corner[2]));
            if (member != null) return new JObj().Add("point", PointMm(Member(section, member), member));
            if (type == "kFaceObject") return host.Face(index);
            if (type != "kProfileObject")
                throw new InvalidOperationException("a section of type " + type + " is not exported; only sketch profiles, planar faces, and points are");
            return host.Profile(section);
        }

        private static JObj SketchPath(LoftSourceHost host, object path)
        {
            string type = TypeOf(host, path);
            if (type != "kProfileObject" && type != "kPathObject")
                throw new InvalidOperationException("a path of type " + type + " is not exported; only planar sketch paths are");
            return host.Path(path);
        }

        private static JObj Rail(SourceValues values, LoftSourceHost host, object rail, string path)
        {
            JObj result = new JObj();
            try { result = SketchPath(host, Member(rail, "Rail")); } // LoftRail_Rail.htm
            catch (Exception ex) { values.Unread(path, ex); }
            string condition = null;
            bool conditions = true;
            try { conditions = Flag(rail, "HasConditions"); } // LoftRail_HasConditions.htm
            catch (Exception ex) { values.Unread(path + ".has_conditions", ex); }
            if (!conditions) return result;
            values.Read(result, "condition", path + ".condition", delegate {
                return condition = Named(host, Member(rail, "Condition"), "LoftConditionEnum"); // LoftRail_Condition.htm
            });
            if (condition != "kFreeLoftCondition")
                values.Read(result, "weight", path + ".weight", delegate { return Number(Member(rail, "Impact"), "Impact"); }); // LoftRail_Impact.htm
            return result;
        }

        // FirstSectionAngle and FirstSectionImpact are documented only as Variant: a Parameter or a number, both in database units.
        private static double Number(object value, string name)
        {
            if (value is string) throw new InvalidOperationException(name + " is the text " + value + ", not a number");
            if (!(value is IConvertible)) value = Member(value, "Value"); // Parameter_Value.htm
            if (value is string) throw new InvalidOperationException(name + " is the text " + value + ", not a number");
            return Finite(value, name);
        }

        private static void End(SourceValues values, LoftSourceHost host, object definition, string end, string key)
        {
            string condition = null;
            values.Read(key + "_condition", delegate { // LoftDefinition_FirstSectionCondition.htm
                return condition = Named(host, Member(definition, end + "SectionCondition"), "LoftConditionEnum");
            });
            if (condition == "kFreeLoftCondition") return; // a free end has none of the values below
            // The reference doesn't say which conditions use which value, so one that can't be read is a gap.
            values.Read(key + "_angle_deg", delegate { // LoftDefinition_FirstSectionAngle.htm
                return Units.RadToDeg(Number(Member(definition, end + "SectionAngle"), end + "SectionAngle"));
            });
            values.Read(key + "_weight", delegate { // LoftDefinition_FirstSectionImpact.htm
                return EndWeight(definition, end);
            });
            values.Read(key + "_direction_reversed", delegate { // LoftDefinition_FirstSectionDirectionReversed.htm
                return EndReversed(definition, end);
            });
            if (condition == "kTangentToPlaneLoftCondition")
                values.Read(key + "_tangent_plane", delegate { // LoftDefinition_FirstSectionTangentPlane.htm
                    object source = Member(definition, end + "SectionTangentPlane");
                    string type = TypeOf(host, source);
                    object plane;
                    if (type == "kWorkPlaneObject") plane = Member(source, "Plane"); // WorkPlane_Plane.htm
                    else if (type == "kFaceObject") plane = Member(source, "Geometry"); // Face_Geometry.htm
                    else throw new InvalidOperationException("a tangent plane of type " + type + " is not exported");
                    object normal = Member(plane, "Normal"); // Plane_Normal.htm
                    return new JObj().Add("point", PointMm(Member(plane, "RootPoint"), "RootPoint")) // Plane_RootPoint.htm
                        .Add("normal", Units.Vector3(Finite(Member(normal, "X"), "Normal"),
                            Finite(Member(normal, "Y"), "Normal"), Finite(Member(normal, "Z"), "Normal")));
                });
        }

        // LoftDefinition_MapPointCurves.htm. An empty list means Inventor lists no mapping of its own.
        private static JArr MapCurves(SourceValues values, LoftSourceHost host, object definition, JArr sections)
        {
            object curves = EdgeCompatibility.Property(definition, "MapPointCurves");
            if (curves == null) return new JArr();
            return Items(values, "map_curves", curves, delegate(object map, int index, string path) {
                int count = Convert.ToInt32(Member(map, "PointCount")); // MapPointCurve_PointCount.htm
                if (sections != null && count != sections.Count)
                    values.Unread(path, new InvalidOperationException("it has " + count + " points, but the loft has " + sections.Count + " sections"));
                JArr points = new JArr();
                for (int i = 0; i < count; i++) points.Add(MapPoint(values, host, map, i, path + ".points[" + i + "]"));
                return new JObj().Add("points", points);
            });
        }

        private static JObj MapPoint(SourceValues values, LoftSourceHost host, object map, int index, string path)
        {
            JObj result = new JObj();
            // MapPointCurve_GetPositionPoint.htm: point n belongs to section n, both counted from 1.
            values.Read(result, "point", path + ".point", delegate {
                return PointMm(map.GetType().InvokeMember("GetPositionPoint", BindingFlags.InvokeMethod, null, map,
                    new object[] { index + 1 }), "GetPositionPoint");
            });
            object entity = null;
            double position = 0;
            try
            {
                // MapPointCurve_GetPosition.htm: the last two arguments are outputs.
                object[] arguments = { index + 1, new DispatchWrapper(null), 0.0 };
                ParameterModifier outputs = new ParameterModifier(3);
                outputs[1] = true;
                outputs[2] = true;
                map.GetType().InvokeMember("GetPosition", BindingFlags.InvokeMethod, null, map, arguments,
                    new[] { outputs }, null, null);
                entity = arguments[1];
                if (entity == null || entity is DispatchWrapper) throw new InvalidOperationException("GetPosition gave no entity");
                if (PointMember(TypeOf(host, entity)) != null) return result; // a point has no position along it
                position = Finite(arguments[2], "GetPosition");
            }
            catch (Exception ex)
            {
                values.Unread(path + ".position", ex);
                return result;
            }
            try
            {
                foreach (KeyValuePair<string, object> field in host.Curve(entity).Items) result.Add(field.Key, field.Value);
            }
            catch (Exception ex) { values.Unread(path + ".curve", ex); }
            return result.Add("position", position);
        }

        private static void Result(SourceValues values, LoftSourceHost host, object feature)
        {
            string note = null;
            try { note = host.ResultNote(); }
            catch (Exception ex)
            {
                values.Unread("result", ex);
                return;
            }
            if (note != null)
            {
                values.Read("result_note", delegate { return note; });
                return;
            }
            values.Read("result", delegate {
                object bodies = Member(feature, "SurfaceBodies"); // LoftFeature_SurfaceBodies.htm: created or modified by it
                return Items(values, "result", bodies, delegate(object body, int index, string path) {
                    JObj result = new JObj();
                    bool solid = false;
                    values.Read(result, "solid", path + ".solid", delegate { return solid = Flag(body, "IsSolid"); }); // SurfaceBody_IsSolid.htm
                    if (solid)
                        values.Read(result, "volume_mm3", path + ".volume_mm3", delegate { // SurfaceBody_Volume.htm
                            return Units.Cm3ToMm3(Finite(body.GetType().InvokeMember("Volume", BindingFlags.GetProperty, null, body,
                                new object[] { 0.000001 }), "Volume"));
                        });
                    values.Read(result, "area_mm2", path + ".area_mm2", delegate {
                        object faces = Member(body, "Faces"); // SurfaceBody_Faces.htm
                        int count = Convert.ToInt32(Member(faces, "Count"));
                        double area = 0;
                        for (int i = 1; i <= count; i++) // Face_Evaluator.htm, SurfaceEvaluator_Area.htm
                            area += Finite(Member(Member(Item(faces, i), "Evaluator"), "Area"), "Area");
                        return Units.Cm2ToMm2(area);
                    });
                    return result;
                });
            });
        }
    }
}
