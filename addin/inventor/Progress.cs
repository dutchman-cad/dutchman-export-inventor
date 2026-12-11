using System;

namespace Dutchman.Export.Inv
{
    /// <summary>Step names for a run that may be killed: the batch tool prints each one to
    /// stderr at once, so a timed-out run still shows the last step it reached.</summary>
    public static class Progress
    {
        public static Action<string> Sink;

        public static void Report(string step)
        {
            Action<string> sink = Sink;
            if (sink != null) sink(step);
        }
    }
}
