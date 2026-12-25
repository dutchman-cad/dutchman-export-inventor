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
            public bool Piece;     // a profile added it: the sketch as read has no such curve
        }

        private sealed class SplineUse
        {
            public Loop Loop;
            public Action<JArr> Write;
            public bool Stated; // the last write named a spline
        }

        private readonly JArr _splines = new JArr();
        private readonly List<SplineState> _splineStates = new List<SplineState>();
        private readonly List<SplineUse> _splineUses = new List<SplineUse>();
        private readonly List<Action> _turnWrites = new List<Action>();
        private readonly List<Action> _pieceWrites = new List<Action>();
        private SketchBuilder _exported;
        private readonly JArr _lines = new JArr();
        private readonly JArr _arcs = new JArr();
        private readonly JArr _circles = new JArr();
        private readonly JArr _points = new JArr();
        private readonly JArr _constraints = new JArr();
        private readonly JArr _dimensions = new JArr();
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
                    foreach (SplineUse use in _splineUses) WriteReversed(use);
                    foreach (Action write in _turnWrites) write();
                }
                return (string)state.Record.Get("id");
            }
            string id = AddSpline(directed, key, opposed);
            _splineStates[_splineStates.Count - 1].Piece = true;
            List<Action> pieceWrites = new List<Action>(_pieceWrites);
            _pieceWrites.Clear();
            foreach (Action write in pieceWrites) write();
            return id;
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
        /// are none. It is called again when a later profile turns a record, with an empty list when that leaves none.
        /// </summary>
        public void StateReversed(Loop loop, Action<JArr> write)
        {
            if (_exported != null) { _exported.StateReversed(loop, write); return; }
            SplineUse use = new SplineUse { Loop = loop, Write = write };
            _splineUses.Add(use);
            WriteReversed(use);
        }

        private void WriteReversed(SplineUse use)
        {
            JArr reversed = new JArr();
            foreach (string id in use.Loop.Curves)
            {
                bool opposed;
                if (!use.Loop.Opposed.TryGetValue(id, out opposed)) continue;
                foreach (SplineState state in _splineStates)
                    if ((string)state.Record.Get("id") == id && state.Turned != opposed) reversed.Add(id);
            }
            if (reversed.Count > 0 || use.Stated) use.Write(reversed);
            use.Stated = reversed.Count > 0;
        }

        /// <summary>
        /// Run <paramref name="write"/> now, and again each time a later profile turns a spline's record, so that a
        /// value that depends on the way a record runs fits the sketch as it is exported in the end.
        /// </summary>
        public void WhenTurned(Action write)
        {
            write();
            _turnWrites.Add(write);
        }

        /// <summary>
        /// Run <paramref name="write"/> once, when a later profile adds a piece of a spline. The record doesn't tell a
        /// piece from the sketch's own curves, so a value that means the whole sketch must name its curves from then on.
        /// </summary>
        public void WhenPieceAdded(Action write) { _pieceWrites.Add(write); }

        /// <summary>Whether this is a spline whose record runs against the curve as the sketch has it.</summary>
        public bool Turned(string id)
        {
            SplineState state = Spline(id);
            return state != null && state.Turned;
        }

        /// <summary>Whether a profile added this spline: the sketch as read has no such curve.</summary>
        public bool IsPiece(string id)
        {
            SplineState state = Spline(id);
            return state != null && state.Piece;
        }

        private SplineState Spline(string id)
        {
            foreach (SplineState state in _splineStates)
                if ((string)state.Record.Get("id") == id) return state;
            return null;
        }

        private JObj LineArcOrCircle(string id)
        {
            foreach (JObj circle in _circles)
                if ((string)circle.Get("id") == id) return circle;
            return LineOrArc(id);
        }

        // The id the other sketch has for exactly this curve, or null. A spline is the same whichever way its record
        // runs. It is found by its geometry, as the id of a piece depends on which profiles were read before.
        private string Same(string id, SketchBuilder other)
        {
            SplineState spline = Spline(id);
            if (spline == null)
            {
                JObj mine = LineArcOrCircle(id), theirs = other.LineArcOrCircle(id);
                return mine != null && theirs != null && Json.Write(mine, false) == Json.Write(theirs, false) ? id : null;
            }
            SplineState there = other.Spline(id);
            if (there != null && there.Natural == spline.Natural) return id;
            foreach (SplineState state in other._splineStates)
                if (state.Natural == spline.Natural) return (string)state.Record.Get("id");
            return null;
        }

        /// <summary>
        /// The id that the exported sketch has for a curve of this one, which was read aside. Only that curve is
        /// compared. A spline whose record was turned is still the same curve; see <see cref="Turned"/>. Throws a
        /// reason that names the curve when the export hasn't got it, or has another one in its place.
        /// </summary>
        public string Counterpart(string id, SketchBuilder exported)
        {
            string there = Same(id, exported);
            if (there != null) return there;
            SplineState spline = Spline(id);
            if (spline == null && LineArcOrCircle(id) == null)
                throw new InvalidOperationException(id + " is not a whole curve of " + Name);
            if (spline != null && spline.Piece)
            {
                // Its id says nothing: the export can have another piece under it.
                JArr points = (JArr)spline.Record.Get("points");
                throw new InvalidOperationException("the piece of a spline of " + Name + " between " + Json.Write(points[0], false)
                    + " and " + Json.Write(points[points.Count - 1], false) + " isn't in the export");
            }
            bool other = exported.LineArcOrCircle(id) != null || (exported.Spline(id) != null && !exported.Spline(id).Piece);
            throw new InvalidOperationException("curve " + id + " of " + Name
                + (other ? " reads differently here than in the export" : " isn't in the export"));
        }

        // What can bound a region. A profile's piece of a spline lies on a curve of the sketch, so it bounds nothing new.
        private List<string> BoundaryCurves()
        {
            List<string> result = new List<string>();
            foreach (JArr list in new[] { _lines, _arcs, _circles })
                foreach (JObj curve in list)
                    if (!Equals(curve.Get("construction"), true)) result.Add((string)curve.Get("id"));
            foreach (SplineState state in _splineStates)
                if (!state.Piece) result.Add((string)state.Record.Get("id"));
            return result;
        }

        /// <summary>
        /// Throw unless a point is in the same region of both sketches. Any curve can cut a region, so all of them are
        /// compared, but not the way a record runs.
        /// </summary>
        public void RequireSameRegions(SketchBuilder exported)
        {
            foreach (string id in BoundaryCurves()) Counterpart(id, exported);
            foreach (string id in exported.BoundaryCurves())
                if (exported.Same(id, this) == null)
                    throw new InvalidOperationException("curve " + id + " of " + Name
                        + " is in the export but not here, so a point can't name the region");
        }

        /// <summary>
        /// The turned splines that a path of these curves, in connected order, runs along from the last point of the
        /// record to the first. The curves beside it settle that. A path of one curve has no order and counts as
        /// running the way the sketch has the curve. Throws a reason that names the curve when neither end tells.
        /// </summary>
        public JArr ReversedOnPath(IList<string> curves)
        {
            JArr reversed = new JArr();
            for (int i = 0; i < curves.Count; i++)
                if (Turned(curves[i]) && (curves.Count == 1 || RunsBackward(curves, i))) reversed.Add(curves[i]);
            return reversed;
        }

        private bool RunsBackward(IList<string> curves, int index)
        {
            double[][] own = Ends(curves[index]);
            bool along = false, against = false;
            foreach (int step in new[] { -1, 1 })
            {
                int beside = index + step;
                double[][] ends = beside < 0 || beside >= curves.Count ? null : Ends(curves[beside]);
                if (ends == null) continue;
                bool first = Touches(own[0], ends), last = Touches(own[1], ends);
                if (first == last) continue; // neither end, or both, as in a loop of two curves
                if (first == (step < 0)) along = true;
                else against = true;
            }
            if (along == against)
                throw new InvalidOperationException("the export turned curve " + curves[index] + " of " + Name
                    + ", and the curves beside it don't tell which way the path runs along it");
            return against;
        }

        private static bool Touches(double[] point, double[][] ends)
        {
            return Geo.Close(point, ends[0], 1e-6) || Geo.Close(point, ends[1], 1e-6);
        }

        // The first and last point of a record, in millimeters; null for a circle.
        private double[][] Ends(string id)
        {
            SplineState spline = Spline(id);
            JObj other = spline == null ? LineOrArc(id) : null;
            if (spline == null && other == null) return null;
            JArr points = spline == null ? new JArr(other.Get("start"), other.Get("end")) : (JArr)spline.Record.Get("points");
            JArr first = (JArr)points[0], last = (JArr)points[points.Count - 1];
            return new[] { new[] { (double)first[0], (double)first[1] }, new[] { (double)last[0], (double)last[1] } };
        }

        /// <summary>
        /// Let the exported sketch stand for this one, which was read aside and has the same record. Profiles that
        /// refer to it then follow the exported sketch's splines when a later feature turns one.
        /// </summary>
        public void ReferTo(SketchBuilder exported)
        {
            _exported = exported;
            foreach (SplineUse use in _splineUses) exported.StateReversed(use.Loop, use.Write);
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
            return new JObj().Add("id", Id).Add("name", Name).Add("kind", "sketch").Add("suppressed", Suppressed)
                .Add("plane", Plane)
                .Add("splines", _splines).Add("lines", _lines).Add("arcs", _arcs).Add("circles", _circles).Add("points", points)
                .Add("constraints", _constraints).Add("dimensions", _dimensions);
        }
    }
}
