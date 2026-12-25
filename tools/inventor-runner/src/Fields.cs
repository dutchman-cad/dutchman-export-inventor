using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Dutchman.Export.Runner
{
    /// <summary>Why a job, or one design of it, isn't done.</summary>
    public sealed class Refused : Exception
    {
        public Refused(string why) : base(why) { }
    }

    /// <summary>Reads the fields of a job. Whatever isn't exactly right is refused, never repaired.</summary>
    public static class Fields
    {
        public const double LargestMm = 10000.0;
        private static readonly Regex NamePattern = new Regex(@"\A[A-Za-z0-9_-][A-Za-z0-9._-]{0,79}\z");

        /// <summary>The name of a job or of a made-up part: it becomes the name of a file.</summary>
        public static bool IsName(string name)
        {
            return name != null && NamePattern.IsMatch(name) && !name.EndsWith(".", StringComparison.Ordinal) && !Folders.IsDevice(name);
        }

        /// <summary>Refuse a field that nobody reads: a typing error would change what is done without a word.</summary>
        public static void Only(JObj job, string what, params string[] known)
        {
            List<string> unknown = new List<string>();
            foreach (KeyValuePair<string, object> item in job.Items)
                if (Array.IndexOf(known, item.Key) < 0) unknown.Add(item.Key);
            if (unknown.Count > 0) throw new Refused(what + ": unknown field " + string.Join(", ", unknown.ToArray()));
        }

        public static string Text(JObj job, string name)
        {
            string value = job.Get(name) as string;
            if (string.IsNullOrEmpty(value)) throw new Refused(name + " has to be a text");
            return value;
        }

        public static string Text(JObj job, string name, string otherwise)
        {
            return job.Has(name) ? Text(job, name) : otherwise;
        }

        public static bool Flag(JObj job, string name)
        {
            if (!job.Has(name)) return false;
            object value = job.Get(name);
            if (!(value is bool)) throw new Refused(name + " has to be true or false");
            return (bool)value;
        }

        public static double Number(object value, string what, double low, double high)
        {
            if (!(value is double) || !((double)value >= low && (double)value <= high))
                throw new Refused(what + " has to be a number from " + Plain(low) + " to " + Plain(high));
            return (double)value;
        }

        public static double Number(JObj job, string name)
        {
            return Number(job.Get(name), name, -LargestMm, LargestMm);
        }

        /// <summary>A length above 0.</summary>
        public static double Size(object value, string what)
        {
            double size = Number(value, what, 0, LargestMm);
            if (!(size > 0)) throw new Refused(what + " has to be more than 0");
            return size;
        }

        public static double Size(JObj job, string name) { return Size(job.Get(name), name); }

        public static int Count(JObj job, string name, int low, int high)
        {
            object value = job.Get(name);
            if (!(value is double) || (double)value != Math.Floor((double)value) || (double)value < low || (double)value > high)
                throw new Refused(name + " has to be a whole number from " + low + " to " + high);
            return (int)(double)value;
        }

        /// <summary>A limit above 0, or `otherwise` when the job has none.</summary>
        public static double Limit(JObj job, string name, double otherwise)
        {
            if (!job.Has(name) || job.Get(name) == null) return otherwise;
            object value = job.Get(name);
            if (!(value is double) || !((double)value > 0)) throw new Refused(name + " has to be a number above 0");
            return (double)value;
        }

        public static double[] Point(object value, string what)
        {
            JArr list = value as JArr;
            if (list == null || list.Count != 3) throw new Refused(what + " has to be a point [x, y, z] in mm");
            double[] point = new double[3];
            for (int i = 0; i < 3; i++) point[i] = Number(list[i], what, -LargestMm, LargestMm);
            return point;
        }

        public static JArr List(object value, string what, int most)
        {
            JArr list = value as JArr;
            if (list == null || list.Count < 1 || list.Count > most) throw new Refused(what + " has to be a list with 1 to " + most + " entries");
            return list;
        }

        public static string Choice(object value, string what, params string[] options)
        {
            string chosen = value as string;
            if (chosen == null || Array.IndexOf(options, chosen) < 0) throw new Refused(what + " has to be one of: " + string.Join(", ", options));
            return chosen;
        }

        public static string Plain(double value) { return value.ToString("0.######", CultureInfo.InvariantCulture); }

        public static string Plain(double[] mm)
        {
            return "[" + Plain(mm[0]) + ", " + Plain(mm[1]) + ", " + Plain(mm[2]) + "]";
        }
    }
}
