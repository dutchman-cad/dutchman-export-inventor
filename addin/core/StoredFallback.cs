using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>A refused step must not cost the part its shape: when a step that shapes the body is refused,
    /// the finished shape replaces the history, and each refused step stays named in the notes.
    /// Everything that was read of the history is kept beside it.</summary>
    public static class StoredFallback
    {
        // Inventor's part features that leave every body as it is: a thread and a decal are only drawn on a face,
        // and a cosmetic bend line only marks where a flat pattern would be bent.
        // The rebuild check keeps the same list.
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/ThreadFeature.htm
        // https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/DecalFeature.htm
        private static readonly string[] NoShape = { "ThreadFeature", "DecalFeature", "CosmeticBendFeature" };

        private static List<JObj> Refused(JArr timeline)
        {
            List<JObj> found = new List<JObj>();
            foreach (JObj item in timeline)
                if (Object.Equals(item.Get("kind"), "unsupported") && !Object.Equals(item.Get("suppressed"), true)
                    && Array.IndexOf(NoShape, (string)item.Get("source_type")) < 0)
                    found.Add(item);
            return found;
        }

        /// <summary>Replace the timeline with the stored shape. False leaves the timeline as it was: nothing
        /// that shapes a body was refused, or the shape could not be read, which is noted.
        /// <paramref name="replaced"/> gets the whole former timeline: only there do the refused steps'
        /// source values and the steps before them survive.</summary>
        public static bool Apply(string document, JArr timeline, JArr replaced, IList<string> warnings, Func<JObj> readStored)
        {
            List<JObj> refused = Refused(timeline);
            if (refused.Count == 0) return false;
            JObj stored;
            try { stored = readStored(); }
            catch (Exception ex)
            {
                warnings.Add("the part's shape is not right: a refused step is missing, and the finished shape could not be kept: " + ex.Message);
                return false;
            }
            replaced.AddRange(timeline);
            timeline.Clear();
            timeline.Add(stored);
            // "part/step: type: reason; kept as stored geometry" is the form the rebuild check counts as named.
            string part = (document ?? "").Replace(':', '_').Replace('/', '_');
            foreach (JObj item in refused)
            {
                string name = (string)item.Get("name"), type = (string)item.Get("source_type");
                string skipped = name + ": " + type;
                for (int i = warnings.Count - 1; i >= 0; i--)
                    if (warnings[i].StartsWith(skipped + " ", StringComparison.Ordinal)
                        || warnings[i].StartsWith(skipped + ": ", StringComparison.Ordinal)) warnings.RemoveAt(i);
                warnings.Add(part + "/" + name + ": " + type + ": " + ((string)item.Get("reason") ?? "refused")
                    + "; kept as stored geometry");
            }
            return true;
        }
    }
}
