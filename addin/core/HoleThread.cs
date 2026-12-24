using System;
using System.Collections.Generic;
using System.Globalization;

namespace Dutchman.Export
{
    /// <summary>The thread of a tapped hole or of a thread feature, and the screw of a clearance hole. A thread only
    /// labels a cylinder: what can't be read is named and left out, and never costs the shape.</summary>
    public static class HoleThread
    {
        /// <summary>Tapered threads cut a cone, which no hole of the model has.</summary>
        public static void RefuseTaper(string typeName, string standard, string designation)
        {
            string kind = typeName ?? "", text = (standard ?? "") + " " + (designation ?? "");
            bool taper = kind.IndexOf("Taper", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("Taper", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("NPT", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("BSPT", StringComparison.OrdinalIgnoreCase) >= 0;
            if (taper)
                throw new InvalidOperationException("a tapered thread (" + (text.Trim().Length > 0 ? text.Trim() : kind) + ") is not supported: its wall is a cone");
        }

        /// <summary>The first of several members that gives a value, or null.</summary>
        public static object First(Func<string, object> read, params string[] names)
        {
            foreach (string name in names)
            {
                try
                {
                    object value = read(name);
                    if (value != null) return value;
                }
                catch (Exception) { }
            }
            return null;
        }

        public static string Text(object value)
        {
            string text = value == null ? null : Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
            return string.IsNullOrEmpty(text) ? null : text;
        }

        /// <summary>A length in cm, given as a number or as a parameter. Null when it is neither, or not a finite number.</summary>
        public static double? Length(object value)
        {
            if (value == null) return null;
            try
            {
                if (!(value is double) && !(value is float) && !(value is int) && !(value is decimal))
                    value = EdgeCompatibility.Property(value, "Value");
                double length = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                return Double.IsNaN(length) || Double.IsInfinity(length) ? (double?)null : length;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// A tapped hole's thread, or null with a warning that names what is missing. <paramref name="read"/> reads the
        /// tap's own members, <paramref name="hole"/> the feature's. <paramref name="plain"/> says that the threaded wall
        /// begins where the hole does: under a counterbore the start of a stated length isn't known.
        /// </summary>
        public static JObj Tapped(string name, Func<string, object> read, Func<string, object> hole, bool plain, Action<string> warn)
        {
            string standard = Text(First(read, "ThreadType")), designation = Text(First(read, "ThreadDesignation"));
            string tolerance = Text(First(read, "Class", "ThreadClass"));
            object right = First(read, "RightHanded");
            List<string> missing = new List<string>();
            if (standard == null) missing.Add("ThreadType");
            if (designation == null) missing.Add("ThreadDesignation");
            if (tolerance == null) missing.Add("Class");
            if (!(right is bool)) missing.Add("RightHanded");
            if (missing.Count > 0)
            {
                warn("Info: " + name + ": its thread " + (designation ?? "") + " is not carried over, because TapInfo."
                    + string.Join(", ", missing) + " could not be read; the hole has the diameter Inventor cut");
                return null;
            }
            JObj thread = new JObj().Add("modeled", false).Add("standard", standard).Add("designation", designation)
                .Add("class", tolerance).Add("right_handed", (bool)right);
            Size(standard, designation, thread);

            string[] fullNames = { "FullTapDepth", "FullThreadDepth", "FullDepth" }, depthNames = { "ThreadDepth", "TapDepth" };
            object full = First(read, fullNames) ?? First(hole, fullNames);
            if (full is bool && (bool)full) return thread;
            double? depth = full is bool ? Length(First(read, depthNames) ?? First(hole, depthNames)) : null;
            if (plain && depth.HasValue && depth.Value > 0) return thread.Add("depth_mm", Units.CmToMm(depth.Value));
            warn("Info: " + name + ": its thread " + designation + " is shown over the whole hole, because "
                + (!(full is bool) ? "FullTapDepth could not be read" : !plain && depth.HasValue
                    ? "it isn't known where its length of " + Units.CmToMm(depth.Value).ToString("R", CultureInfo.InvariantCulture) + " mm starts under the wider part"
                    : "ThreadDepth could not be read"));
            return thread;
        }

        /// <summary>The size alone and the pitch, as an ISO metric or Unified designation writes them. Adds nothing for another form.</summary>
        public static void Size(string standard, string designation, JObj thread)
        {
            double pitch;
            if (standard == "ISO Metric profile")
            {
                int cross = designation.IndexOf('x');
                if (cross <= 1 || designation[0] != 'M') return;
                if (!Number(designation.Substring(cross + 1), out pitch) || !(pitch > 0)) return;
                thread.Add("nominal_size", designation.Substring(0, cross)).Add("pitch_mm", Units.Clean(pitch));
            }
            else if (standard == "ANSI Unified Screw Threads")
            {
                // "1/4-20 UNC", "10-24 UNC", "1 1/4-7 UNC": the last dash stands before the threads per inch.
                int dash = designation.LastIndexOf('-');
                if (dash < 1) return;
                string rest = designation.Substring(dash + 1).Trim();
                int space = rest.IndexOf(' ');
                if (!Number(space < 0 ? rest : rest.Substring(0, space), out pitch) || !(pitch > 0)) return;
                thread.Add("nominal_size", designation.Substring(0, dash).Trim()).Add("pitch_mm", Units.Clean(25.4 / pitch));
            }
        }

        private static bool Number(string text, out double value)
        {
            return Double.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>
        /// The radius of a tapped hole as the body has it. Inventor cuts a tapped hole to the minor, tap drill, pitch, or
        /// major diameter, by a setting of the document, so no stated value is taken for it.
        /// </summary>
        public static double CutRadius(IEnumerable<HoleShape> shapes)
        {
            double radius = HoleShape.Agreed(shapes, delegate(HoleShape shape) { return shape.Radius; }, "diameter");
            if (Double.IsNaN(radius))
                throw new InvalidOperationException("HoleFeature: tapped hole: no cylinder of the hole shows the diameter it was cut with");
            return radius;
        }

        /// <summary>The screw a clearance hole is for, as a note, or null when Inventor names none.</summary>
        public static string ClearanceNote(string name, Func<string, object> read, double diameterCm)
        {
            string size = Text(First(read, "FastenerSize"));
            if (size == null) return null;
            string standard = Text(First(read, "FastenerStandard")), type = Text(First(read, "FastenerType"));
            string fit = Text(First(read, "FastenerFitType", "FastenerFit"));
            return "Info: " + name + ": clearance hole for " + (standard == null ? "" : standard + " ") + (type == null ? "" : type + " ") + size
                + (fit == null ? "" : " (fit: " + fit + ")") + "; its diameter of "
                + Units.CmToMm(diameterCm).ToString("R", CultureInfo.InvariantCulture) + " mm is Inventor's";
        }
    }

    /// <summary>How far a thread feature runs along its cylinder. Lengths in cm.</summary>
    public sealed class ThreadRun
    {
        public bool Full;
        public double Length, Offset;
        /// <summary>A point at the end of the cylinder that the offset and the length are measured from.</summary>
        public double[] From;

        /// <summary>Reads the run. <paramref name="start"/> gives the point of the edge the thread starts at.</summary>
        public static ThreadRun Read(Func<string, object> read, Func<double[]> start)
        {
            object full = HoleThread.First(read, "FullDepth", "FullThreadDepth", "FullLength");
            if (!(full is bool)) throw new InvalidOperationException("ThreadFeature.FullDepth could not be read");
            if ((bool)full) return new ThreadRun { Full = true };
            double? length = HoleThread.Length(HoleThread.First(read, "ThreadDepth", "ThreadLength", "Length"));
            if (!length.HasValue || !(length.Value > 0)) throw new InvalidOperationException("ThreadFeature.ThreadDepth could not be read");
            double? offset = HoleThread.Length(HoleThread.First(read, "ThreadOffset", "Offset"));
            if (!offset.HasValue || offset.Value < 0) throw new InvalidOperationException("ThreadFeature.ThreadOffset could not be read");
            object reversed = HoleThread.First(read, "DirectionReversed");
            if (reversed is bool && (bool)reversed)
                throw new InvalidOperationException("ThreadFeature.DirectionReversed: it isn't known from which end the thread is measured then");
            double[] from;
            try { from = start(); }
            catch (Exception ex) { throw new InvalidOperationException("ThreadFeature.StartEdge could not be read: " + ex.Message); }
            if (from == null) throw new InvalidOperationException("ThreadFeature.StartEdge could not be read");
            return new ThreadRun { Length = length.Value, Offset = offset.Value, From = from };
        }
    }
}
