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

    /// <summary>
    /// Work planes, axes, and points as steps of their own. One follows the planes that Inventor says it is made
    /// from when those were written before it and the geometry agrees. Any other keeps the place it has.
    /// </summary>
    public sealed class WorkGeometryItems
    {
        // mm, or the sine of an angle.
        private const double Same = 1e-6;

        private sealed class Known
        {
            public string Name;
            public double[] Origin, Normal; // mm; the normal SolidCraft gives the plane, or null when that isn't sure
            public double[] Across;         // the direction square to the plane, whichever way
        }

        private readonly Dictionary<string, Known> _planes = new Dictionary<string, Known>();
        private readonly HashSet<string> _names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Known[] Standard = {
            At("XY", new double[] { 0, 0, 1 }), At("XZ", new double[] { 0, 1, 0 }), At("YZ", new double[] { 1, 0, 0 }) };

        private static Known At(string name, double[] normal)
        {
            return new Known { Name = name, Origin = new double[3], Normal = normal, Across = normal };
        }

        /// <param name="timeline">The items written so far, whose names are taken.</param>
        public WorkGeometryItems(JArr timeline)
        {
            foreach (JObj item in timeline)
            {
                string name = item.Get("name") as string;
                if (name != null) _names.Add(name);
            }
        }

        /// <summary>
        /// The item of a work plane, or null for one of the origin planes, which SolidCraft has. Lengths are in cm.
        /// <paramref name="follows"/> is the plane it is an offset of, by its name in Inventor, or null.
        /// </summary>
        public JObj Plane(string id, string name, string definition, double[] rootCm, double[] normal, string follows)
        {
            double[] root = Mm(rootCm), n = Direction(normal);
            foreach (Known plane in Standard)
                if (Parallel(plane.Across, n) && Math.Abs(Geo.Dot(plane.Across, root)) <= Same)
                {
                    _planes[name] = plane;
                    return null;
                }
            Known basis = null;
            if (follows != null && _planes.TryGetValue(follows, out basis)
                && (basis.Normal == null || !Parallel(basis.Across, n) || Off(basis, root) <= Same)) basis = null;
            if (basis == null)
                foreach (Known plane in Standard)
                    if (Parallel(plane.Across, n)) basis = plane;
            JObj item = Item(id, name, "construction_plane", definition);
            Known written = new Known { Name = (string)item.Get("name"), Origin = root, Across = n };
            if (basis != null)
            {
                double distance = Geo.Dot(basis.Normal, Minus(root, basis.Origin));
                item.Add("offset", new JObj().Add("base", basis.Name).Add("distance_mm", Units.Clean(distance)));
                written.Normal = basis.Normal;
            }
            else
            {
                double[] u = Sketch3DCompatibility.Across(n), v = Geo.Cross(n, u);
                item.Add("points_mm", new JArr(Point(root), Point(Plus(root, u, 10)), Point(Plus(root, v, 10))));
            }
            _planes[name] = written;
            return item;
        }

        /// <summary>The item of a work axis, or null for one of the origin axes. <paramref name="planes"/> are the two it is made from, or null.</summary>
        public JObj Axis(string id, string name, string definition, double[] rootCm, double[] direction, string[] planes)
        {
            double[] root = Mm(rootCm), d = Direction(direction);
            foreach (Known plane in Standard)
                if (Parallel(plane.Across, d) && Distance(root, d) <= Same) return null;
            JObj item = Item(id, name, "construction_axis", definition);
            List<Known> two = Followed(planes, 2);
            if (two != null && !Parallel(two[0].Across, two[1].Across) && two.TrueForAll(delegate(Known p) {
                return Off(p, root) <= Same && Math.Abs(Geo.Dot(p.Across, d)) <= Same; }))
                return item.Add("planes", new JArr(two[0].Name, two[1].Name));
            return item.Add("points_mm", new JArr(Point(root), Point(Plus(root, d, 10))));
        }

        /// <summary>The item of a work point, or null for the origin. <paramref name="planes"/> are the three it is made from, or null.</summary>
        public JObj Spot(string id, string name, string definition, double[] atCm, string[] planes)
        {
            double[] at = Mm(atCm);
            if (Math.Sqrt(Geo.Dot(at, at)) <= Same) return null;
            JObj item = Item(id, name, "construction_point", definition);
            List<Known> three = Followed(planes, 3);
            if (three != null && Math.Abs(Geo.Dot(three[0].Across, Geo.Cross(three[1].Across, three[2].Across))) > 1e-3
                && three.TrueForAll(delegate(Known p) { return Off(p, at) <= Same; }))
                return item.Add("planes", new JArr(three[0].Name, three[1].Name, three[2].Name));
            return item.Add("points_mm", new JArr(new object[] { Point(at) }));
        }

        private JObj Item(string id, string name, string kind, string definition)
        {
            string free = name;
            for (int number = 2; !_names.Add(free); number++) free = name + " " + number;
            JObj item = new JObj().Add("id", id).Add("name", free).Add("kind", kind).Add("suppressed", false);
            return String.IsNullOrEmpty(definition) ? item : item.Add("definition", definition);
        }

        private List<Known> Followed(string[] names, int count)
        {
            if (names == null || names.Length != count) return null;
            List<Known> found = new List<Known>();
            foreach (string name in names)
            {
                Known plane;
                if (name == null || !_planes.TryGetValue(name, out plane) || found.Contains(plane)) return null;
                found.Add(plane);
            }
            return found;
        }

        private static double Off(Known plane, double[] at) { return Math.Abs(Geo.Dot(plane.Across, Minus(at, plane.Origin))); }

        private static double[] Mm(double[] cm)
        {
            WorkGeometryCompatibility.Vector(cm, false);
            return new double[] { cm[0] * 10, cm[1] * 10, cm[2] * 10 };
        }

        private static double[] Direction(double[] value)
        {
            WorkGeometryCompatibility.Vector(value, true);
            return Geo.Normalize(value);
        }

        private static bool Parallel(double[] a, double[] b)
        {
            double[] c = Geo.Cross(a, b);
            return Math.Sqrt(Geo.Dot(c, c)) <= Same;
        }

        // How far the origin is from the line through root along d.
        private static double Distance(double[] root, double[] d)
        {
            double[] c = Geo.Cross(root, d);
            return Math.Sqrt(Geo.Dot(c, c));
        }

        private static double[] Minus(double[] a, double[] b) { return new double[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] }; }

        private static double[] Plus(double[] a, double[] d, double length)
        {
            return new double[] { a[0] + d[0] * length, a[1] + d[1] * length, a[2] + d[2] * length };
        }

        private static JArr Point(double[] mm) { return new JArr(Units.Clean(mm[0]), Units.Clean(mm[1]), Units.Clean(mm[2])); }
    }
}
