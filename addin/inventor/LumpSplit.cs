using System;
using System.Collections.Generic;

namespace Dutchman.Export.Inv
{
    // Kept independent of interop types so it can be tested without Inventor.
    internal static class LumpSplit
    {
        /// <summary>The solid pieces of a stored body: the body itself, or a transient copy of each of its lumps
        /// when it has more than one. A lump is an outer FaceShell. Copying a FaceShell with TransientBRep.Copy
        /// is not proven on a real Inventor yet, so the caller checks that the pieces add up to the body.</summary>
        internal static List<object> Pieces(dynamic transientBRep, object storedBody)
        {
            dynamic shells = ((dynamic)storedBody).FaceShells;
            List<object> lumps = new List<object>();
            bool voids = false;
            int count = shells.Count;
            for (int i = 1; i <= count; i++)
            {
                object shell = shells[i];
                if ((bool)((dynamic)shell).IsVoid) voids = true;
                else lumps.Add(shell);
            }
            if (lumps.Count <= 1) return new List<object> { storedBody };
            // Which lump holds a void isn't stated, and a lump copied without it would be filled in.
            if (voids) throw new InvalidOperationException("a body with several lumps and a closed void can't be split");
            List<object> pieces = new List<object>();
            foreach (object lump in lumps) pieces.Add((object)transientBRep.Copy((dynamic)lump));
            return pieces;
        }
    }
}
