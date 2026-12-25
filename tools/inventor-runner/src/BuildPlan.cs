using System;
using System.Collections.Generic;

namespace Dutchman.Export.Runner
{
    /// <summary>The made-up part of a `build` job: a list of steps from a fixed table, looked over completely before
    /// anything is drawn. A job never brings code, only these names and numbers in mm and degrees.</summary>
    public sealed class BuildPlan
    {
        public const int MostSteps = 200, MostCurves = 500;
        public static readonly string[] Operations = { "new", "join", "cut", "intersect" };
        public static readonly string[] Planes = { "xy", "xz", "yz" };
        public static readonly string[] Axes = { "x", "y", "z" };

        public string Name;
        public List<JObj> Steps = new List<JObj>();
        /// <summary>The thickness of the sheet in mm, or null for a part that isn't sheet metal.</summary>
        public double? Thickness;

        private readonly Dictionary<string, string> _ids = new Dictionary<string, string>(); // id -> "sketch" or "shape"
        private bool _shape;

        public static string Kind(JObj step) { return (string)step.Get("do"); }

        public static BuildPlan Read(JObj job)
        {
            Fields.Only(job, "build", "action", "name", "output", "steps");
            BuildPlan plan = new BuildPlan();
            plan.Name = Fields.Text(job, "name");
            if (!Fields.IsName(plan.Name)) throw new Refused("name has only letters, digits, -, _, and ., at most 80 of them");
            foreach (object given in Fields.List(job.Get("steps"), "steps", MostSteps))
            {
                JObj step = given as JObj;
                string kind = step == null ? null : step.Get("do") as string;
                string where = "step " + (plan.Steps.Count + 1);
                if (kind == null) throw new Refused(where + " needs a do");
                try { plan.Look(kind, step); }
                catch (Refused why) { throw new Refused(where + " (" + kind + "): " + why.Message); }
                plan.Steps.Add(step);
            }
            if (!plan._shape) throw new Refused("the steps leave no body");
            return plan;
        }

        private void Look(string kind, JObj step)
        {
            bool shapes = true;
            switch (kind)
            {
                case "sketch":
                    Only(step, "on", "draw");
                    Place(step.Get("on"));
                    foreach (object shape in Fields.List(step.Get("draw"), "draw", MostCurves)) Shape(shape);
                    shapes = false;
                    break;
                case "extrude":
                    Only(step, "sketch", "distance", "operation", "taper", "symmetric");
                    Sketch(step);
                    if (Fields.Number(step, "distance") == 0) throw new Refused("distance has to be other than 0");
                    Taper(step);
                    Operation(step);
                    if (Fields.Flag(step, "symmetric") && Fields.Number(step, "distance") < 0)
                        throw new Refused("a symmetric distance has to be more than 0");
                    break;
                case "revolve":
                    Only(step, "sketch", "axis", "angle", "operation");
                    Sketch(step);
                    Fields.Choice(step.Get("axis"), "axis", Axes);
                    Angle(step);
                    Operation(step);
                    break;
                case "hole":
                    Only(step, "at", "diameter", "depth", "through");
                    Body();
                    Fields.Point(step.Get("at"), "at");
                    Fields.Size(step, "diameter");
                    if (step.Has("depth") == step.Has("through") || step.Has("through") && !Fields.Flag(step, "through"))
                        throw new Refused("a hole needs either depth or \"through\": true");
                    if (step.Has("depth")) Fields.Size(step, "depth");
                    break;
                case "fillet":
                    Only(step, "edges", "radius");
                    Edges(step);
                    Fields.Size(step, "radius");
                    break;
                case "chamfer":
                    Only(step, "edges", "distance", "distance2", "face");
                    Edges(step);
                    Fields.Size(step, "distance");
                    if (step.Has("distance2") != step.Has("face"))
                        throw new Refused("two distances need distance2 and face: a point on the face that distance is measured on");
                    if (step.Has("face"))
                    {
                        Fields.Size(step, "distance2");
                        Fields.Point(step.Get("face"), "face");
                    }
                    break;
                case "rectangular-pattern":
                    Only(step, "of", "axis", "count", "spacing", "axis2", "count2", "spacing2");
                    Of(step);
                    Direction(step, "");
                    int second = (step.Has("axis2") ? 1 : 0) + (step.Has("count2") ? 1 : 0) + (step.Has("spacing2") ? 1 : 0);
                    if (second != 0 && second != 3) throw new Refused("a second direction needs axis2, count2, and spacing2");
                    if (second == 3)
                    {
                        Direction(step, "2");
                        if (Equals(step.Get("axis"), step.Get("axis2"))) throw new Refused("the two directions have to be different");
                    }
                    break;
                case "circular-pattern":
                    Only(step, "of", "axis", "count", "angle");
                    Of(step);
                    Fields.Choice(step.Get("axis"), "axis", Axes);
                    Fields.Count(step, "count", 2, 200);
                    Angle(step);
                    break;
                case "mirror":
                    Only(step, "of", "plane");
                    Of(step);
                    Fields.Choice(step.Get("plane"), "plane", Planes);
                    break;
                case "sheet":
                    Only(step, "sketch", "thickness");
                    if (_shape) throw new Refused("the sheet has to be the first shape of the part, and there can be only one");
                    Sketch(step);
                    Thickness = Fields.Size(step, "thickness");
                    break;
                case "flange":
                    Only(step, "edges", "distance", "angle");
                    if (!Thickness.HasValue) throw new Refused("a flange needs a step \"sheet\" before it");
                    Edges(step);
                    Fields.Size(step, "distance");
                    if (step.Has("angle")) Fields.Number(step.Get("angle"), "angle", 1, 179);
                    break;
                default:
                    throw new Refused("not a step this can draw; it can draw: sketch, extrude, revolve, hole, fillet, chamfer, "
                        + "rectangular-pattern, circular-pattern, mirror, sheet, flange");
            }
            if (shapes) _shape = true;
            if (!step.Has("id")) return;
            string id = Fields.Text(step, "id");
            if (_ids.ContainsKey(id)) throw new Refused("another step has the id " + id);
            _ids.Add(id, shapes ? "shape" : "sketch");
        }

        private static void Only(JObj step, params string[] fields)
        {
            List<string> known = new List<string>(fields);
            known.Add("do");
            known.Add("id");
            Fields.Only(step, "this step", known.ToArray());
        }

        private void Body()
        {
            if (!_shape) throw new Refused("there is no body before this step");
        }

        private void Place(object on)
        {
            JObj place = on as JObj;
            if (place == null) { Fields.Choice(on, "on", Planes); return; }
            if (place.Has("face"))
            {
                Fields.Only(place, "on", "face");
                Body();
                Fields.Point(place.Get("face"), "face");
                return;
            }
            Fields.Only(place, "on", "plane", "offset");
            Fields.Choice(place.Get("plane"), "plane", Planes);
            Fields.Number(place, "offset");
        }

        private static void Shape(object given)
        {
            JObj shape = given as JObj;
            if (shape == null || shape.Items.Count != 1) throw new Refused("each entry of draw is one line, rectangle, circle, or arc");
            string kind = Fields.Choice(shape.Items[0].Key, "a shape", "line", "rectangle", "circle", "arc");
            JArr values = shape.Items[0].Value as JArr;
            int wanted = kind == "arc" ? 3 : 2;
            if (values == null || values.Count != wanted) throw new Refused(kind + " needs " + wanted + " entries");
            if (kind == "circle")
            {
                Fields.Point(values[0], "center");
                Fields.Size(values[1], "radius");
                return;
            }
            for (int i = 0; i < wanted; i++)
            {
                double[] a = Fields.Point(values[i], kind);
                for (int k = 0; k < i; k++)
                {
                    double[] b = Fields.Point(values[k], kind);
                    if (Math.Abs(a[0] - b[0]) + Math.Abs(a[1] - b[1]) + Math.Abs(a[2] - b[2]) < 0.01)
                        throw new Refused("two points of a " + kind + " are the same");
                }
            }
        }

        private void Sketch(JObj step)
        {
            string id = Fields.Text(step, "sketch"), kind;
            if (!_ids.TryGetValue(id, out kind) || kind != "sketch") throw new Refused("there is no sketch " + id + " before this step");
        }

        private void Of(JObj step)
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (object given in Fields.List(step.Get("of"), "of", MostSteps))
            {
                string id = given as string, kind;
                if (id == null || !_ids.TryGetValue(id, out kind) || kind != "shape")
                    throw new Refused("there is no step with the id " + id + " that makes a shape before this one");
                if (!seen.Add(id)) throw new Refused("the id " + id + " is there twice");
            }
        }

        private void Edges(JObj step)
        {
            Body();
            foreach (object given in Fields.List(step.Get("edges"), "edges", MostCurves)) Fields.Point(given, "a point on an edge");
        }

        private static void Direction(JObj step, string which)
        {
            Fields.Choice(step.Get("axis" + which), "axis" + which, Axes);
            Fields.Count(step, "count" + which, 2, 200);
            if (Fields.Number(step, "spacing" + which) == 0) throw new Refused("spacing" + which + " has to be other than 0");
        }

        private void Operation(JObj step)
        {
            string operation = OperationOf(step);
            if (!_shape && operation != "new") throw new Refused("the first shape has nothing to " + operation + " with: its operation is new");
        }

        public static string OperationOf(JObj step)
        {
            return step.Has("operation") ? Fields.Choice(step.Get("operation"), "operation", Operations) : "new";
        }

        private static void Taper(JObj step)
        {
            if (step.Has("taper")) Fields.Number(step.Get("taper"), "taper", -89, 89);
        }

        private static void Angle(JObj step)
        {
            if (AngleOf(step) == 0) throw new Refused("angle has to be other than 0");
        }

        /// <summary>The turn in degrees; 360 when the step doesn't say.</summary>
        public static double AngleOf(JObj step)
        {
            return step.Has("angle") ? Fields.Number(step.Get("angle"), "angle", -360, 360) : 360;
        }
    }
}
