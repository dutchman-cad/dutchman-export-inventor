using System.Linq;
using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>One loop of a profile: the sketch entity ids around it.</summary>
    public sealed class Loop
    {
        public bool Outer;
        public bool Trimmed; // a piece of an arc or circle keeps the whole curve's id
        public List<string> Curves = new List<string>();
        public List<double[]> Boundary = new List<double[]>();
        public double BoundaryError;
        public List<BoundaryPiece> Pieces = new List<BoundaryPiece>();
        public SketchBuilder Sketch; // the sketch of the loop's splines; null when it has none
        // For each spline id, whether the loop runs against the curve as the sketch has it.
        public Dictionary<string, bool> Opposed = new Dictionary<string, bool>();

        public Loop(bool outer) { Outer = outer; }

        /// <summary>See <see cref="SketchBuilder.StateReversed"/>.</summary>
        public void StateReversed(Action<JArr> write)
        {
            if (Sketch != null) Sketch.StateReversed(this, write);
        }
    }

    // Internal topology only; never serialized into the neutral model.
    public sealed class BoundaryPiece
    {
        public string Parent;
        public double Min, Max;
        public double[] Start, End;
    }

    /// <summary>One region of a sketch: an outer loop and the loops inside it.</summary>
    public sealed class Region
    {
        public List<Loop> Loops = new List<Loop>();
        public double[] Point;
        public int SourceRegionCount;
    }

    /// <summary>Builds the neutral model (dutchman-export.model/1) from plain numbers in Inventor's units (cm, radians).</summary>
    public static class ModelBuilder
    {
        public const string Schema = "dutchman-export.model/1";

        // The accessor returns plain model values; SourceValues isolates every API read.
        public static JObj SheetSourceValues(bool fold, Func<string, object> read)
        {
            SourceValues values = new SourceValues();
            string[] fields = fold ? new[] { "bends", "stationary_face" }
                : new[] { "profile_sketch_name", "profile_sketch", "profiles", "extent_kind", "distance_mm", "direction",
                    "normal_flipped", "across_bends" };
            ReadEach(values, read, "", fields);
            return values.Build();
        }

        private static void ReadEach(SourceValues values, Func<string, object> read, string prefix, params string[] fields)
        {
            foreach (string field in fields)
            {
                string key = field;
                values.Read(key, delegate { return read(prefix + key); });
            }
        }

        // Only the refusal of a face on an existing sheet keeps source values. A first face doesn't.
        public static bool KeepsJoinedFaceValues(string type, bool hasBody)
        {
            return type == "FaceFeature" && hasBody;
        }

        // read("bend") is null when Inventor made no bend. read("bend.<field>") gives the bend's own
        // setting, and read("style.<field>") the active style's, asked for only when the bend says "default".
        public static JObj JoinedFaceSourceValues(Func<string, object> read)
        {
            SourceValues face = new SourceValues();
            // The profiles come before the sketch: reading them can set the direction of a sketch spline.
            ReadEach(face, read, "", "operation", "profiles", "sketch");
            face.ReadIfPresent("sketch_record", delegate { return read("sketch_record"); });
            ReadEach(face, read, "", "thickness_mm", "flip");
            face.ReadIfPresent("bend", delegate {
                if (read("bend") == null) return null;
                SourceValues bend = new SourceValues();
                ReadEach(bend, read, "bend.", "feature", "radius_mm", "k_factor");
                // BendDefinition_Edges doesn't say which state of the sheet its edges belong to. As with a flange,
                // the edge before the face is looked for only with the end of part before the face
                // (FaceFeature_SetEndOfPart), and these values never move it.
                bend.Unread("edge", "Inventor gives BendDefinition.Edges here only after this face;"
                    + " the end of part isn't moved to look at the sheet before it");
                JArr fromStyle = new JArr();
                foreach (string field in new[] { "relief_shape", "relief_width_mm", "relief_depth_mm" })
                {
                    string key = field;
                    bend.Read(key, delegate {
                        object value = read("bend." + key);
                        if (!IsStyleDefault(value)) return value;
                        value = read("style." + key);
                        if (value == null || IsStyleDefault(value))
                            throw new InvalidOperationException("the bend uses the style's value, and the active style has none");
                        fromStyle.Add(key);
                        return value;
                    });
                }
                if (fromStyle.Count > 0) bend.Read("from_active_style", delegate { return fromStyle; });
                return bend.Build();
            });
            return face.Build();
        }

        private static bool IsStyleDefault(object value)
        {
            return FlangeCompatibility.UsesStyle(value) || (value as string) == "kDefaultBendReliefShape";
        }

        // A bend table or a custom equation has no single K-factor to record.
        public static double LinearKFactor(string method, Func<object> read)
        {
            if (method != "kLinearUnfoldMethod")
                throw new InvalidOperationException("the unfold rule is not linear: " + method);
            return KFactor(read());
        }

        /// <summary>
        /// A K-factor, which Inventor can give as text. No page says whether it then follows the number format of
        /// Windows. A comma after a single 0 can only be a decimal comma; any other comma is refused.
        /// </summary>
        public static double KFactor(object value)
        {
            if (value == null) throw new InvalidOperationException("the K-factor has no value"); // it would convert to 0
            string text = value as string;
            if (text != null && System.Text.RegularExpressions.Regex.IsMatch(text, "^0,[0-9]+$")) value = "0." + text.Substring(2);
            double k;
            try { k = Units.Number(value); }
            catch (FormatException) { throw new InvalidOperationException("the K-factor \"" + text + "\" is no certain number"); }
            if (!(k >= 0 && k <= 1)) throw new InvalidOperationException("the K-factor is not between 0 and 1");
            return k;
        }

        // Deliberately closed mappings: new Inventor enum members must never acquire defaults.
        // The caller supplies the CAD property accessor so this diagnostic contract can
        // be exercised without Inventor. Probe names are not claims of API availability:
        // failed reads are included explicitly and must never authorize emission.
        // Only missing/null members advance the chain. Once a value is read,
        // semantic validation belongs to the caller and must not select another alias.
        public static object ReadAlias(string feature, Func<string, object> read, params string[] paths)
        {
            var failures = new List<string>();
            foreach (string path in paths)
            {
                try
                {
                    object value = read(path);
                    if (value != null) return value;
                    failures.Add(path + "=null");
                }
                catch (Exception) { failures.Add(path + "=unavailable"); }
            }
            throw new InvalidOperationException(feature + ": no readable member; tried " + String.Join(", ", failures.ToArray()));
        }

        // A contour flange is refused by name: its width extent kind, edge count, direction and
        // relief are read from the typed definition and reported, because the profile's
        // material side and attachment placement are not recoverable exactly and
        // sheet.path_flange has no width extent, relief or miter equivalent.
        public static string ContourFlangeRefusal(Func<string, string> read)
        {
            var parts = new List<string>();
            foreach (string field in new[] { "DefaultWidthExtentType", "Edges.Count", "ExtentDirection",
                "Path.Count", "BendRadius", "BendOptions.BendReliefShape", "ApplyAutoMitering",
                "ExtendFaces", "MiterGap" })
            {
                string value;
                try { value = read(field); }
                catch (Exception) { value = "unreadable"; }
                parts.Add(field + "=" + value);
            }
            string width = null;
            foreach (string p in parts) if (p.StartsWith("DefaultWidthExtentType=")) width = p.Substring(23);
            string kind = width == "kEdgeWidthExtent" ? "edge-width"
                : width == null || width == "unreadable" ? "unreadable" : "unsupported (" + width + ")";
            return "ContourFlange: attachment, material side, extent, and relief require verified source mapping; "
                + "width extent " + kind + "; " + String.Join("; ", parts.ToArray());
        }

        public static string FlangeAudit(bool contour, Func<string, object> read)
        {
            var paths = new List<string> {
                "BendRadius", "BendOptions.ReliefShape", "BendOptions.ReliefWidth",
                "BendOptions.ReliefDepth", "EdgeSet.ExtentType", "EdgeSet.WidthExtent",
                "EdgeSet.Offset", "ApplyAutoMitering", "MiterGap",
                "CornerOptions.CornerReliefShape", "CornerOptions.CornerReliefSize",
                "MiterGap.Value",
                "CornerOptions.CornerReliefSize.Value"
            };
            if (contour) paths.AddRange(new[] { "Profile", "Edge", "Face", "Edges",
                "Extent", "Extent.Distance", "Extent.Direction" });
            else paths.AddRange(new[] { "Edges", "HeightExtent", "HeightExtent.Type",
                "HeightExtent.Distance", "HeightExtent.Distance.Value", "HeightExtent.Direction",
                "FlangeAngle", "BendPosition", "HeightDatum", "HeightDatumType",
                "HeightExtent.HeightDatumType", "HeightExtentDirection" });
            var results = new List<string>();
            foreach (string path in paths)
            {
                try
                {
                    object value = read(path);
                    // Avoid COM ToString (often only System.__ComObject) and do not
                    // serialize source geometry or unconverted CAD parameters.
                    bool corner = path.StartsWith("CornerOptions.", StringComparison.Ordinal)
                        || path.StartsWith("MiterGap", StringComparison.Ordinal) || path == "ApplyAutoMitering";
                    bool scalar = value is string || value is bool || value is Enum
                        || value is byte || value is short || value is int || value is long
                        || value is float || value is double || value is decimal;
                    results.Add(path + (value == null ? "=null" : corner && scalar
                        ? "=" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)
                        : "=read"));
                }
                catch (Exception) { results.Add(path + "=unavailable"); }
            }
            return "source flange options: " + String.Join(", ", results.ToArray());
        }

        // Reader-first refusal contract. Every requested source field is attempted,
        // even when an earlier COM property is unavailable. Values stay private.
        public static string FeatureReadRefusal(string feature, Func<string, object> read)
        {
            string[] paths;
            switch (feature)
            {
                case "ThreadFeature": paths = new[] { "ThreadInfo", "ThreadInfo.ThreadDesignation", "ThreadInfo.Internal", "ThreadedFace", "FullDepth", "ThreadDepth", "Modeled" }; break;
                case "MoveFaceFeature": paths = new[] { "Definition.MoveType", "MoveType", "Definition.MoveFaceType", "MoveFaceType", "Definition.Faces", "Faces", "Definition.Distance", "Distance", "Definition.DirectionReversed", "DirectionReversed", "Definition.Transformation", "Transformation" }; break;
                case "DeleteFaceFeature": paths = new[] { "Definition.Faces", "Faces", "Definition.Heal", "Heal", "Definition.DeleteAll" }; break;
                case "ReplaceFaceFeature": paths = new[] { "Definition.Faces", "Faces", "Definition.ReplacementFace", "ReplacementFace", "Definition.TargetFace" }; break;
                case "FaceDraftFeature": paths = new[] { "Faces", "PullDirection", "DraftAngle", "NeutralPlane", "Direction" }; break;
                case "RibFeature": paths = new[] { "Profile", "Thickness", "ThicknessDirection", "Extent", "Direction", "IsWeb" }; break;
                case "EmbossFeature": paths = new[] { "Profile", "Depth", "EmbossType", "Face", "WrapFace" }; break;
                case "CornerRoundFeature": paths = new[] { "Definition", "Definition.EdgeSetCount" }; break;
                case "CoilFeature": paths = new[] { "ExtentType", "Profile", "AxisEntity", "Extent", "ClockwiseRotation", "AxisDirectionReversed", "FlatStartType", "FlatEndType", "TaperAngle", "Operation" }; break;
                case "SweepFeature": paths = new[] { "Definition.Profile", "Definition.Path", "Definition.SweepType", "Definition.Orientation", "Definition.TwistAngle", "Definition.TaperAngle", "Definition.Operation" }; break;
                case "MirrorFeature": paths = new[] { "Definition.MirrorPlane", "Definition.ParentFeatures", "Definition.SurfaceBodies", "Definition.RemoveOriginal" }; break;
                case "LoftFeature": paths = new[] { "Definition.Sections", "Definition.LoftRails", "Definition.Closed", "Definition.Operation" }; break;
                case "FromToExtent": paths = new[] { "FromEntity", "ToEntity", "ExtendFromFace", "ExtendToFace" }; break;
                default: throw new ArgumentException("unknown feature refusal: " + feature);
            }
            var fields = new List<string>();
            foreach (string path in paths)
            {
                try { fields.Add(path + (read(path) == null ? "=null" : "=read")); }
                catch (Exception) { fields.Add(path + "=unavailable"); }
            }
            return feature + ": source topology and options have no verified exact mapping; " + String.Join(", ", fields.ToArray());
        }

        public static string TaperRefusal(double degrees, string side)
        {
            if (double.IsNaN(degrees) || double.IsInfinity(degrees))
                return "ExtrudeFeature: " + side + " taper angle is not finite";
            return "ExtrudeFeature: " + side + " taper angle " + degrees.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
                + " degrees has no verified Inventor/SolidCraft sign and corner mapping";
        }

        // A null COM result is not evidence of a usable property. Keep every
        // attempted spelling in the refusal so the next source probe is actionable.
        public static object FlangeRead(string field, Func<string, object> read, params string[] paths)
        {
            foreach (string path in paths)
            {
                try { object value = read(path); if (value != null) return value; }
                catch (Exception) { }
            }
            throw new InvalidOperationException("flange " + field + " unavailable; tried " + String.Join(", ", paths));
        }

        public static string FlangeOption(string option, string value)
        {
            switch (option + ":" + value)
            {
                // Inventor datum names mean what SolidCraft's height_from names mean, so the
                // height is written unchanged. The tangent datum was never measured.
                case "height datum:kHeightDatumOuter": return "outer";
                case "height datum:kHeightDatumInner": return "inner";
                case "height datum:kOuterVirtualSharp": return "outer";
                case "height datum:kInnerVirtualSharp": return "inner";
                case "relief:kRectangularReliefShape": return "rectangular";
                case "relief:kRoundReliefShape": return "obround";
                case "relief:kTearReliefShape": return "tear";
                default: throw new InvalidOperationException("flange " + option + " has no exact mapping: " + value);
            }
        }

        // HeightExtent.Type of an edge flange. Only a plain distance has a sheet.flange
        // parameter (height + height_from); every other extent is refused by its own name.
        public static void FlangeRequireDistanceExtent(string extentType)
        {
            if (extentType == "kFlangeDistanceExtent") return;
            string what;
            switch (extentType)
            {
                case "kFlangeLegacyDistanceExtent": what = "legacy distance, no readable height datum"; break;
                case "kFlangeToExtent": what = "to-entity"; break;
                case "kToNextExtent": what = "to-next"; break;
                case "kToExtent": what = "to-face/to-entity (ToEntity)"; break;
                case "kFromToExtent": what = "from-to"; break;
                case "kThroughAllExtent": what = "through-all"; break;
                case "kToSurfaceExtent": what = "to-surface"; break;
                default: what = "unrecognised"; break;
            }
            throw new InvalidOperationException("flange height extent type " + extentType + " (" + what
                + ") has no sheet.flange equivalent; only kFlangeDistanceExtent maps to height + height datum");
        }

        /// <summary>
        /// SolidCraft position for an Inventor BendPositionEnum name. Only a position confirmed
        /// against bodies Inventor built is mapped (docs/inventor-bend-positions.md):
        /// kBendPositionOutsideBaseFace keeps the flange's outer face on the picked edge, which
        /// is SolidCraft's "inside", at 60 and 90 degrees. No other name or angle is inferred.
        /// </summary>
        public static string FlangePosition(string position, double angleRad)
        {
            string refusal = "flange bend position " + position;
            if (position != "kBendPositionOutsideBaseFace")
                throw new InvalidOperationException(refusal + " is not supported yet: not verified yet");
            double angle = Units.RadToDeg(angleRad);
            if (!(angle > 0 && angle <= 90 + 1e-6))
                throw new InvalidOperationException(refusal + " past 90 degrees is not supported yet: not verified yet");
            return "inside";
        }

        public static JObj FlangeDimensions(double heightCm, double angleRad, double radiusCm)
        {
            double angle = Units.RadToDeg(angleRad);
            if (!(heightCm > 0) || double.IsInfinity(heightCm) || !(angle > 0 && angle <= 180)
                || !(radiusCm >= 0) || double.IsInfinity(radiusCm))
                throw new InvalidOperationException("flange distance, angle, or bend radius is invalid");
            return new JObj().Add("height", Units.CmToMm(heightCm)).Add("angle", angle)
                .Add("radius", Units.CmToMm(radiusCm));
        }

        public static JObj Plane(double[] originCm, double[] xDir, double[] yDir)
        {
            double[] originMm = new double[] { Units.CmToMm(originCm[0]), Units.CmToMm(originCm[1]), Units.CmToMm(originCm[2]) };
            double[] x = Geo.Normalize(xDir);
            double[] y = Geo.Normalize(yDir);
            JObj plane = new JObj()
                .Add("origin", new JArr(originMm[0], originMm[1], originMm[2]))
                .Add("x_dir", Units.Vector3(x[0], x[1], x[2]))
                .Add("y_dir", Units.Vector3(y[0], y[1], y[2]));
            double offset;
            string standard = Geo.ClassifyPlane(originMm, x, y, out offset);
            if (standard != null)
            {
                plane.Add("standard", standard);
                plane.Add("offset_mm", offset);
            }
            return plane;
        }

        // Chords approximate only the containment query, never the exported geometry.
        // Clearance exceeds the arc sagitta, so accepted points are inside the true boundary.
        public static void AddArcBoundary(Loop loop, double x, double y, double radius, double start, double sweep)
        {
            int n = Math.Max(1, (int)Math.Ceiling(Math.Abs(sweep) / 0.006));
            loop.BoundaryError = Math.Max(loop.BoundaryError, radius * (1 - Math.Cos(Math.Abs(sweep) / n / 2)));
            for (int i = 0; i < n; i++)
            {
                double a = start + sweep*i/n, b = start + sweep*(i+1)/n;
                loop.Boundary.Add(new[] { x+radius*Math.Cos(a), y+radius*Math.Sin(a),
                    x+radius*Math.Cos(b), y+radius*Math.Sin(b) });
            }
        }

        public const int MaxNurbsBoundarySegments = 20000;

        /// <summary>
        /// Adds a B-spline (or rational B-spline with positive weights) to a loop boundary as chords.
        /// The curve is split into Bezier pieces by knot insertion and each piece is halved (de Casteljau)
        /// until every control point lies within tolerance of the chord. A Bezier piece lies in the convex hull
        /// of its control points (weights positive), and distance to a segment is convex, so the whole piece
        /// lies within that distance of its chord: BoundaryError grows by exactly that rigorous bound.
        /// Tolerance defaults to 1e-6 of the pole extent. Exceeding the segment cap refuses by name.
        /// </summary>
        public static void AddNurbsBoundary(Loop loop, NurbsData curve, double tolerance)
        {
            int p = curve.Degree, n = curve.Poles.Length/2;
            bool rational = curve.Weights.Length > 0;
            double minX = double.MaxValue, minY = double.MaxValue, maxX = -double.MaxValue, maxY = -double.MaxValue;
            for (int i = 0; i < n; i++)
            {
                minX = Math.Min(minX, curve.Poles[2*i]); maxX = Math.Max(maxX, curve.Poles[2*i]);
                minY = Math.Min(minY, curve.Poles[2*i+1]); maxY = Math.Max(maxY, curve.Poles[2*i+1]);
            }
            double extent = Math.Max(maxX-minX, maxY-minY);
            if (!(tolerance > 0)) tolerance = extent*1e-6;
            if (!(tolerance > 0)) throw new InvalidOperationException("nurbs_boundary_degenerate: all poles coincide");
            // Homogeneous control points (w*x, w*y, w).
            var pts = new List<double[]>();
            for (int i = 0; i < n; i++)
            {
                double w = rational ? curve.Weights[i] : 1;
                if (!(w > 0)) throw new InvalidOperationException("nurbs_boundary_weights: nonpositive weight breaks the convex-hull bound");
                pts.Add(new[] { w*curve.Poles[2*i], w*curve.Poles[2*i+1], w });
            }
            var knots = new List<double>(curve.Knots);
            // Boehm knot insertion until every interior knot has multiplicity p: Bezier pieces then
            // are the groups pts[s*p .. s*p+p].
            while (true)
            {
                double u = 0; int mult = 0; bool found = false;
                for (int i = p+1; i < pts.Count && !found; i++)
                {
                    if (!(knots[i] > knots[p] && knots[i] < knots[pts.Count])) continue;
                    int m = 0;
                    foreach (double k in knots) if (k == knots[i]) m++;
                    if (m > p) throw new InvalidOperationException("nurbs_boundary_knots: interior knot multiplicity above the degree");
                    if (m < p) { u = knots[i]; mult = m; found = true; }
                }
                if (!found) break;
                int span = p;
                while (!(knots[span] <= u && u < knots[span+1])) span++;
                var q = new List<double[]>();
                for (int i = 0; i <= pts.Count; i++)
                {
                    if (i <= span-p) q.Add(pts[i]);
                    else if (i > span-mult) q.Add(pts[i-1]);
                    else
                    {
                        double a = (u-knots[i])/(knots[i+p]-knots[i]);
                        var r = new double[3];
                        for (int c = 0; c < 3; c++) r[c] = a*pts[i][c]+(1-a)*pts[i-1][c];
                        q.Add(r);
                    }
                }
                knots.Insert(span+1, u);
                pts = q;
            }
            if ((pts.Count-1) % p != 0) throw new InvalidOperationException("nurbs_boundary_knots: pieces do not split into Bezier segments");
            int emitted = 0;
            double worst = 0;
            for (int s = 0; s < (pts.Count-1)/p; s++)
            {
                // Zero-length parameter pieces cannot occur: knots are distinct after insertion.
                var stack = new Stack<double[][]>();
                var piece = new double[p+1][];
                for (int i = 0; i <= p; i++) piece[i] = pts[s*p+i];
                stack.Push(piece);
                while (stack.Count > 0)
                {
                    double[][] b = stack.Pop();
                    double dev = BezierChordDeviation(b);
                    if (dev > tolerance)
                    {
                        if (emitted + stack.Count + 2 > MaxNurbsBoundarySegments)
                            throw new InvalidOperationException("nurbs_boundary_segment_cap: needs more than "
                                + MaxNurbsBoundarySegments + " chords for tolerance " + tolerance.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
                        double[][] left = new double[p+1][], right = new double[p+1][];
                        var work = new double[p+1][];
                        for (int i = 0; i <= p; i++) work[i] = b[i];
                        left[0] = work[0]; right[p] = work[p];
                        for (int level = 1; level <= p; level++)
                        {
                            for (int i = 0; i <= p-level; i++)
                            {
                                var m = new double[3];
                                for (int c = 0; c < 3; c++) m[c] = 0.5*(work[i][c]+work[i+1][c]);
                                work[i] = m;
                            }
                            left[level] = work[0]; right[p-level] = work[p-level];
                        }
                        // Push right first so the left half is emitted first (loop order).
                        stack.Push(right); stack.Push(left);
                        continue;
                    }
                    worst = Math.Max(worst, dev);
                    double[] a0 = Project(b[0]), a1 = Project(b[p]);
                    loop.Boundary.Add(new[] { a0[0], a0[1], a1[0], a1[1] });
                    emitted++;
                }
            }
            loop.BoundaryError = Math.Max(loop.BoundaryError, worst);
        }

        private static double[] Project(double[] h) { return new[] { h[0]/h[2], h[1]/h[2] }; }

        // Largest distance of a Bezier piece's control points from the segment first-to-last.
        private static double BezierChordDeviation(double[][] b)
        {
            double[] a = Project(b[0]), e = Project(b[b.Length-1]);
            double vx = e[0]-a[0], vy = e[1]-a[1], d = vx*vx+vy*vy, worst = 0;
            for (int i = 1; i < b.Length-1; i++)
            {
                double[] q = Project(b[i]);
                double t = d == 0 ? 0 : Math.Max(0, Math.Min(1, ((q[0]-a[0])*vx+(q[1]-a[1])*vy)/d));
                double ax = q[0]-a[0]-t*vx, ay = q[1]-a[1]-t*vy;
                worst = Math.Max(worst, Math.Sqrt(ax*ax+ay*ay));
            }
            return worst;
        }

        public static double[] InteriorPoint(Region region)
        {
            var edges = region.Loops.SelectMany(l => l.Boundary).ToList();
            if (edges.Count == 0) throw new InvalidOperationException("empty region boundary");
            double scale = edges.Max(e => Math.Max(Math.Abs(e[2]-e[0]), Math.Abs(e[3]-e[1])));
            double margin = Math.Max(1e-7, Math.Max(scale*1e-7, region.Loops.Max(l => l.BoundaryError)*4));
            foreach (double[] edge in edges)
            {
                double dx = edge[2]-edge[0], dy = edge[3]-edge[1], length = Math.Sqrt(dx*dx+dy*dy);
                if (length == 0) continue;
                for (double offset = length/4; offset > margin*2; offset /= 2)
                foreach (int side in new[] { -1, 1 })
                {
                    double x = (edge[0]+edge[2])/2-side*dy/length*offset;
                    double y = (edge[1]+edge[3])/2+side*dx/length*offset;
                    bool inside = false, safe = true;
                    foreach (double[] e in edges)
                    {
                        if ((e[1]>y) != (e[3]>y) && x < e[0]+(y-e[1])*(e[2]-e[0])/(e[3]-e[1])) inside = !inside;
                        double vx=e[2]-e[0], vy=e[3]-e[1], d=vx*vx+vy*vy;
                        double t=d==0 ? 0 : Math.Max(0, Math.Min(1, ((x-e[0])*vx+(y-e[1])*vy)/d));
                        double ax=x-e[0]-t*vx, ay=y-e[1]-t*vy;
                        if (ax*ax+ay*ay <= margin*margin) { safe=false; break; }
                    }
                    if (safe && inside) return new[] { x,y };
                }
            }
            throw new InvalidOperationException("no interior point with verified boundary clearance");
        }

        public static JArr Profiles(IList<Region> regions)
        {
            JArr result = new JArr();
            foreach (Region region in regions)
            {
                if (region.SourceRegionCount > regions.Count)
                    throw new InvalidOperationException("profile_region_selection_mismatch: fewer regions than the source profile");
                if (region.Point != null) { result.Add(new JObj().Add("point", Units.Point2Mm(region.Point[0], region.Point[1]))); continue; }
                JArr loops = new JArr();
                foreach (Loop l in region.Loops)
                {
                    JArr curves = new JArr();
                    foreach (string c in l.Curves) curves.Add(c);
                    JObj loop = new JObj().Add("outer", l.Outer).Add("curves", curves);
                    l.StateReversed(delegate(JArr reversed) {
                        if (reversed.Count > 0) loop.Add("reversed", reversed);
                        else loop.Remove("reversed");
                    });
                    loops.Add(loop);
                }
                result.Add(new JObj().Add("loops", loops));
            }
            return result;
        }

        public static IList<Region> SelectLineRegions(IList<Region> source,
            IList<double[]> lines, IDictionary<string, double[]> boundary, bool trimmed)
        {
            IList<Region> cells = ExactLineRegions(source, lines, boundary);
            if (cells.Count < source.Count)
                throw new InvalidOperationException("profile_region_selection_mismatch: fewer cells than the source profile");
            bool splitBoundary = false;
            foreach (double[] a in boundary.Values) foreach (double[] b in lines)
            {
                double dx = a[2]-a[0], dy = a[3]-a[1], ex = b[2]-b[0], ey = b[3]-b[1];
                double den = dx*ey-dy*ex;
                if (den == 0) continue;
                double t = ((b[0]-a[0])*ey-(b[1]-a[1])*ex)/den;
                double u = ((b[0]-a[0])*dy-(b[1]-a[1])*dx)/den;
                if (t > 0 && t < 1 && u >= 0 && u <= 1) splitBoundary = true;
            }
            IList<Region> selected = trimmed || splitBoundary || cells.Count != source.Count ? cells : source;
            foreach (Region region in selected) region.SourceRegionCount = source.Count;
            return selected;
        }

        // Vertical slabs through the complete line arrangement. Between consecutive
        // vertex/intersection x coordinates, line ordering cannot change. Each open
        // y interval is strictly inside one cell; parity tests use the actual loops.
        public static IList<Region> ExactLineRegions(IList<Region> regions,
            IList<double[]> lines, IDictionary<string, double[]> boundary)
        {
            List<double> xs = new List<double>();
            foreach (double[] a in lines) { xs.Add(a[0]); xs.Add(a[2]); }
            foreach (double[] a in lines) foreach (double[] b in lines)
            {
                double dx = a[2]-a[0], dy = a[3]-a[1], ex = b[2]-b[0], ey = b[3]-b[1];
                double den = dx*ey-dy*ex;
                if (den == 0) continue;
                double t = ((b[0]-a[0])*ey-(b[1]-a[1])*ex)/den;
                double u = ((b[0]-a[0])*dy-(b[1]-a[1])*dx)/den;
                if (t >= 0 && t <= 1 && u >= 0 && u <= 1) xs.Add(a[0]+t*dx);
            }
            xs.Sort();
            List<Region> result = new List<Region>();
            List<double[]> cells = new List<double[]>();
            List<int> roots = new List<int>();
            for (int i=1; i<xs.Count; i++)
            {
                if (xs[i] <= xs[i-1]) continue;
                double x = xs[i-1]+(xs[i]-xs[i-1])/2;
                if (!(x > xs[i-1] && x < xs[i])) throw new InvalidOperationException("profile slab cannot be resolved exactly");
                List<double> ys = new List<double>();
                foreach (double[] a in lines)
                    if (x > Math.Min(a[0],a[2]) && x < Math.Max(a[0],a[2]))
                        ys.Add(a[1]+(x-a[0])*(a[3]-a[1])/(a[2]-a[0]));
                ys.Sort();
                for (int j=1; j<ys.Count; j++)
                {
                    if (ys[j] <= ys[j-1]) continue;
                    double y = ys[j-1]+(ys[j]-ys[j-1])/2;
                    if (!(y > ys[j-1] && y < ys[j])) throw new InvalidOperationException("profile interval cannot be resolved exactly");
                    bool selected = false;
                    foreach (Region region in regions)
                    {
                        bool inside = false;
                        foreach (Loop loop in region.Loops) foreach (string id in loop.Curves)
                        {
                            double[] a = boundary[id];
                            if ((a[0] > x) != (a[2] > x))
                            {
                                double hit = a[1]+(x-a[0])*(a[3]-a[1])/(a[2]-a[0]);
                                if (hit > y) inside = !inside;
                            }
                        }
                        if (inside) selected = true;
                    }
                    if (selected)
                    {
                        double[] low = null, high = null;
                        foreach (double[] a in lines)
                        {
                            if (!(x > Math.Min(a[0],a[2]) && x < Math.Max(a[0],a[2]))) continue;
                            double hit = a[1]+(x-a[0])*(a[3]-a[1])/(a[2]-a[0]);
                            if (hit == ys[j-1]) low = a;
                            if (hit == ys[j]) high = a;
                        }
                        double xl=xs[i-1], xr=xs[i];
                        double bl=LineY(low,xl), tl=LineY(high,xl), br=LineY(low,xr), tr=LineY(high,xr);
                        int index = result.Count;
                        roots.Add(index);
                        for (int k=0; k<cells.Count; k++)
                        {
                            double[] prev=cells[k];
                            if (prev[1] != xl) continue;
                            double lo=Math.Max(prev[4],bl), hi=Math.Min(prev[5],tl);
                            if (!(hi>lo)) continue;
                            bool blocked=false;
                            foreach (double[] a in lines)
                                if (a[0]==xl && a[2]==xl && Math.Min(a[1],a[3])<hi && Math.Max(a[1],a[3])>lo) blocked=true;
                            if (blocked) continue;
                            int root=k;
                            while (roots[root]!=root) root=roots[root];
                            roots[root]=index;
                        }
                        cells.Add(new double[] {xl,xr,bl,tl,br,tr});
                        result.Add(new Region { Point = new double[] { x,y } });
                    }
                }
            }
            if (result.Count == 0) throw new InvalidOperationException("profile has no strictly interior line cell");
            List<Region> unique = new List<Region>();
            for (int i=0; i<result.Count; i++) if (roots[i]==i) unique.Add(result[i]);
            return unique;
        }

        private static double LineY(double[] line, double x)
        {
            return line[1]+(x-line[0])*(line[3]-line[1])/(line[2]-line[0]);
        }

        /// <summary>The operation name for the neutral model, or null for an operation it has no word for.</summary>
        public static string Operation(string inventorOperation)
        {
            switch (inventorOperation)
            {
                case "join": return "join";
                case "cut": return "cut";
                case "intersect": return "intersect";
                case "newbody": return "new";
                default: return null;
            }
        }

        // All selected regions belong to one source feature and stay together in
        // one solid.extrude. A new-body extrude is refused only when its regions
        // form disconnected groups: Inventor then keeps one multi-lump body
        // (X01a/X01b: one 2000 mm3 body from two separate squares) while SolidCraft
        // makes one body per group. Regions that share an edge or filled area form a single lump in both applications.
        // Regions selected by interior point carry no loops and cannot be judged here.
        public static string CheckedExtrudeOperation(string operation, IList<Region> regions)
        {
            if (operation != "new" || regions == null || regions.Count < 2) return operation;
            if (regions.Any(region => region.Point != null && region.Loops.Count == 0)) return operation;
            bool[] reached = new bool[regions.Count];
            reached[0] = true;
            Queue<int> pending = new Queue<int>();
            pending.Enqueue(0);
            while (pending.Count > 0)
            {
                int i = pending.Dequeue();
                for (int j = 0; j < regions.Count; j++)
                    if (!reached[j] && RegionsTouch(regions[i], regions[j]))
                    { reached[j] = true; pending.Enqueue(j); }
            }
            if (reached.Any(value => !value))
                throw new InvalidOperationException("MultiRegionNewBody: a new-body extrude of " + regions.Count +
                    " profile regions with disconnected groups is one multi-lump body in Inventor but one body per group in SolidCraft; skipped");
            return operation;
        }

        public static JObj FlangeRelief(string shape, double widthCm, double depthCm)
        {
            string mapped = shape == "kStraightBendReliefShape" || shape == "kRectangularReliefShape" ? "rectangular" :
                shape == "kRoundBendReliefShape" || shape == "kRoundReliefShape" ? "obround" :
                shape == "kTearReliefShape" || shape == "kTearBendReliefShape" ? "tear" : null;
            if (mapped == null) throw new InvalidOperationException("flange relief shape " + shape);
            if (mapped != "tear" && (!(widthCm > 0) || !(depthCm > 0) ||
                Double.IsInfinity(widthCm) || Double.IsInfinity(depthCm) ||
                (mapped == "obround" && depthCm < widthCm/2)))
                throw new InvalidOperationException("flange relief dimensions cannot be expressed exactly");
            JObj result = new JObj().Add("bend_relief_shape", mapped);
            if (mapped != "tear") result.Add("relief_width", Units.CmToMm(widthCm)).Add("relief_depth", Units.CmToMm(depthCm));
            return result;
        }

        // Filled-area containment uses all loops, so an island inside an unselected
        // hole is still disconnected. Boundary is also available for circles.
        private static bool Inside(Region r, double x, double y)
        {
            foreach (double[] e in r.Loops.SelectMany(l => l.Boundary))
                if (Math.Abs(Cross(x-e[0],y-e[1],e[2]-e[0],e[3]-e[1])) < 1e-12 &&
                    x >= Math.Min(e[0],e[2])-1e-9 && x <= Math.Max(e[0],e[2])+1e-9 &&
                    y >= Math.Min(e[1],e[3])-1e-9 && y <= Math.Max(e[1],e[3])+1e-9) return false;
            bool inside = false;
            foreach (Loop loop in r.Loops) foreach (double[] e in loop.Boundary)
                if ((e[1] > y) != (e[3] > y) &&
                    x < e[0] + (y-e[1])*(e[2]-e[0])/(e[3]-e[1])) inside = !inside;
            return inside;
        }

        private static double Cross(double x, double y, double u, double v) { return x*v-y*u; }

        private static bool RegionsTouch(Region a, Region b)
        {
            foreach (Loop x in a.Loops) foreach (Loop y in b.Loops)
            {
                if (x.Curves.Any(id => y.Curves.Contains(id))) return true;
                foreach (BoundaryPiece p in x.Pieces) foreach (BoundaryPiece q in y.Pieces)
                    if (p.Parent != null && p.Parent == q.Parent &&
                        Math.Max(p.Min, q.Min) < Math.Min(p.Max, q.Max) - 1e-9) return true;
                foreach (double[] p in x.Boundary) foreach (double[] q in y.Boundary)
                {
                    double dx=p[2]-p[0], dy=p[3]-p[1], ex=q[2]-q[0], ey=q[3]-q[1];
                    double det=Cross(dx,dy,ex,ey), ux=q[0]-p[0], uy=q[1]-p[1];
                    if (Math.Abs(det) > 1e-12)
                    {
                        double t=Cross(ux,uy,ex,ey)/det, u=Cross(ux,uy,dx,dy)/det;
                        if (t>1e-9 && t<1-1e-9 && u>1e-9 && u<1-1e-9) return true;
                    }
                    else if (Math.Abs(Cross(ux,uy,dx,dy)) < 1e-12)
                    {
                        double length=dx*dx+dy*dy;
                        if (length > 1e-18 && Math.Max(0,(ux*dx+uy*dy)/length) <
                            Math.Min(1,((q[2]-p[0])*dx+(q[3]-p[1])*dy)/length)-1e-9) return true;
                        if (length > 1e-18 && Math.Max(0,((q[2]-p[0])*dx+(q[3]-p[1])*dy)/length) <
                            Math.Min(1,(ux*dx+uy*dy)/length)-1e-9) return true;
                    }
                }
            }
            return a.Loops.SelectMany(l => l.Boundary).Any(e => Inside(b,e[0],e[1])) ||
                b.Loops.SelectMany(l => l.Boundary).Any(e => Inside(a,e[0],e[1]));
        }

        public static JObj ToFaceExtent(double[] pointMm, bool extend, string direction)
        {
            if (pointMm == null || pointMm.Length != 3 ||
                pointMm.Any(v => Double.IsNaN(v) || Double.IsInfinity(v)))
                throw new InvalidOperationException("kToExtent: target point must have three finite coordinates");
            if (direction != "positive" && direction != "negative")
                throw new InvalidOperationException("kToExtent: unsupported direction " + direction);
            return new JObj().Add("type", "to").Add("to", pointMm)
                .Add("extend_to_face", extend).Add("direction", direction);
        }

        /// <summary>One distance, signed by direction: positive goes along the sketch normal.</summary>
        public static JObj DistanceExtent(double distanceCm, string direction)
        {
            double mm = Units.CmToMm(Math.Abs(distanceCm));
            if (mm <= 0) throw new InvalidOperationException("the distance is zero");
            return new JObj().Add("type", "distance").Add("distance_mm", mm).Add("direction", direction);
        }

        // Inventor 2016 SetDistanceExtentTwo takes no direction: its side is
        // opposite the first, even when ExtentTwo.Direction repeats the first.
        public static JObj InventorTwoSidesExtent(double firstCm, double secondCm,
            string firstDirection, bool flipped)
        {
            return DirectedTwoSidesExtent(firstCm, secondCm, firstDirection,
                FlipDirection(firstDirection), flipped);
        }

        public static object ExtrusionProperty(Func<string, object> read, params string[] names)
        {
            foreach (string name in names)
            {
                try { object value = read(name); if (value != null) return value; }
                catch (Exception) { }
            }
            throw new InvalidOperationException("Extrusion: could not read any of " + String.Join(", ", names));
        }

        public static JObj ParallelPlaneExtent(double fromCm, double toCm)
        {
            if (Double.IsNaN(fromCm) || Double.IsInfinity(fromCm) ||
                Double.IsNaN(toCm) || Double.IsInfinity(toCm))
                throw new InvalidOperationException("Extrusion: non-finite plane offset");
            return DistanceExtent(toCm - fromCm, toCm > fromCm ? "positive" : "negative");
        }

        public static JObj TwoSidesExtent(double distanceCm, double distance2Cm)
        {
            double a = Units.CmToMm(Math.Abs(distanceCm)), b = Units.CmToMm(Math.Abs(distance2Cm));
            if (a <= 0 || b <= 0) throw new InvalidOperationException("a distance is zero");
            return new JObj().Add("type", "two_sides").Add("distance_mm", a).Add("distance2_mm", b);
        }

        public static JObj DirectedTwoSidesExtent(double firstCm, double secondCm,
            string firstDirection, string secondDirection, bool flipped)
        {
            if ((firstDirection != "positive" && firstDirection != "negative") ||
                (secondDirection != "positive" && secondDirection != "negative") ||
                firstDirection == secondDirection)
                throw new InvalidOperationException("two-sided extrusion extents must have opposite directions");
            bool firstPositive = (firstDirection == "positive") != flipped;
            return TwoSidesExtent(firstPositive ? firstCm : secondCm, firstPositive ? secondCm : firstCm);
        }

        public static JObj ThroughAllExtent(string direction)
        {
            return new JObj().Add("type", "through_all").Add("direction", direction);
        }

        /// <summary>Flip positive and negative; symmetric stays.</summary>
        public static string FlipDirection(string direction)
        {
            if (direction == "positive") return "negative";
            if (direction == "negative") return "positive";
            return direction;
        }

        public static JObj Extrude(string id, string name, bool suppressed, string sketchId, IList<Region> regions, string operation, JObj extent, double taperDeg, double? taperTwoDeg = null, bool reverseTaperSides = false)
        {
            if (double.IsNaN(taperDeg) || double.IsInfinity(taperDeg))
                throw new InvalidOperationException(TaperRefusal(taperDeg, "first side"));
            if (taperTwoDeg.HasValue && (double.IsNaN(taperTwoDeg.Value) || double.IsInfinity(taperTwoDeg.Value)))
                throw new InvalidOperationException(TaperRefusal(taperTwoDeg.Value, "second side"));
            if (taperTwoDeg.HasValue && reverseTaperSides)
            {
                double first = taperDeg;
                taperDeg = taperTwoDeg.Value;
                taperTwoDeg = first;
            }
            JObj item = new JObj().Add("id", id).Add("name", name).Add("kind", "extrude").Add("suppressed", suppressed)
                .Add("sketch", sketchId).Add("profiles", Profiles(regions)).Add("source_region_count", regions.Count == 0 ? 0 : Math.Max(regions.Count, regions[0].SourceRegionCount)).Add("operation", operation)
                .Add("extent", extent).Add("taper_deg", Units.Clean(taperDeg));
            // An explicit zero prevents the emitter inheriting the first side angle.
            if (taperTwoDeg.HasValue) item.Add("taper2_deg", Units.Clean(taperTwoDeg.Value));
            return item;
        }

        public static JObj Revolve(string id, string name, bool suppressed, string sketchId, IList<Region> regions, string axisEntityId, double angleRad, string operation)
        {
            double deg = Units.RadToDeg(angleRad);
            if (double.IsNaN(deg) || double.IsInfinity(deg) || deg == 0 || Math.Abs(deg) > 360 + 1e-9) throw new InvalidOperationException("a revolve angle of " + deg + " degrees");
            return new JObj().Add("id", id).Add("name", name).Add("kind", "revolve").Add("suppressed", suppressed)
                .Add("sketch", sketchId).Add("profiles", Profiles(regions)).Add("source_region_count", regions.Count == 0 ? 0 : Math.Max(regions.Count, regions[0].SourceRegionCount))
                .Add("axis", new JObj().Add("type", "sketch_line").Add("entity", axisEntityId))
                .Add("angle_deg", deg).Add("operation", operation);
        }

        public static JObj Coil(string id, string name, bool suppressed, string sketch,
            IList<Region> regions, string axis, double pitchCm, double turns, bool clockwise,
            bool reversed, double taperRad, string operation)
        {
            if (double.IsNaN(pitchCm) || double.IsInfinity(pitchCm) || pitchCm <= 0 ||
                double.IsNaN(turns) || double.IsInfinity(turns) || turns <= 0)
                throw new InvalidOperationException("coil pitch and revolutions must be finite and positive");
            if (double.IsNaN(taperRad) || Math.Abs(taperRad) > 1e-12)
                throw new InvalidOperationException("coil taper has no exact SolidCraft command");
            if (regions.Count != 1 || regions[0].Loops.Count != 1)
                throw new InvalidOperationException("coil requires one profile without holes");
            return new JObj().Add("id", id).Add("name", name).Add("kind", "coil").Add("suppressed", suppressed)
                .Add("sketch", sketch).Add("profiles", Profiles(regions)).Add("source_region_count", regions.Count == 0 ? 0 : Math.Max(regions.Count, regions[0].SourceRegionCount)).Add("axis", axis)
                .Add("pitch_mm", Units.CmToMm(pitchCm)).Add("revolutions", turns)
                .Add("clockwise", clockwise).Add("reversed", reversed).Add("operation", operation);
        }

        public static JObj Sweep(string id, string name, bool suppressed, string sketch,
            IList<Region> regions, string pathSketch, IList<string> path, string orientation, string operation)
        {
            if (orientation != "perpendicular" && orientation != "parallel")
                throw new InvalidOperationException("sweep orientation has no exact translation");
            if (path.Count == 0) throw new InvalidOperationException("sweep path is empty");
            JArr curves = new JArr();
            foreach (string curve in path) curves.Add(curve);
            return new JObj().Add("id", id).Add("name", name).Add("kind", "sweep").Add("suppressed", suppressed)
                .Add("sketch", sketch).Add("profiles", Profiles(regions)).Add("source_region_count", regions.Count == 0 ? 0 : Math.Max(regions.Count, regions[0].SourceRegionCount)).Add("path_sketch", pathSketch)
                .Add("path", curves).Add("orientation", orientation).Add("operation", operation);
        }

        // Keep COM read failures tied to the feature and property, rather than the
        // runtime's unhelpful InvokeDispMethod/ForwardCallToInvokeMember frame.
        public static T RequiredEdgeValue<T>(string feature, string property, Func<T> read)
        {
            try
            {
                T value = read();
                if (object.Equals(value, null)) throw new InvalidOperationException("null value");
                return value;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(feature + "_read: " + property + ": " + ex.Message, ex);
            }
        }

        public static JObj Chamfer(string id, string name, bool suppressed, string type,
            double distanceCm, IList<double[]> pointsCm, double? second = null, bool? referenceFlip = null)
        {
            bool two = type == "kTwoDistancesChamfer", angle = type == "kDistanceAndAngleChamfer";
            if (type != "kEqualDistanceChamfer" && !two && !angle)
                throw new InvalidOperationException("Chamfer_definition: " + type + ": reference face for unequal-distance or distance-angle chamfer is not mapped exactly");
            if (two || angle)
            {
                if (!referenceFlip.HasValue || !second.HasValue || double.IsNaN(second.Value) || double.IsInfinity(second.Value) || second.Value <= 0 || (angle && second.Value >= Math.PI))
                    throw new InvalidOperationException("Chamfer_definition: " + type + ": valid size and exact reference face required");
            }
            if (double.IsNaN(distanceCm) || double.IsInfinity(distanceCm) || distanceCm <= 0)
                throw new InvalidOperationException("Chamfer_distance: expected finite positive distance");
            if (pointsCm == null || pointsCm.Count == 0)
                throw new InvalidOperationException("Chamfer_edges: no readable edges");
            JArr points = new JArr();
            foreach (double[] p in pointsCm)
            {
                ValidateEdgePoint(p, "Chamfer");
                points.Add(Units.Point3Mm(p[0], p[1], p[2]));
            }
            JObj result = new JObj().Add("id", id).Add("name", name).Add("kind", "chamfer")
                .Add("suppressed", suppressed).Add("distance_mm", Units.CmToMm(distanceCm)).Add("edges", points);
            if (two || angle) result.Add("reference_flip", referenceFlip.Value).Add(two ? "distance2_mm" : "angle_deg", two ? Units.CmToMm(second.Value) : Units.RadToDeg(second.Value));
            return result;
        }

        public static bool ChamferReferenceFlip(double referenceZ, double otherZ)
        {
            if (double.IsNaN(referenceZ) || double.IsInfinity(referenceZ) || double.IsNaN(otherZ) || double.IsInfinity(otherZ) || Math.Abs(referenceZ - otherZ) < 1e-8)
                throw new InvalidOperationException("Chamfer_reference_face: ambiguous upward face ordering");
            return referenceZ < otherZ;
        }

        private static void ValidateEdgePoint(double[] point, string feature)
        {
            if (point == null || point.Length != 3 || point.Any(v => double.IsNaN(v) || double.IsInfinity(v)))
                throw new InvalidOperationException(feature + "_edges: expected finite model-space point");
        }

        /// <summary>A fillet: each set is a radius (cm) and points (cm, model space), one on each edge.</summary>
        public static JObj Fillet(string id, string name, bool suppressed, IList<KeyValuePair<double, List<double[]>>> sets)
        {
            if (sets.Count == 0) throw new InvalidOperationException("a fillet with no edge sets");
            JArr edgeSets = new JArr();
            foreach (KeyValuePair<double, List<double[]>> s in sets)
            {
                if (double.IsNaN(s.Key) || double.IsInfinity(s.Key) || s.Key <= 0)
                    throw new InvalidOperationException("Fillet_radius: expected finite positive radius");
                if (s.Value == null || s.Value.Count == 0) throw new InvalidOperationException("a fillet with no readable edges");
                JArr edges = new JArr();
                foreach (double[] p in s.Value)
                {
                    ValidateEdgePoint(p, "Fillet");
                    edges.Add(new JObj().Add("point", Units.Point3Mm(p[0], p[1], p[2])));
                }
                edgeSets.Add(new JObj().Add("radius_mm", Units.CmToMm(s.Key)).Add("edges", edges));
            }
            return new JObj().Add("id", id).Add("name", name).Add("kind", "fillet").Add("suppressed", suppressed).Add("edge_sets", edgeSets).Add("tangent_chain", false);
        }

        public static JObj Hole(string id, string name, bool suppressed, string holeType, IList<double[]> positionsCm, double[] direction,
            double diameterCm, JObj extent, double cboreDiameterCm, double cboreDepthCm, double csinkDiameterCm, double csinkAngleRad)
        {
            if (positionsCm.Count == 0) throw new InvalidOperationException("a hole with no position");
            JArr positions = new JArr();
            foreach (double[] p in positionsCm) positions.Add(Units.Point3Mm(p[0], p[1], p[2]));
            double[] d = Geo.Normalize(direction);
            JObj o = new JObj().Add("id", id).Add("name", name).Add("kind", "hole").Add("suppressed", suppressed)
                .Add("hole_type", holeType).Add("positions", positions).Add("direction", Units.Vector3(d[0], d[1], d[2]))
                .Add("diameter_mm", Units.CmToMm(diameterCm)).Add("extent", extent);
            if (holeType == "counterbore")
            {
                o.Add("counterbore_diameter_mm", Units.CmToMm(cboreDiameterCm));
                o.Add("counterbore_depth_mm", Units.CmToMm(cboreDepthCm));
            }
            else if (holeType == "countersink")
            {
                o.Add("countersink_diameter_mm", Units.CmToMm(csinkDiameterCm));
                o.Add("countersink_angle_deg", Units.RadToDeg(csinkAngleRad));
            }
            return o;
        }

        // Selected features retain their own operation when replayed across the plane.
        public static void MirrorExportedSource(string name, JArr timeline)
        {
            int matches = 0;
            foreach (object entry in timeline)
            {
                JObj item = entry as JObj;
                if (item == null || Convert.ToString(item.Get("name")) != name) continue;
                if (Convert.ToString(item.Get("kind")) == "unsupported" ||
                    object.Equals(item.Get("suppressed"), true))
                    throw new InvalidOperationException("Mirror_features: " + name + " is not supported yet: source is refused or suppressed");
                matches++;
            }
            if (matches != 1)
                throw new InvalidOperationException("Mirror_features: " + name + " is not supported yet: source must be exported once before its mirror");
        }

        public static bool MirrorBodyCombine(bool removeOriginal, bool newBody)
        {
            if (removeOriginal)
                throw new InvalidOperationException("Mirror_remove_original: source removal has no exact mirror command mapping");
            return !newBody;
        }

        static readonly string[] MirrorReplayable = {
            "ExtrudeFeature", "RevolveFeature", "HoleFeature", "FilletFeature", "ChamferFeature" };

        public static void MirrorFeatureSources(string compute, IList<string> parentTypes)
        {
            if (compute != "kIdenticalCompute")
                throw new InvalidOperationException("Mirror_features: compute type " + compute + " is not replayed exactly (only identical)");
            // SolidCraft's solid.mirror replays the named features across the plane; these kinds are
            // ones the exporter writes as named timeline features of their own.
            foreach (string type in parentTypes)
                if (Array.IndexOf(MirrorReplayable, type) < 0)
                    throw new InvalidOperationException("Mirror_features: mirrored " + type + " is not supported yet: no exact replay path");
        }

        /// <summary>
        /// What was read of a refused mirror, for every refusal alike. It never decides replay support.
        /// <paramref name="read"/> gives "origin" and "normal" (three numbers in Inventor's units), "compute_type",
        /// and "count"; <paramref name="parent"/> gives "name" and "type" of a mirrored feature, counted from 1.
        /// </summary>
        public static JObj MirrorSourceValues(Func<string, object> read, Func<int, string, object> parent, JArr timeline)
        {
            SourceValues values = new SourceValues();
            // MirrorPlane writes both halves; each is read alone, so one failure keeps the other.
            JObj plane = new JObj();
            object origin = values.Observe("plane.origin", delegate {
                return MirrorPlane((double[])read("origin"), new[] { 0.0, 0, 1 }).Get("origin"); });
            if (origin != null) plane.Add("origin", origin);
            object normal = values.Observe("plane.normal", delegate {
                double[] vector = (double[])read("normal");
                JObj mapped = MirrorPlane(new double[3], vector);
                // Also false for a normal that isn't a number.
                double[] unit = Geo.Normalize(vector);
                if (!(Math.Abs(Geo.Dot(unit, unit) - 1) < 1e-9))
                    throw new InvalidOperationException("the normal has no direction");
                return mapped.Get("normal"); });
            if (normal != null) plane.Add("normal", normal);
            if (plane.Items.Count > 0) values.Read("plane", delegate { return plane; });

            values.Read("compute_type", delegate { return InventorName(read("compute_type")); });

            object count = values.Observe("features", delegate {
                int n = Convert.ToInt32(read("count"));
                if (n < 1) throw new InvalidOperationException("the list of mirrored features is empty");
                return n; });
            if (count == null) return values.Build();
            JArr features = new JArr();
            for (int i = 1; i <= (int)count; i++)
            {
                int index = i;
                string at = "features[" + i + "].";
                // An entry stays in the list even when nothing of it could be read: the order counts.
                JObj feature = new JObj();
                object name = values.Observe(at + "name", delegate { return parent(index, "name"); });
                object type = values.Observe(at + "type", delegate { return InventorName(parent(index, "type")); });
                object id = values.Observe(at + "id", delegate {
                    if (name == null) throw new InvalidOperationException("the name could not be read");
                    if (object.Equals(type, "SurfaceBody"))
                        throw new InvalidOperationException(name + " is a body, not a feature");
                    return MirrorSourceId((string)name, timeline); });
                if (id != null) feature.Add("id", id);
                if (name != null) feature.Add("name", name);
                if (type != null) feature.Add("type", type);
                features.Add(feature);
            }
            values.Read("features", delegate { return features; });
            return values.Build();
        }

        // A refused or suppressed source has an entry too, so it has an id here.
        private static object MirrorSourceId(string name, JArr timeline)
        {
            object id = null;
            int matches = 0;
            foreach (object entry in timeline)
            {
                JObj item = entry as JObj;
                if (item == null || Convert.ToString(item.Get("name")) != name) continue;
                id = item.Get("id");
                matches++;
            }
            if (matches == 0) throw new InvalidOperationException(name + " has no exported timeline entry");
            if (matches > 1) throw new InvalidOperationException(name + " has " + matches + " timeline entries");
            return id;
        }

        // Enum.ToString gives the bare number of a value it has no name for.
        private static object InventorName(object value)
        {
            string name = (string)value;
            if (!string.IsNullOrEmpty(name) && !char.IsLetter(name[0]))
                throw new InvalidOperationException("Inventor has no name for the value " + name);
            return string.IsNullOrEmpty(name) ? null : name;
        }

        public static string MirrorPrincipalPlane(double[] origin, double[] normal)
        {
            double[] n = Geo.Normalize(normal);
            for (int axis = 0; axis < 3; axis++)
                if (Math.Abs(Math.Abs(n[axis]) - 1) < 1e-12 &&
                    Math.Abs(n[(axis+1)%3]) < 1e-12 && Math.Abs(n[(axis+2)%3]) < 1e-12 &&
                    Math.Abs(origin[axis]) < 1e-12)
                    return new[] { "YZ", "XZ", "XY" }[axis];
            throw new InvalidOperationException("Mirror_plane: offset and oblique planes have no verified exact mapping");
        }

        public static JObj MirrorPlane(double[] origin, double[] normal)
        {
            if (origin == null || origin.Length != 3 || normal == null || normal.Length != 3)
                throw new InvalidOperationException("Mirror_plane: expected three coordinates");
            foreach (double value in origin)
                if (double.IsNaN(value) || double.IsInfinity(value))
                    throw new InvalidOperationException("Mirror_plane: nonfinite origin");
            double[] n = Geo.Normalize(normal);
            return new JObj().Add("origin", Units.Point3Mm(origin[0], origin[1], origin[2]))
                .Add("normal", Units.Vector3(n[0], n[1], n[2]));
        }

        public static JArr PatternSkips(bool[] suppressed, int count, int secondCount)
        {
            var skip = new JArr();
            bool any = Array.Exists(suppressed, delegate(bool value) { return value; });
            if (!any) return skip;
            if (secondCount != 1)
                throw new InvalidOperationException("pattern_skipped_instances: two-direction element ordering is unverified");
            // Inventor collections may include the seed or only the generated copies.
            int first = suppressed.Length == count ? 1 : suppressed.Length == count - 1 ? 2 : 0;
            if (first == 0)
                throw new InvalidOperationException("pattern_skipped_instances: element count differs from placement count");
            for (int i = 0; i < suppressed.Length; i++)
                if (suppressed[i])
                {
                    if (i + first == 1)
                        throw new InvalidOperationException("pattern_skipped_instances: seed suppression is not representable");
                    skip.Add(i + first);
                }
            return skip;
        }

        // Optimized copies repeat the seed geometry; adjusted instances recompute
        // termination against surrounding faces and cannot use rigid transforms.
        public static void RectangularPatternOptions(string compute, bool midplane)
        {
            if (compute != "kOptimizedCompute" && compute != "kIdenticalCompute")
                throw new InvalidOperationException("RectangularPatternFeature: pattern_compute_type: " + compute);
            if (midplane)
                throw new InvalidOperationException("RectangularPatternFeature: MidPlanePattern: centered instance placement is not mapped");
        }

        public static bool RectangularPatternExtent(string mode)
        {
            if (mode == "kDefault") return false;
            if (mode == "kFitted") return true;
            throw new InvalidOperationException("RectangularPatternFeature: pattern_spacing_type: " + mode +
                ": path-length and unknown placement are not mapped");
        }

        public static JObj PatternDirection(double[] vector, double count, double distanceCm,
            bool extent, bool natural)
        {
            if (double.IsNaN(count) || double.IsInfinity(count) || count < 1 || count != Math.Truncate(count) || count > 10000)
                throw new InvalidOperationException("pattern_count: expected an integer from 1 to 10000");
            if (double.IsNaN(distanceCm) || double.IsInfinity(distanceCm) || distanceCm <= 0)
                throw new InvalidOperationException("pattern_distance: expected a positive distance");
            double[] d = Geo.Normalize(vector);
            double sign = natural ? 1 : -1;
            return new JObj().Add("dir", Units.Vector3(sign*d[0], sign*d[1], sign*d[2]))
                .Add("count", (int)count).Add("distance", extent ? "count_extent" : "count_spacing")
                .Add(extent ? "extent" : "spacing", Units.CmToMm(distanceCm));
        }

        public static JObj Pattern(string id, string name, bool suppressed, bool circular,
            bool bodies, JArr parents, JObj parameters)
        {
            if (parents.Count == 0) throw new InvalidOperationException("pattern_parents: no readable parents");
            parameters.Add(bodies ? "bodies" : "features", parents).Add("name", name);
            return new JObj().Add("id", id).Add("name", name).Add("suppressed", suppressed)
                .Add("kind", circular ? "circular_pattern" : "rectangular_pattern").Add("parameters", parameters);
        }

        /// <summary>
        /// A feature the neutral model has no kind for. The schema's own name for the field is fusion_type; it holds the
        /// source application's type name, here Inventor's. source_type repeats it under a neutral name.
        /// </summary>
        public static string UnsupportedReason(string type)
        {
            switch (type)
            {
                case "CutFeature": return "SheetCut_unmapped: CutFeature sheet-metal cut profile, extent, material side, and across-bend behavior have no verified exact replay mapping; an ordinary solid extrusion cut cannot preserve these semantics";
                case "FaceFeature": return "sheet-metal face thickness, side, bend radius, and unfold rule are not translated";
                case "FlangeFeature": return "flange edges, distance/extent type, height reference, angle, bend radius, bend position, side/direction, and relief are not translated exactly";
                case "ContourFlangeFeature": return "contour flange profile, attachment edges, distance/extent type, side/direction, bend radius, relief, and unfold rule are not translated exactly";
                case "ChamferFeature": return "chamfer edge selection and distance/distance-angle definition are not translated";
                case "CoilFeature": return "coil axis, pitch, turns, taper, and end conditions are not translated";
                case "RectangularPatternFeature": return "rectangular pattern directions, spacing, count, and suppressed instances are not translated";
                case "CircularPatternFeature": return "circular pattern axis, angular spacing, and suppressed instances are not translated";
                case "SweepFeature": return "sweep path, orientation, and twist are not translated";
                case "SplitFeature": return "split tool and retained sides are not translated";
                case "ThickenFeature": return "thicken/offset direction, operation, distance, and input faces are not translated";
                case "ShellFeature": return "shell removed faces, thickness, and direction are not translated";
                case "MirrorFeature": return "mirror plane and source feature/body selection are not translated";
                case "LoftFeature": return "loft sections, rails, and end conditions are not translated";
                default: return "no exact geometry translation for " + type;
            }
        }

        public static JObj Unsupported(string id, string name, bool suppressed, string inventorType, string why)
        {
            JObj o = new JObj().Add("id", id).Add("name", name).Add("kind", "unsupported").Add("suppressed", suppressed)
                .Add("fusion_type", inventorType).Add("source_type", inventorType);
            if (!string.IsNullOrEmpty(why)) o.Add("reason", why);
            return o;
        }

        /// <summary>"length", "angle" or "unitless" for an Inventor unit string.</summary>
        public static string Quantity(string unit)
        {
            switch ((unit ?? "").Trim().ToLowerInvariant())
            {
                case "mm": case "cm": case "m": case "in": case "ft": case "yd": case "km": case "mil": case "um": case "micron": case "nm":
                    return "length";
                case "deg": case "rad": case "grad": case "arcmin": case "arcsec":
                    return "angle";
                default:
                    return "unitless";
            }
        }

        /// <summary>Drop a trailing "ul" (Inventor's unitless marker); SolidCraft reads a plain number.</summary>
        public static string NormalizeExpression(string expression)
        {
            string e = (expression ?? "").Trim();
            if (e.EndsWith(" ul", StringComparison.Ordinal)) e = e.Substring(0, e.Length - 3).TrimEnd();
            return e;
        }

        /// <summary>A parameter. rawValue is Inventor's internal value: cm for a length, radians for an angle.</summary>
        public static JObj Parameter(string name, string kind, string expression, string unit, double rawValue, string comment)
        {
            string quantity = Quantity(unit);
            double value = rawValue;
            if (quantity == "length") value = Units.CmToMm(rawValue);
            else if (quantity == "angle") value = Units.RadToDeg(rawValue);
            else value = Units.Clean(rawValue);
            JObj o = new JObj().Add("name", name).Add("kind", kind).Add("expression", NormalizeExpression(expression))
                .Add("unit", quantity == "unitless" ? "" : unit).Add("quantity", quantity).Add("value", value);
            if (!string.IsNullOrEmpty(comment)) o.Add("comment", comment);
            return o;
        }

        public static JObj Body(string name, double volumeCm3, double areaCm2, double[] centerCm)
        {
            JObj body = new JObj().Add("name", name).Add("volume_mm3", Units.Cm3ToMm3(volumeCm3)).Add("area_mm2", Units.Cm2ToMm2(areaCm2));
            if (centerCm != null) body.Add("center_of_mass_mm", Units.Point3Mm(centerCm[0], centerCm[1], centerCm[2]));
            return body;
        }

        public static JObj Root(string appVersion, string document, JArr parameters, JArr timeline, JArr bodies, IList<string> warnings, JArr workGeometry)
        {
            JArr w = new JArr();
            foreach (string s in warnings) w.Add(s);
            JObj root = new JObj().Add("schema", Schema)
                .Add("source", new JObj().Add("app", "inventor").Add("app_version", appVersion).Add("document", document).Add("up_axis", "Y"))
                .Add("units", "mm").Add("require_complete_timeline", true).Add("parameters", parameters).Add("timeline", timeline).Add("bodies", bodies).Add("warnings", w);
            if (workGeometry != null && workGeometry.Count > 0) root.Add("work_geometry", workGeometry);
            return root;
        }

        /// <summary>A work plane, axis or point, recorded outside the timeline (the neutral model has no kind for them).</summary>
        public static JObj WorkGeometry(string kind, string name, bool suppressed, double[] a, double[] b)
        {
            JObj o = new JObj().Add("kind", kind).Add("name", name).Add("suppressed", suppressed);
            if (a != null) o.Add("origin", Units.Point3Mm(a[0], a[1], a[2]));
            if (b != null) o.Add("direction", Units.Vector3(b[0], b[1], b[2]));
            return o;
        }
    }
}
