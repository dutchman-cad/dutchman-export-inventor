using System;

namespace Dutchman.Export
{
    /// <summary>One active assembly joint as it was read. Lengths are in mm and angles in degrees.</summary>
    public sealed class JointRecord
    {
        public string Name;
        /// <summary>The model's joint type; see JointCompatibility.Kind.</summary>
        public string Kind;
        public ConstraintEntity A;
        public ConstraintEntity B;
        /// <summary>The directions the two sides are aligned by; null when not read.</summary>
        public ConstraintEntity AlignA;
        public ConstraintEntity AlignB;
        public JArr TurnLimits;
        public JArr TravelLimits;
        /// <summary>The joint's current position; null when it could not be read.</summary>
        public double? Turn;
        public double? Travel;
        public double? Gap;
        public bool Locked;
    }

    // Origin geometry is resolved by the Inventor adapter in assembly coordinates, in mm.
    public static class JointCompatibility
    {
        public static string Kind(string type)
        {
            switch (type)
            {
                case "kRigidJointType": return "rigid";
                case "kRotationalJointType": return "revolute";
                case "kSlideJointType":
                case "kSliderJointType": return "slider";
                case "kCylindricalJointType": return "cylindrical";
                case "kPlanarJointType": return "planar";
                case "kBallJointType": return "ball";
                default: throw new InvalidOperationException("unsupported assembly joint type " + type);
            }
        }

        public static string MissingPoint(string geometry, string intentType, string intent)
        {
            // A plane root, bounding-box midpoint or Face.PointOnFace is not an area centroid.
            return "joint origin intent has no evaluated point (" + geometry + ", intent "
                + intentType + "/" + intent + "); no exact point/area centroid read is available";
        }

        /// <summary>
        /// The joint where its parts stand. SolidCraft counts an as-built joint from there, so Inventor's limits
        /// are moved by the joint's current position. Limits whose direction the parts don't show are left out
        /// with a note; a joint whose axes don't fit its parts throws.
        /// </summary>
        public static JObj Map(JointRecord r, System.Collections.Generic.IList<string> notes)
        {
            string kind = r.Kind;
            if (r.Locked && kind != "rigid")
            {
                notes.Add(r.Name + ": the " + kind + " joint is locked in Inventor; exported as a rigid joint");
                kind = "rigid";
            }
            JObj a = Frame(r.A, kind), b = Frame(r.B, kind);
            if (r.A.Occurrence == r.B.Occurrence)
                throw new InvalidOperationException("joint joins an occurrence to itself, or to a subassembly it moves with");
            CheckAsBuiltAxes(kind, a, b);
            var limits = new JArr();
            double[] z = (double[])a.Get("z"), pa = (double[])a.Get("point"), pb = (double[])b.Get("point");
            if (kind == "revolute" || kind == "cylindrical")
                limits.Add(About(r, "turn", r.TurnLimits, r.Turn, Turned(r, z), 0, 360, 1e-3, " degrees", notes));
            if (kind == "slider" || kind == "cylindrical")
                limits.Add(About(r, "travel", r.TravelLimits, r.Travel, ConstraintMapper.Along(pa, pb, z), r.Gap ?? 0, 0, 1e-4, " mm", notes));
            if (kind == "planar" || kind == "ball") { limits.Add(null); limits.Add(null); limits.Add(null); }
            return new JObj().Add("name", r.Name).Add("type", kind)
                .Add("as_built", true).Add("a", a).Add("b", b).Add("limits", limits);
        }

        /// <summary>The turn from side A's alignment to side B's about z, or null when it can't be measured.</summary>
        private static double? Turned(JointRecord r, double[] z)
        {
            if (r.AlignA == null || r.AlignB == null || r.AlignA.Dir == null || r.AlignB.Dir == null) return null;
            if (r.AlignA.Occurrence == null || r.AlignB.Occurrence == null) return null; // not known where it stands
            double[] u = r.AlignA.Dir, v = r.AlignB.Dir;
            double along = ConstraintMapper.Dot(ConstraintMapper.Cross(u, v), z), across = ConstraintMapper.Dot(u, v)
                - ConstraintMapper.Dot(u, z) * ConstraintMapper.Dot(v, z);
            if (Math.Abs(along) < 1e-9 && Math.Abs(across) < 1e-9) return null;
            return Math.Atan2(along, across) * 180 / Math.PI;
        }

        /// <summary>
        /// Limits counted from where the part stands, or null without limits. <paramref name="measured"/> is the
        /// position along our axis; it only tells which way Inventor counts.
        /// </summary>
        private static JArr About(JointRecord r, string channel, JArr limits, double? now, double? measured, double gap,
            double period, double tolerance, string unit, System.Collections.Generic.IList<string> notes)
        {
            if (limits == null) return null;
            double low = (double)limits[0], high = (double)limits[1];
            string left = r.Name + ": joint exported without its " + channel + " limits, "
                + low.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + " to "
                + high.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + unit + ": ";
            if (now == null) { notes.Add(left + "its current position could not be read"); return null; }
            double value = now.Value;
            if (value < low - tolerance || value > high + tolerance)
            {
                notes.Add(left + "it stands outside them, at " + value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + unit);
                return null;
            }
            double back = Math.Max(0, value - low), ahead = Math.Max(0, high - value);
            if (Math.Abs(back - ahead) <= tolerance) return new JArr(0 - back, ahead); // the same both ways
            bool with = false, against = false;
            if (measured != null)
                foreach (double shift in new[] { 0, gap, -gap })
                {
                    with |= Sense.Close(measured.Value, value + shift, period, tolerance);
                    against |= Sense.Close(measured.Value, -(value + shift), period, tolerance);
                }
            if (with == against) { notes.Add(left + "where the parts stand doesn't show which way they count"); return null; }
            return with ? new JArr(0 - back, ahead) : new JArr(0 - ahead, back);
        }

        public static JObj Frame(ConstraintEntity e, string kind)
        {
            // An empty occurrence is the assembly's own geometry; an unread one is null.
            if (e == null || e.Occurrence == null || e.Point == null || e.Point.Length != 3)
                throw new InvalidOperationException("joint origin is not on a known occurrence");
            foreach (double n in e.Point) if (Double.IsNaN(n) || Double.IsInfinity(n))
                throw new InvalidOperationException("non-finite joint origin");
            if (e.Kind != "point" && e.Kind != "axis" && e.Kind != "plane")
                throw new InvalidOperationException("unsupported joint origin geometry " + e.Description);
            if (e.Kind == "point" && kind != "rigid" && kind != "ball")
                throw new InvalidOperationException("point origin has no joint axis for " + kind);
            double[] z = e.Kind == "point" ? new[] { 0.0, 0, 1 } : Unit(e.Dir);
            // Choose a stable perpendicular, including for axes parallel to world X.
            double[] seed = Math.Abs(z[0]) < 0.8 ? new[] { 1.0, 0, 0 } : new[] { 0.0, 1, 0 };
            double dot = seed[0]*z[0] + seed[1]*z[1] + seed[2]*z[2];
            double[] x = Unit(new[] { seed[0]-dot*z[0], seed[1]-dot*z[1], seed[2]-dot*z[2] });
            return new JObj().Add("occurrence", e.Occurrence).Add("point", e.Point).Add("x", x).Add("z", z);
        }

        // joint.as_built keeps only A's frame, so B's axis must be the same line where the parts stand. It may
        // point the other way, as two faces that meet do: the parts are placed already, and the limits are turned
        // by their own check. Only a slider or a planar joint may stand beside the axis.
        public static void CheckAsBuiltAxes(string kind, JObj a, JObj b)
        {
            if (kind == "rigid" || kind == "ball")
            {
                if (kind == "ball" && Away((double[])a.Get("point"), (double[])b.Get("point"), null) > 1e-4)
                    throw new InvalidOperationException("ball: joint origins are apart where the parts stand");
                return;
            }
            double[] z = (double[])a.Get("z");
            if (!ConstraintMapper.Parallel(z, (double[])b.Get("z")))
                throw new InvalidOperationException(kind + ": joint origin axes are not parallel where the parts stand");
            if ((kind == "revolute" || kind == "cylindrical") && Away((double[])a.Get("point"), (double[])b.Get("point"), z) > 1e-4)
                throw new InvalidOperationException(kind + ": joint origin axes are not coaxial where the parts stand");
        }

        /// <summary>The distance between two points, without the part along z when z is given.</summary>
        private static double Away(double[] p, double[] q, double[] z)
        {
            double along = z == null ? 0 : ConstraintMapper.Along(p, q, z), sum = 0;
            for (int i = 0; i < 3; ++i)
            {
                double d = q[i] - p[i] - (z == null ? 0 : along * z[i]);
                sum += d * d;
            }
            return Math.Sqrt(sum);
        }

        private static double[] Unit(double[] v)
        {
            if (v == null || v.Length != 3) throw new InvalidOperationException("missing joint axis");
            double length = Math.Sqrt(v[0]*v[0]+v[1]*v[1]+v[2]*v[2]);
            if (Double.IsNaN(length) || Double.IsInfinity(length) || length < 1e-12)
                throw new InvalidOperationException("invalid joint axis");
            return new[] { v[0]/length, v[1]/length, v[2]/length };
        }

        // Inventor 2016 has one HasAngularPositionLimits switch for both angle ends and separate
        // HasLinearPositionStartLimit/EndLimit switches; later releases name them *LimitEnabled.
        // Missing or one-sided limits must never silently become an unbounded channel.
        public static JArr ReadLimits(object definition, bool angular)
        {
            string channel = angular ? "AngularPosition" : "LinearPosition";
            bool start, end;
            object both = angular ? TryRead(definition, "HasAngularPositionLimits") : null;
            if (both != null)
                start = end = Convert.ToBoolean(both);
            else
            {
                start = Convert.ToBoolean(ThreadChamferCompatibility.Read("joint limits", definition,
                    "Has" + channel + "StartLimit", channel + "StartLimitEnabled"));
                end = Convert.ToBoolean(ThreadChamferCompatibility.Read("joint limits", definition,
                    "Has" + channel + "EndLimit", channel + "EndLimitEnabled"));
            }
            if (!start && !end) return null;
            if (start != end) throw new InvalidOperationException(channel + ": one-sided joint limits have no exact finite-pair mapping");
            object low = ThreadChamferCompatibility.Read("joint limits", definition, channel + "StartLimit");
            object high = ThreadChamferCompatibility.Read("joint limits", definition, channel + "EndLimit");
            return Bounds(true, Convert.ToDouble(EdgeCompatibility.Property(low, "Value")),
                Convert.ToDouble(EdgeCompatibility.Property(high, "Value")), angular);
        }

        private static object TryRead(object source, string name)
        {
            try { return EdgeCompatibility.Property(source, name); }
            catch (Exception) { return null; }
        }

        public static JArr Bounds(bool enabled, double low, double high, bool angular)
        {
            if (!enabled) return null;
            double scale = angular ? 180 / Math.PI : 10;
            low *= scale; high *= scale;
            if (Double.IsNaN(low) || Double.IsInfinity(low) || Double.IsNaN(high) || Double.IsInfinity(high) || low > high)
                throw new InvalidOperationException("invalid joint limits");
            return new JArr(low, high);
        }
    }
}
