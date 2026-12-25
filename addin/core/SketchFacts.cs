using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>What a sketch has besides curves that SolidCraft gets in another form, or doesn't get.</summary>
    public static class SketchFacts
    {
        /// <summary>
        /// The notes on one sketch. <paramref name="blocks"/> is how many sketch blocks it has, and
        /// <paramref name="adaptive"/> whether an assembly may change its size.
        /// </summary>
        public static IEnumerable<string> Notes(SketchBuilder sketch, int blocks, bool adaptive)
        {
            string start = "Info: " + sketch.Name + ": ";
            List<string> projected = new List<string>(), solid = new List<string>(), words = new List<string>();
            foreach (JObj curve in sketch.Curves())
            {
                string id = (string)curve.Get("id");
                if (Equals(curve.Get("projected"), true)) projected.Add(id);
                if (Equals(curve.Get("centerline"), true) && !Equals(curve.Get("construction"), true)) solid.Add(id);
            }
            foreach (JObj text in sketch.Texts) words.Add("\"" + ((string)text.Get("text") ?? "?") + "\"");
            if (projected.Count > 0)
                yield return start + Join(projected) + " are projected or cut from the model. They are fixed where they are"
                    + " and don't follow the model in SolidCraft";
            if (solid.Count > 0)
                yield return start + Join(solid) + " are center lines that aren't construction. They are plain lines in SolidCraft,"
                    + " because its center lines never bound a profile";
            if (words.Count > 0)
                yield return start + "the text " + Join(words) + " isn't drawn: whether SolidCraft gives it the same outline"
                    + " can't be checked. Its words, font, height, and place are in the model file";
            if (blocks > 0)
                yield return start + blocks + (blocks == 1 ? " sketch block comes" : " sketch blocks come") + " over as single curves, if at all";
            if (adaptive)
                yield return start + "it is adaptive in Inventor. It keeps the size it has now";
        }

        private static string Join(List<string> names) { return String.Join(", ", names.ToArray()); }

        /// <summary>
        /// The timeline item of a sketch that no feature uses, or the reason SolidCraft can't draw it. An empty
        /// sketch gives neither.
        /// </summary>
        public static JObj Standalone(SketchBuilder sketch, bool visible, out string problem)
        {
            problem = sketch.DrawingProblem();
            JObj item = sketch.Build();
            if (problem != null || (sketch.EntityCount == 0 && ((JArr)item.Get("points")).Count == 0)) return null;
            return Standalone(item, visible);
        }

        public static JObj Standalone(JObj item, bool visible)
        {
            item.Add("standalone", true);
            if (!visible) item.Add("visible", false);
            return item;
        }

        /// <summary>True when the timeline has a sketch of this name.</summary>
        public static bool Has(JArr timeline, string sketch)
        {
            foreach (JObj item in timeline)
                if (Equals(item.Get("kind"), "sketch") && Equals(item.Get("name"), sketch)) return true;
            return false;
        }
    }
}
