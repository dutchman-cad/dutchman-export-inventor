using System;
using System.Collections;
using System.Collections.Generic;

namespace Dutchman.Export
{
    // Use evaluated occurrences: spacing/axis reconstruction loses skipped elements,
    // feature-driven placements and the distinct part definitions made by mirrors.
    public static class OccurrencePatternCompatibility
    {
        public static bool Supported(string type)
        {
            return type == "kRectangularOccurrencePatternObject" ||
                type == "kCircularOccurrencePatternObject" ||
                type == "kFeatureBasedOccurrencePatternObject";
        }

        public static IEnumerable Collection(string name, Func<string, object> read, params string[] aliases)
        {
            var errors = new List<string>();
            foreach (string alias in aliases)
            {
                try
                {
                    var value = read(alias) as IEnumerable;
                    if (value == null) throw new InvalidOperationException("not an occurrence collection");
                    return value;
                }
                catch (Exception ex) { errors.Add(alias + ": " + ex.Message); }
            }
            throw new InvalidOperationException(name + ": tried " + String.Join("; ", errors.ToArray()));
        }

        public static List<T> Unique<T>(IEnumerable<T> occurrences, Func<T, string> name)
        {
            var result = new List<T>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (T occurrence in occurrences)
                if (seen.Add(name(occurrence))) result.Add(occurrence);
            return result;
        }
    }
}
