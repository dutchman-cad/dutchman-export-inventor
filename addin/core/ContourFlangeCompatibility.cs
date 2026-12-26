using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    // Observations about contour flanges. Nothing here decides whether a flange replays.
    // Kept independent of Inventor, so the stand-ins in the tests take the same paths.
    public static class ContourFlangeCompatibility
    {
        // Two points or offsets closer than this (mm) are the same one.
        private const double Same = 1e-4;
        private const double Parallel = 1e-6;

        /// <summary>
        /// The side of the profile path the sheet thickness is on: "left", "right", or "centered".
        ///
        /// ContourFlangeDefinition has no member for this side in the 2018 to 2027 API reference, so it is measured:
        /// https://help.autodesk.com/cloudhelp/2022/ENU/Inventor-API/files/ContourFlangeDefinition.htm
        /// Beside a path curve the sheet has one face on the curve and one a sheet thickness away.
        ///
        /// Travel along the path is the order of its curves; a path of one curve runs from that curve's start to its
        /// end as exported. With n the sketch plane's x_dir cross y_dir and t the travel direction, left is n cross t.
        ///
        /// curves are exported sketch curves in path order (mm, sketch coordinates). Each of planes is
        /// { point, normal } and each of cylinders is { axis point, axis direction, { radius } }, in model cm.
        /// </summary>
        public static string ThicknessSide(JObj sketchPlane, IList<JObj> curves, double thicknessMm,
            IList<double[][]> planes, IList<double[][]> cylinders)
        {
            if (!(thicknessMm > Same) || Double.IsInfinity(thicknessMm))
                throw new InvalidOperationException("the sheet thickness is not usable");
            double[] origin = Numbers(sketchPlane.Get("origin"));
            double[] x = Numbers(sketchPlane.Get("x_dir")), y = Numbers(sketchPlane.Get("y_dir"));
            double[] n = Geo.Cross(x, y);
            bool[] forward = Travel(curves);
            string side = null;
            for (int i = 0; i < curves.Count; i++)
            {
                List<double> offsets = new List<double>();
                double[] start = Numbers(curves[i].Get("start")), end = Numbers(curves[i].Get("end"));
                double sign = forward[i] ? 1 : -1;
                if (curves[i].Has("center"))
                {
                    double[] center = Numbers(curves[i].Get("center"));
                    double radius = Convert.ToDouble(curves[i].Get("radius_mm"));
                    foreach (double[][] face in cylinders)
                    {
                        if (Math.Abs(Math.Abs(Geo.Dot(Geo.Normalize(face[1]), n)) - 1) > Parallel) continue;
                        if (!Geo.Close(InSketch(face[0], origin, x, y), center, Same)) continue;
                        // Exported arcs run counterclockwise about n, so their left is toward the center.
                        offsets.Add(sign * (radius - face[2][0] * Units.CmToMmFactor));
                    }
                }
                else
                {
                    double dx = end[0] - start[0], dy = end[1] - start[1], length = Math.Sqrt(dx * dx + dy * dy);
                    if (!(length > Same)) continue;
                    double[] left = new[] { -dy / length * sign, dx / length * sign };
                    foreach (double[][] face in planes)
                    {
                        double[] normal = Geo.Normalize(face[1]);
                        double across = Geo.Dot(normal, x) * left[0] + Geo.Dot(normal, y) * left[1];
                        if (Math.Abs(Math.Abs(across) - 1) > Parallel) continue;
                        double[] point = InSketch(face[0], origin, x, y);
                        offsets.Add((point[0] - start[0]) * left[0] + (point[1] - start[1]) * left[1]);
                    }
                }
                string found = SideOf(offsets, thicknessMm);
                if (found == null) continue;
                if (side != null && side != found)
                    throw new InvalidOperationException("the faces beside different path curves give different sides");
                side = found;
            }
            if (side == null)
                throw new InvalidOperationException("no path curve has exactly one pair of faces a sheet thickness apart beside it");
            return side;
        }

        // Null unless the faces beside the curve allow exactly one answer.
        private static string SideOf(IList<double> offsets, double t)
        {
            bool on = Has(offsets, 0), left = Has(offsets, t), right = Has(offsets, -t);
            bool centered = Has(offsets, t / 2) && Has(offsets, -t / 2);
            if (centered) return on || left || right ? null : "centered";
            if (!on || left == right) return null;
            return left ? "left" : "right";
        }

        private static bool Has(IList<double> offsets, double wanted)
        {
            foreach (double offset in offsets) if (Math.Abs(offset - wanted) <= Same) return true;
            return false;
        }

        // For each curve, whether the path runs from its exported start to its exported end.
        private static bool[] Travel(IList<JObj> curves)
        {
            if (curves.Count == 0) throw new InvalidOperationException("the path is empty");
            bool[] forward = new bool[curves.Count];
            forward[0] = true;
            for (int i = 0; i + 1 < curves.Count; i++)
            {
                double[] start = Numbers(curves[i].Get("start")), end = Numbers(curves[i].Get("end"));
                double[] nextStart = Numbers(curves[i + 1].Get("start")), nextEnd = Numbers(curves[i + 1].Get("end"));
                if (i == 0)
                {
                    bool byEnd = Geo.Close(end, nextStart, Same) || Geo.Close(end, nextEnd, Same);
                    bool byStart = Geo.Close(start, nextStart, Same) || Geo.Close(start, nextEnd, Same);
                    if (byEnd == byStart)
                        throw new InvalidOperationException(byEnd ? "the travel direction of the path is ambiguous"
                            : "the path curves do not meet");
                    forward[0] = byEnd;
                }
                double[] exit = forward[i] ? end : start;
                if (Geo.Close(exit, nextStart, Same)) forward[i + 1] = true;
                else if (!Geo.Close(exit, nextEnd, Same)) throw new InvalidOperationException("the path curves do not meet");
            }
            return forward;
        }

        private static double[] InSketch(double[] pointCm, double[] originMm, double[] x, double[] y)
        {
            double[] from = new double[3];
            for (int i = 0; i < 3; i++) from[i] = pointCm[i] * Units.CmToMmFactor - originMm[i];
            return new[] { Geo.Dot(from, x), Geo.Dot(from, y) };
        }

        private static double[] Numbers(object value)
        {
            JArr list = value as JArr;
            if (list == null) throw new InvalidOperationException("a sketch curve or plane has no coordinates");
            double[] result = new double[list.Count];
            for (int i = 0; i < result.Length; i++) result[i] = Convert.ToDouble(list[i]);
            return result;
        }

        /// <summary>
        /// A width extent: its PartFeatureExtentEnum name and the values that kind has, each read on its own.
        /// The members of each kind are on the pages DistanceExtent.htm, CenteredWidthExtent.htm, OffsetWidthExtent.htm,
        /// WidthOffsetWidthExtent.htm, and FromToWidthExtent.htm, beside the page named above.
        /// definition is null for the extent of one edge; only a distance across the whole feature has a second distance.
        /// </summary>
        public static JObj WidthExtent(SourceValues values, Func<string> kind, Func<object> extent, object definition,
            Func<object, string> directionName, Func<object, object> entity)
        {
            string type = null;
            values.Read("type", delegate { return type = kind(); });
            Action<string, string> length = delegate(string key, string member) {
                values.Read(key, delegate { return Length(Member(extent(), member)); });
            };
            Action<string, string> target = delegate(string key, string member) {
                values.Read(key, delegate { return entity(Member(extent(), member)); });
            };
            switch (type)
            {
                case "kDistanceExtent":
                    length("distance_mm", "Distance");
                    values.Read("direction", delegate { return directionName(Member(extent(), "Direction")); });
                    if (definition == null) break;
                    // Both members were introduced in Inventor 2023; earlier versions list them as unread.
                    // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/ContourFlangeDefinition_IsDistanceWidthExtentAsymmetric.htm
                    // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/ContourFlangeDefinition_DistanceWidthExtentTwo.htm
                    bool asymmetric = false;
                    values.Read("asymmetric", delegate {
                        return asymmetric = Convert.ToBoolean(Member(definition, "IsDistanceWidthExtentAsymmetric"));
                    });
                    if (asymmetric)
                        values.Read("distance_two_mm", delegate {
                            return Length(Member(Member(definition, "DistanceWidthExtentTwo"), "Distance"));
                        });
                    break;
                case "kEdgeWidthExtent":
                    break; // The whole edge: this kind has no values.
                case "kCenteredWidthExtent":
                    length("width_mm", "Width");
                    break;
                case "kOffsetWidthExtent":
                    length("offset_one_mm", "OffsetDistanceOne");
                    target("offset_one_from", "OffsetEntityOne");
                    length("offset_two_mm", "OffsetDistanceTwo");
                    target("offset_two_from", "OffsetEntityTwo");
                    break;
                case "kWidthOffsetWidthExtent":
                    length("width_mm", "Width");
                    length("offset_mm", "OffsetDistance");
                    target("offset_from", "OffsetEntity");
                    values.Read("positive_direction", delegate { return Convert.ToBoolean(Member(extent(), "PositiveDirection")); });
                    break;
                case "kFromToWidthExtent":
                    target("from", "FromEntity");
                    target("to", "ToEntity");
                    break;
                default:
                    values.Read("values", delegate {
                        throw new InvalidOperationException(type == null ? "the width extent type is unread"
                            : "no values are known for width extent type " + type);
                    });
                    break;
            }
            return values.Build();
        }

        /// <summary>One entry per item, in order. An item that can't be read keeps its place and says why.</summary>
        public static JArr Each(int count, Func<int, JObj> read)
        {
            JArr result = new JArr();
            for (int i = 1; i <= count; i++)
            {
                try { result.Add(read(i)); }
                catch (Exception ex) { result.Add(new JObj().Add("unread", new JArr("edge: " + ex.Message))); }
            }
            return result;
        }

        private static object Member(object source, string name)
        {
            object value = EdgeCompatibility.Property(source, name);
            if (value == null) throw new InvalidOperationException(name + " is null");
            return value;
        }

        // Every length here is an Inventor Parameter; its Value is in centimeters.
        private static object Length(object parameter)
        {
            return Units.CmToMm(Convert.ToDouble(Member(parameter, "Value"), System.Globalization.CultureInfo.InvariantCulture));
        }
    }
}
