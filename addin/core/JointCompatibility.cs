using System;

namespace Dutchman.Export
{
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

        public static JObj Frame(ConstraintEntity e, string kind)
        {
            if (e == null || String.IsNullOrEmpty(e.Occurrence) || e.Point == null || e.Point.Length != 3)
                throw new InvalidOperationException("joint origin is not on a top-level occurrence");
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

        // joint.as_built retains only A's frame. Both source axes must therefore
        // describe the same oriented line; otherwise dropping B changes the mate.
        public static void CheckAsBuiltAxes(string kind, JObj a, JObj b)
        {
            if (kind != "slider" && kind != "cylindrical") return;
            double[] az = (double[])a.Get("z"), bz = (double[])b.Get("z");
            double[] ap = (double[])a.Get("point"), bp = (double[])b.Get("point");
            double along = 0;
            for (int i = 0; i < 3; ++i) along += (bp[i] - ap[i]) * az[i];
            for (int i = 0; i < 3; ++i)
            {
                if (Math.Abs(az[i] - bz[i]) > 1e-7)
                    throw new InvalidOperationException(kind + ": joint origin axes disagree; oriented as-built axis cannot be represented exactly");
                if (Math.Abs(bp[i] - ap[i] - along * az[i]) > 1e-7)
                    throw new InvalidOperationException(kind + ": joint origin axes are not coaxial; as-built axis cannot be represented exactly");
            }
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
