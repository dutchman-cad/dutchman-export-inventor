using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>Read evaluated model-space geometry, never reconstruct a definition approximately.</summary>
    public static class WorkGeometryCompatibility
    {
        public static T Resolve<T>(string name, Func<string, object> read, Action<T> validate,
            params string[] aliases) where T : class
        {
            var errors = new List<string>();
            foreach (string alias in aliases)
            {
                try
                {
                    T value = read(alias) as T;
                    if (value == null) throw new InvalidOperationException("null or unexpected geometry type");
                    validate(value);
                    return value;
                }
                catch (Exception ex) { errors.Add(alias + ": " + ex.Message); }
            }
            throw new InvalidOperationException(name + ": unresolved work geometry; tried " + String.Join("; ", errors.ToArray()));
        }

        public static void Vector(double[] value, bool direction)
        {
            if (value == null || value.Length != 3) throw new InvalidOperationException("expected three coordinates");
            foreach (double v in value)
                if (Double.IsNaN(v) || Double.IsInfinity(v)) throw new InvalidOperationException("non-finite coordinate");
            if (direction && Geo.Dot(value, value) < Geo.Tol * Geo.Tol)
                throw new InvalidOperationException("zero direction");
        }

        public static void Frame(double[] origin, double[] x, double[] y)
        {
            Vector(origin, false); Vector(x, true); Vector(y, true);
            if (Math.Abs(Geo.Dot(Geo.Normalize(x), Geo.Normalize(y))) > 1e-6)
                throw new InvalidOperationException("non-orthogonal sketch frame");
        }
    }
}
