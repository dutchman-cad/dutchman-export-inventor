using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace Dutchman.Export
{
    // A distance on the other side of the sketch or start face that newer Inventor versions added to an extent.
    // Reading only the first distance then gives a part of the wrong size, so every such extent is asked for both.
    // Kept independent of Inventor, so the stand-ins in the tests take the same paths. All distances are in cm.
    public static class SecondDistance
    {
        /// <summary>
        /// Whether the Inventor library on this computer has the member. neighbor is any type of that library; a type
        /// the library doesn't have has no members either. This looks at the library, never at a feature: a feature
        /// that fails to answer is a read error, not a missing member.
        /// </summary>
        public static bool LibraryHas(Type neighbor, string typeName, string member)
        {
            Type type = neighbor.Assembly.GetType(neighbor.Namespace + "." + typeName);
            if (type == null) return false;
            List<Type> declaring = new List<Type>(type.GetInterfaces());
            declaring.Add(type);
            foreach (Type part in declaring)
                foreach (PropertyInfo property in part.GetProperties())
                    if (property.Name == member) return true;
            return false;
        }

        /// <summary>
        /// The second distance, or null when the library has none or the feature doesn't use it.
        /// Every failure is an error that starts with what: it never counts as "no second distance".
        /// </summary>
        public static double? Read(string what, Func<bool> inLibrary, Func<bool> inUse, Func<double> distance)
        {
            double second;
            try
            {
                if (!inLibrary() || !inUse()) return null;
                second = distance();
            }
            catch (Exception ex)
            {
                // Late-bound calls wrap the reason Inventor gave.
                Exception why = ex;
                while (why is TargetInvocationException && why.InnerException != null) why = why.InnerException;
                throw new InvalidOperationException(what + ": whether there is a second distance could not be read: " + why.Message);
            }
            if (!Usable(second))
                throw new InvalidOperationException(what + ": the second distance is " + Mm(second) + " mm");
            return second;
        }

        /// <summary>
        /// The one distance and direction that a sheet_contour can hold. It has a width on one side of the sketch, or a
        /// total width with half on each side. Two equal distances are therefore exactly a symmetric width of their
        /// sum. Two different ones have no equivalent and are refused.
        /// </summary>
        public static KeyValuePair<double, string> ContourWidth(double first, double? second, string direction)
        {
            if (!second.HasValue) return new KeyValuePair<double, string>(first, direction);
            const string What = "ContourFlange_second_width";
            if (direction != "positive" && direction != "negative")
                throw new InvalidOperationException(What + ": a second distance on a width whose direction is " + direction);
            if (!Usable(first))
                throw new InvalidOperationException(What + ": the first distance is " + Mm(first) + " mm");
            // Equal up to the rounding of the numbers, not up to a tolerance someone could have meant.
            if (Math.Abs(first - second.Value) > 1e-9 * Math.Max(first, second.Value))
                throw new InvalidOperationException(What + ": " + Mm(first) + " mm on one side of the sketch and "
                    + Mm(second.Value) + " mm on the other; only equal distances have an exact equivalent");
            return new KeyValuePair<double, string>(first + second.Value, "symmetric");
        }

        private static bool Usable(double cm) { return cm > 0 && !Double.IsInfinity(cm); }

        private static string Mm(double cm) { return Units.CmToMm(cm).ToString("R", CultureInfo.InvariantCulture); }
    }
}
