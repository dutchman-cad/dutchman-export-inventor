using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    public static class CoilCompatibility
    {
        // Feature-level names first (DE-13 / Inventor 2016). Never default a missing input.
        public static object Read(object feature, params string[] names)
        {
            var failures = new List<string>();
            foreach (string name in names)
            {
                foreach (string path in new[] { name, "Definition." + name })
                {
                    try
                    {
                        object value = feature;
                        foreach (string member in path.Split('.')) value = EdgeCompatibility.Property(value, member);
                        if (value == null) throw new InvalidOperationException("null");
                        return value;
                    }
                    catch (Exception) { failures.Add(path); }
                }
            }
            throw new InvalidOperationException("CoilFeature: could not read " + String.Join(", ", failures.ToArray()));
        }

        public static object Taper(object feature)
        {
            // TaperAngle is unavailable in the full2 2016 diagnostic. Try the
            // parameter spelling too; never interpret an absent parameter as zero.
            return Read(feature, "Taper", "TaperAngle", "Extent.Taper", "Extent.TaperAngle");
        }

        public static object Dimension(object feature, string member)
        {
            var names = new List<string>();
            foreach (string name in member == "Revolutions"
                ? new[] { "Revolutions", "Revolution", "RevolutionCount" } : new[] { member })
            {
                names.Add(name);
                names.Add("Extent." + name);
            }
            return Read(feature, names.ToArray());
        }

        public static void CheckOptions(double taper, bool flatStart, bool flatEnd)
        {
            if (Double.IsNaN(taper) || Double.IsInfinity(taper) || Math.Abs(taper) > 1e-12)
                throw new InvalidOperationException("CoilFeature: Taper/TaperAngle has no exact mapping");
            if (flatStart || flatEnd)
                throw new InvalidOperationException("CoilFeature: FlatStartType/FlatEndType transitions have no exact mapping");
        }

        // Numeric enum values are evidenced by DE-13; unknown modes are closed failures.
        public static double[] Dimensions(int mode, Func<string, double> read)
        {
            double pitch, turns;
            switch (mode)
            {
                case 20744: pitch = read("Pitch"); turns = read("Revolutions"); break;
                case 20745: turns = read("Revolutions"); pitch = read("Height") / turns; break;
                case 20746: pitch = read("Pitch"); turns = read("Height") / pitch; break;
                default: throw new InvalidOperationException("CoilFeature: ExtentType " + mode + " (spiral/unknown) has no exact mapping; SolidCraft's coil always climbs");
            }
            if (!(pitch > 0) || Double.IsInfinity(pitch) || !(turns > 0) || Double.IsInfinity(turns))
                throw new InvalidOperationException("CoilFeature: Extent pitch/revolutions/height must be finite and positive");
            return new[] { pitch, turns };
        }

        // Project the section centre onto the infinite axis. Axis root points are
        // arbitrary; the section, not the root, determines the helix's start.
        public static double[] Frame(double[] origin, double[] axis, double[] center)
        {
            if (origin == null || axis == null || center == null ||
                origin.Length != 3 || axis.Length != 3 || center.Length != 3)
                throw new InvalidOperationException("CoilFeature: unreadable AxisEntity/Profile frame");
            double scale = 0;
            for (int i = 0; i < 3; i++)
            {
                if (Double.IsNaN(origin[i]) || Double.IsInfinity(origin[i]) ||
                    Double.IsNaN(axis[i]) || Double.IsInfinity(axis[i]) ||
                    Double.IsNaN(center[i]) || Double.IsInfinity(center[i]))
                    throw new InvalidOperationException("CoilFeature: unreadable AxisEntity/Profile frame");
                scale = Math.Max(scale, Math.Abs(axis[i]));
            }
            if (scale == 0) throw new InvalidOperationException("CoilFeature: unreadable zero AxisEntity direction");
            double[] z = new double[3];
            double length = 0;
            for (int i = 0; i < 3; i++) { z[i] = axis[i] / scale; length += z[i] * z[i]; }
            length = Math.Sqrt(length);
            double along = 0;
            for (int i = 0; i < 3; i++) { z[i] /= length; along += (center[i] - origin[i]) * z[i]; }
            double[] frame = new double[7];
            double radius2 = 0;
            for (int i = 0; i < 3; i++)
            {
                frame[i] = origin[i] + along * z[i];
                frame[i + 3] = z[i];
                double radial = center[i] - frame[i];
                radius2 += radial * radial;
            }
            frame[6] = Math.Sqrt(radius2);
            return frame;
        }

        /// <summary>
        /// Which way a finished coil winds: 1 right-handed, -1 left-handed, 0 when its faces don't tell. A point on
        /// it is turned back to the section's plane both ways, and only the coil's own way ends on the outline.
        /// Outline entries are lines {x, y, z, x, y, z} and circles {x, y, z, radius} in the section's plane; all in cm.
        /// </summary>
        public static int Hand(double[] axisOrigin, double[] axisDirection, double[] sectionNormal,
            IList<double[]> outline, double pitch, IList<double[]> facePoints)
        {
            if (outline.Count == 0) return 0;
            double[] k = Geo.Normalize(axisDirection), e = Geo.Normalize(Geo.Cross(sectionNormal, k));
            Func<double[], double[], double> along = delegate(double[] p, double[] d) {
                return Geo.Dot(new[] { p[0] - axisOrigin[0], p[1] - axisOrigin[1], p[2] - axisOrigin[2] }, d); };
            if (along(outline[0], e) < 0) e = Geo.Negate(e);
            double[] side = Geo.Cross(k, e);
            var flat = new List<double[]>();
            double low = Double.PositiveInfinity, high = Double.NegativeInfinity;
            foreach (double[] piece in outline)
            {
                double x = along(piece, e), z = along(piece, k);
                if (piece.Length == 4)
                {
                    flat.Add(new[] { x, z, piece[3] });
                    low = Math.Min(low, z - piece[3]); high = Math.Max(high, z + piece[3]);
                    continue;
                }
                double[] end = { piece[3], piece[4], piece[5] };
                flat.Add(new[] { x, z, along(end, e), along(end, k) });
                low = Math.Min(low, Math.Min(z, along(end, k))); high = Math.Max(high, Math.Max(z, along(end, k)));
            }
            int hand = 0;
            foreach (double[] point in facePoints)
            {
                double u = along(point, e), v = along(point, side), z = along(point, k);
                double radius = Math.Sqrt(u * u + v * v), climb = pitch * Math.Atan2(v, u) / (2 * Math.PI);
                bool right = OnOutline(flat, radius, z - climb, pitch, low, high), left = OnOutline(flat, radius, z + climb, pitch, low, high);
                if (right == left) continue;
                int found = right ? 1 : -1;
                if (hand != 0 && hand != found) return 0;
                hand = found;
            }
            return hand;
        }

        private static bool OnOutline(IList<double[]> flat, double x, double height, double pitch, double low, double high)
        {
            const double tolerance = 1e-4; // cm
            for (double z = height + Math.Ceiling((low - height) / pitch - 1e-6) * pitch; z <= high + tolerance; z += pitch)
                foreach (double[] piece in flat)
                {
                    double away;
                    if (piece.Length == 3)
                        away = Math.Abs(Math.Sqrt((x - piece[0]) * (x - piece[0]) + (z - piece[1]) * (z - piece[1])) - piece[2]);
                    else
                    {
                        double dx = piece[2] - piece[0], dz = piece[3] - piece[1], squared = dx * dx + dz * dz;
                        double t = squared > 0 ? ((x - piece[0]) * dx + (z - piece[1]) * dz) / squared : 0;
                        t = Math.Max(0, Math.Min(1, t));
                        double ox = x - piece[0] - t * dx, oz = z - piece[1] - t * dz;
                        away = Math.Sqrt(ox * ox + oz * oz);
                    }
                    if (away <= tolerance) return true;
                }
            return false;
        }

        // Both programs turn and lift a section that lies in a plane with the axis. How Inventor treats one
        // that leans out of it is not known, so that is refused.
        public static void CheckAxialSection(double[] sketchOrigin, double[] sketchNormal, double[] axisOrigin, double[] axis)
        {
            double[] n = Geo.Normalize(sketchNormal), k = Geo.Normalize(axis);
            double[] off = new[] { axisOrigin[0] - sketchOrigin[0], axisOrigin[1] - sketchOrigin[1], axisOrigin[2] - sketchOrigin[2] };
            if (!(Math.Abs(Geo.Dot(n, k)) <= 1e-9) || !(Math.Abs(Geo.Dot(n, off)) <= 1e-7))
                throw new InvalidOperationException("CoilFeature: Profile is not in a plane with AxisEntity; only a section drawn in such a plane has a known shape");
        }

        public static JObj Placed(JObj item, double[] frame, string sketchName)
        {
            // The existing emitter forwards native parameters unchanged. The
            // evaluated profile placement supplies both radial phase and plane.
            JObj parameters = (JObj)item.Get("parameters");
            parameters.Add("axis", new JObj()
                .Add("origin", Units.Point3Mm(frame[0], frame[1], frame[2]))
                .Add("dir", new JArr(frame[3], frame[4], frame[5])))
                .Add("sketch", sketchName);
            return item;
        }

        // The coil's own volume, two ways. Inventor sweeps the profile placed in a
        // plane through the axis: volume = section area * centre circumference * turns
        // (P23a/X10a: pi * 1 * 2*pi*10 * 4 = 789.57 mm3, the source body volume).
        // A section kept normal to the helix is longer by sqrt(1 + (pitch / circumference)^2).
        // The native coil command has no verified section orientation, and none of the
        // nine exported coil rows matched, so a difference above the mass tolerance is
        // refused with its size instead of exporting a coil of a different volume.
        public static double SectionVolumeRatio(double radiusCm, double pitchCm)
        {
            double circumference = 2 * Math.PI * radiusCm;
            return Math.Sqrt(1 + (pitchCm / circumference) * (pitchCm / circumference));
        }

        public static void CheckSectionVolume(double radiusCm, double pitchCm)
        {
            double ratio = SectionVolumeRatio(radiusCm, pitchCm);
            if (Double.IsNaN(ratio) || Double.IsInfinity(ratio) || Math.Abs(ratio - 1) > 1e-6)
                throw new InvalidOperationException("CoilSectionVolume: the profile lies in an axial plane (volume " +
                    "section area x centre circumference x turns), but a SolidCraft coil section normal to the helix differs by " +
                    String.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.000}%", (ratio - 1) * 100) +
                    " for this pitch and radius; skipped");
        }

        public static JObj Native(string id, string name, bool suppressed, double radiusCm,
            double sectionRadiusCm, double[] baseCm, double pitchCm, double turns,
            bool clockwise, bool reversed, double taper, bool flatStart, bool flatEnd, string operation)
        {
            if (Double.IsNaN(taper) || Double.IsInfinity(taper) || Math.Abs(taper) > 1e-12)
                throw new InvalidOperationException("CoilFeature: TaperAngle has no verified exact mapping");
            if (flatStart || flatEnd)
                throw new InvalidOperationException("CoilFeature: FlatStartType/FlatEndType transitions have no exact mapping");
            Dimensions(20744, delegate(string key) { return key == "Pitch" ? pitchCm : turns; });
            if (!(radiusCm > sectionRadiusCm) || !(sectionRadiusCm > 0) || Double.IsInfinity(radiusCm))
                throw new InvalidOperationException("CoilFeature: Profile radius/section is invalid or intersects AxisEntity");
            if (baseCm == null || baseCm.Length != 3)
                throw new InvalidOperationException("CoilFeature: AxisEntity base requires three coordinates");
            foreach (double coordinate in baseCm)
                if (Double.IsNaN(coordinate) || Double.IsInfinity(coordinate))
                    throw new InvalidOperationException("CoilFeature: AxisEntity base is not finite");
            if (operation != "new" && operation != "join" && operation != "cut" && operation != "intersect")
                throw new InvalidOperationException("CoilFeature: Operation " + operation);
            return new JObj().Add("id", id).Add("name", name).Add("kind", "coil_native").Add("suppressed", suppressed)
                .Add("parameters", new JObj().Add("diameter", Units.CmToMm(2 * radiusCm))
                    .Add("section_size", Units.CmToMm(2 * sectionRadiusCm)).Add("section", "circular")
                    .Add("section_position", "center").Add("base", Units.Point3Mm(baseCm[0], baseCm[1], baseCm[2]))
                    .Add("axis", new JArr(0, 0, 1)).Add("pitch", Units.CmToMm(pitchCm)).Add("revolutions", turns)
                    .Add("clockwise", clockwise).Add("reversed", reversed).Add("operation", operation));
        }
    }
}
