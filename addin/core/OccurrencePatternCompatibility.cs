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

        /// <summary>
        /// Pairs every copy of a pattern with the component it was made from: the one at the same place in the
        /// first element. Each element lists its component names in one order. An element of another length can't
        /// be paired and gives nothing, so its components stay free where they stand.
        /// </summary>
        public static List<KeyValuePair<string, string>> Copies(IList<IList<string>> elements)
        {
            var pairs = new List<KeyValuePair<string, string>>();
            for (int i = 1; i < elements.Count; i++)
            {
                if (elements[i].Count != elements[0].Count) continue;
                for (int k = 0; k < elements[i].Count; k++)
                    if (elements[0][k] != elements[i][k])
                        pairs.Add(new KeyValuePair<string, string>(elements[0][k], elements[i][k]));
            }
            return pairs;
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
