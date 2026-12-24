using System;
using System.Collections.Generic;
using System.Globalization;

namespace Dutchman.Export
{
    /// <summary>Collects one sketch's entities (given in Inventor's centimeters) and writes the neutral sketch item.</summary>
    public sealed class SketchBuilder
    {
        public readonly string Id;
        public readonly string Name;
        public readonly bool Suppressed;
        public JObj Plane;

        // What a spline is found by, and which way its record runs.
        private sealed class SplineState
        {
            public JObj Record;
            public string Natural; // the key of the curve as the sketch has it
            public bool Turned;    // the record runs against the sketch
        }

        private readonly JArr _splines = new JArr();
        private readonly List<SplineState> _splineStates = new List<SplineState>();
        private readonly List<KeyValuePair<Loop, Action<JArr>>> _splineUses = new List<KeyValuePair<Loop, Action<JArr>>>();
        private SketchBuilder _exported;
        private readonly JArr _lines = new JArr();
        private readonly JArr _arcs = new JArr();
        private readonly JArr _circles = new JArr();
        private readonly JArr _points = new JArr();
        private readonly JArr _constraints = new JArr();
        private readonly JArr _dimensions = new JArr();
        private readonly JObj _formulas = new JObj();
        private readonly List<string[]> _equalRadii = new List<string[]>();
        private readonly Dictionary<string, string> _keys = new Dictionary<string, string>();
        private readonly List<double[]> _occupiedMm = new List<double[]>();
        private readonly List<KeyValuePair<string, double[]>> _pointCandidates = new List<KeyValuePair<string, double[]>>();

        public SketchBuilder(string id, string name, bool suppressed)
        {
            Id = id;
            Name = name;
            Suppressed = suppressed;
        }

        private static string R(double cm)
        {
            // Preserve the sign and full precision: a rounded key can select a different curve.
            return cm == 0 ? "0" : cm.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string PointKey(double x, double y) { return R(x) + "," + R(y); }

        /// <summary>A key that finds a line again from its end points, whichever order they come in.</summary>
        public static string LineKey(double x1, double y1, double x2, double y2)
        {
            string a = PointKey(x1, y1), b = PointKey(x2, y2);
            return string.CompareOrdinal(a, b) <= 0 ? "L:" + a + ":" + b : "L:" + b + ":" + a;
        }

        public static string CircleKey(double cx, double cy, double r)
        {
            return "C:" + PointKey(cx, cy) + ":" + R(r);
        }

        /// <summary>A key for an arc: center, radius and the two end points in either order.</summary>
        public static string ArcKey(double cx, double cy, double r, double x1, double y1, double x2, double y2)
        {
            string a = PointKey(x1, y1), b = PointKey(x2, y2);
            string ends = string.CompareOrdinal(a, b) <= 0 ? a + ":" + b : b + ":" + a;
            return "A:" + PointKey(cx, cy) + ":" + R(r) + ":" + ends;
        }

        /// <summary>
        /// The id of a profile's spline. <paramref name="natural"/> is the curve as the sketch has it, and
        /// <paramref name="directed"/> the way the profile runs along it. A curve has one record, however often it is
        /// read. The first profile that runs against the sketch turns that record, and it never turns back.
        /// </summary>
        public string AddProfileSpline(JObj natural, JObj directed)
        {
            string key = SplineKey(natural);
            bool opposed = SplineKey(directed) != key;
            foreach (SplineState state in _splineStates)
            {
                // Not the record's own points: those no longer match the sketch once the record is turned.
                if (state.Natural != key) continue;
                if (opposed && !state.Turned)
                {
                    foreach (var field in directed.Items) state.Record.Add(field.Key, field.Value);
                    state.Turned = true;
                    // Profiles written before the turn now run against the record.
                    foreach (KeyValuePair<Loop, Action<JArr>> use in _splineUses) WriteReversed(use.Key, use.Value);
                }
                return (string)state.Record.Get("id");
            }
            return AddSpline(directed, key, opposed);
        }

        /// <summary>Add a profile's spline to a loop, which keeps the way it runs along the curve.</summary>
        public void AddProfileSpline(Loop loop, JObj natural, JObj directed)
        {
            string id = AddProfileSpline(natural, directed);
            loop.Curves.Add(id);
            loop.Sketch = this;
            loop.Opposed[id] = SplineKey(directed) != SplineKey(natural);
        }

        /// <summary>
        /// Give <paramref name="write"/> the loop's splines that run against their record. It isn't called when there
        /// are none. It is called again when a later profile turns a record.
        /// </summary>
        public void StateReversed(Loop loop, Action<JArr> write)
        {
            if (_exported != null) { _exported.StateReversed(loop, write); return; }
            _splineUses.Add(new KeyValuePair<Loop, Action<JArr>>(loop, write));
            WriteReversed(loop, write);
        }

        private void WriteReversed(Loop loop, Action<JArr> write)
        {
            JArr reversed = new JArr();
            foreach (string id in loop.Curves)
            {
                bool opposed;
                if (!loop.Opposed.TryGetValue(id, out opposed)) continue;
                foreach (SplineState state in _splineStates)
                    if ((string)state.Record.Get("id") == id && state.Turned != opposed) reversed.Add(id);
            }
            if (reversed.Count > 0) write(reversed);
        }

        /// <summary>
        /// Let the exported sketch stand for this one, which was read aside and has the same record. Profiles that
        /// refer to it then follow the exported sketch's splines when a later feature turns one.
        /// </summary>
        public void ReferTo(SketchBuilder exported)
        {
            _exported = exported;
            foreach (KeyValuePair<Loop, Action<JArr>> use in _splineUses) exported.StateReversed(use.Key, use.Value);
            _splineUses.Clear();
        }

        private static string SplineKey(JObj curve)
        {
            JArr key = new JArr();
            foreach (string field in new[] { "degree", "points", "knots", "weights" }) key.Add(curve.Get(field));
            return "S:" + Json.Write(key, false);
        }

        /// <summary>The id of the spline with exactly this geometry, in the direction it was read or is written in, or null.</summary>
        public string FindSpline(JObj curve)
        {
            string key = SplineKey(curve);
            foreach (JObj existing in _splines)
                if (SplineKey(existing) == key) return (string)existing.Get("id");
            return Find(key);
        }

        /// <summary>True when these are all the sketch's curves, each named once. Construction curves don't count.</summary>
        public bool HasExactly(IList<string> curves)
        {
            HashSet<string> left = new HashSet<string>();
            foreach (JArr list in new[] { _lines, _arcs, _circles, _splines })
                foreach (JObj curve in list)
                    if (!Equals(curve.Get("construction"), true)) left.Add((string)curve.Get("id"));
            foreach (string id in curves)
                if (!left.Remove(id)) return false;
            return curves.Count > 0 && left.Count == 0;
        }

        public string AddSpline(JObj curve) { return AddSpline(curve, SplineKey(curve), false); }

        private string AddSpline(JObj curve, string natural, bool turned)
        {
            string id = "s" + (_splines.Count + 1);
            _keys[SplineKey(curve)] = id;
            curve.Add("id", id);
            _splines.Add(curve);
            _splineStates.Add(new SplineState { Record = curve, Natural = natural, Turned = turned });
            return id;
        }

        public string AddLine(double x1, double y1, double x2, double y2, bool construction)
        {
            string id = "l" + (_lines.Count + 1);
            JObj o = new JObj().Add("id", id).Add("start", Units.Point2Mm(x1, y1)).Add("end", Units.Point2Mm(x2, y2)).Add("construction", construction);
            _lines.Add(o);
            _keys[LineKey(x1, y1, x2, y2)] = id;
            _occupiedMm.Add(new double[] { Units.CmToMm(x1), Units.CmToMm(y1) });
            _occupiedMm.Add(new double[] { Units.CmToMm(x2), Units.CmToMm(y2) });
            return id;
        }

        /// <summary>
        /// Add an arc. Inventor gives the end points it calls start and end and the sweep it means; the neutral model
        /// runs counter-clockwise from start, so the end points swap when Inventor's arc runs clockwise.
        /// </summary>
        public string AddArc(double cx, double cy, double sx, double sy, double ex, double ey, double radius, double inventorSweepRad, bool construction)
        {
            string id = "a" + (_arcs.Count + 1);
            if (Geo.ArcEndsSwapped(cx, cy, sx, sy, ex, ey, inventorSweepRad))
            {
                double tx = sx, ty = sy;
                sx = ex; sy = ey;
                ex = tx; ey = ty;
            }
            double sweep = Geo.CcwSweepRad(cx, cy, sx, sy, ex, ey);
            JObj o = new JObj().Add("id", id).Add("center", Units.Point2Mm(cx, cy)).Add("start", Units.Point2Mm(sx, sy)).Add("end", Units.Point2Mm(ex, ey))
                .Add("radius_mm", Units.CmToMm(radius)).Add("sweep_deg", Units.RadToDeg(sweep)).Add("construction", construction);
            _arcs.Add(o);
            _keys[ArcKey(cx, cy, radius, sx, sy, ex, ey)] = id;
            _occupiedMm.Add(new double[] { Units.CmToMm(cx), Units.CmToMm(cy) });
            _occupiedMm.Add(new double[] { Units.CmToMm(sx), Units.CmToMm(sy) });
            _occupiedMm.Add(new double[] { Units.CmToMm(ex), Units.CmToMm(ey) });
            return id;
        }

        public string AddCircle(double cx, double cy, double radius, bool construction)
        {
            string id = "c" + (_circles.Count + 1);
            JObj o = new JObj().Add("id", id).Add("center", Units.Point2Mm(cx, cy)).Add("radius_mm", Units.CmToMm(radius)).Add("construction", construction);
            _circles.Add(o);
            _keys[CircleKey(cx, cy, radius)] = id;
            _occupiedMm.Add(new double[] { Units.CmToMm(cx), Units.CmToMm(cy) });
            return id;
        }

        /// <summary>A point candidate; only points no other entity uses are written.</summary>
        public void AddPoint(double x, double y)
        {
            string id = "p" + (_pointCandidates.Count + 1);
            _pointCandidates.Add(new KeyValuePair<string, double[]>(id, new double[] { Units.CmToMm(x), Units.CmToMm(y) }));
        }

        /// <summary>The id of the entity with this key, or null.</summary>
        public string Find(string key)
        {
            string id;
            return _keys.TryGetValue(key, out id) ? id : null;
        }

        /// <summary>The exported line or arc with this id, or null.</summary>
        public JObj LineOrArc(string id)
        {
            foreach (JArr curves in new[] { _lines, _arcs })
                foreach (JObj curve in curves)
                    if ((string)curve.Get("id") == id) return curve;
            return null;
        }

        public void AddConstraint(string type, IEnumerable<string> entityIds)
        {
            JArr ids = new JArr();
            foreach (string id in entityIds)
            {
                if (id != null) ids.Add(id);
            }
            _constraints.Add(new JObj().Add("type", type).Add("entities", ids));
        }

        public void AddDimension(string type, IEnumerable<string> entityIds, double valueMmOrDeg, string expression)
        {
            JArr ids = new JArr();
            foreach (string id in entityIds)
            {
                if (id != null) ids.Add(id);
            }
            _dimensions.Add(new JObj().Add("type", type).Add("entities", ids).Add("value", Units.Clean(valueMmOrDeg)).Add("expression", expression ?? ""));
        }

        /// <summary>
        /// The formula of the dimension that was added last: null for a plain number, and empty for one that can't be
        /// stated. <paramref name="circle"/> is the circle whose radius it gives, or null for any other dimension.
        /// SolidCraft takes the radius of a circle as a dimension. The other dimensions stay numbers.
        /// </summary>
        public void DimensionFormula(string circle, bool diameter, string text)
        {
            if (text == null) return;
            int index = CircleIndex(circle);
            if (index < 0) _formulas.Add("dimensions." + (_dimensions.Count - 1) + ".value", text);
            else _formulas.Add(RadiusPath(index), diameter ? StepFormulas.Half(text) : text);
        }

        /// <summary>
        /// Two curves whose radii a constraint keeps equal. The id of a curve is null when it isn't known.
        /// </summary>
        public void EqualRadii(string first, string second) { _equalRadii.Add(new[] { first, second }); }

        /// <summary>
        /// Every circle keeps its number: it isn't known which of them have to stay equal.
        /// </summary>
        public void KeepRadii()
        {
            for (int i = 0; i < _circles.Count; i++)
                if (_formulas.Has(RadiusPath(i))) _formulas.Add(RadiusPath(i), "");
        }

        /// <summary>
        /// Give circles with equal radii the same formula, after every dimension was added. A circle that is equal to
        /// an arc or to an unknown curve keeps its number: it would change without the other one.
        /// </summary>
        public void SettleRadii()
        {
            // A formula and a refusal both travel along the pairs, and each pass reaches one circle more.
            for (int pass = 0; pass <= _equalRadii.Count; pass++)
                foreach (string[] pair in _equalRadii)
                {
                    int a = CircleIndex(pair[0]), b = CircleIndex(pair[1]);
                    string one = a < 0 ? "" : (string)_formulas.Get(RadiusPath(a));
                    string other = b < 0 ? "" : (string)_formulas.Get(RadiusPath(b));
                    if (one == null && other == null || a < 0 && other == null || b < 0 && one == null) continue;
                    string both = one == "" || other == "" ? "" : one ?? other;
                    if (a >= 0) _formulas.Add(RadiusPath(a), both);
                    if (b >= 0) _formulas.Add(RadiusPath(b), both);
                }
        }

        /// <summary>The formula of a size of the sketch itself, such as the offset of its plane. Null adds nothing.</summary>
        public void AddFormula(string path, string text) { if (text != null) _formulas.Add(path, text); }

        /// <summary>Whether a size of this sketch can follow a parameter.</summary>
        public bool Follows
        {
            get
            {
                foreach (KeyValuePair<string, object> text in _formulas.Items)
                    if ((string)text.Value != "") return true;
                return false;
            }
        }

        private static string RadiusPath(int circle) { return "circles." + circle + ".radius_mm"; }

        private int CircleIndex(string id)
        {
            for (int i = 0; id != null && i < _circles.Count; i++)
                if ((string)((JObj)_circles[i]).Get("id") == id) return i;
            return -1;
        }

        public int EntityCount { get { return _lines.Count + _arcs.Count + _circles.Count + _splines.Count; } }

        /// <summary>Whether both write the same record apart from its id, so that one can stand for the other.</summary>
        public bool SameRecord(SketchBuilder other)
        {
            return Json.Write(Build().Add("id", ""), false) == Json.Write(other.Build().Add("id", ""), false);
        }

        public JObj Build()
        {
            JArr points = new JArr();
            foreach (KeyValuePair<string, double[]> c in _pointCandidates)
            {
                bool used = false;
                foreach (double[] o in _occupiedMm)
                {
                    if (Geo.Close(o, c.Value, 1e-6)) { used = true; break; }
                }
                if (!used) points.Add(new JObj().Add("id", c.Key).Add("position", new JArr(c.Value[0], c.Value[1])));
            }
            JObj sketch = new JObj().Add("id", Id).Add("name", Name).Add("kind", "sketch").Add("suppressed", Suppressed)
                .Add("plane", Plane)
                .Add("splines", _splines).Add("lines", _lines).Add("arcs", _arcs).Add("circles", _circles).Add("points", points)
                .Add("constraints", _constraints).Add("dimensions", _dimensions);
            return _formulas.Items.Count == 0 ? sketch : sketch.Add("formulas", _formulas);
        }
    }
}
