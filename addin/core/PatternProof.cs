using System;
using System.Collections.Generic;

namespace Dutchman.Export
{
    /// <summary>What is compared of a face, in millimeters.</summary>
    public sealed class FaceMark
    {
        public readonly string Surface;
        public readonly double Area;
        /// <summary>Points that move with the face: corners, circle centers, and points along other edges.</summary>
        public readonly List<double[]> Points;
        /// <summary>The radii of its circular edges, sorted.</summary>
        public readonly List<double> Radii;

        public FaceMark(string surface, double area, IList<double[]> points, IList<double> radii)
        {
            if (string.IsNullOrEmpty(surface)) throw new InvalidOperationException("a face has no surface type");
            if (!(area > 0) || double.IsInfinity(area)) throw new InvalidOperationException("a face has no area");
            if (points.Count == 0) throw new InvalidOperationException("a face has no edge to tell where it is");
            foreach (double[] p in points)
                foreach (double v in p)
                    if (double.IsNaN(v) || double.IsInfinity(v)) throw new InvalidOperationException("a face has a point that is not finite");
            Surface = surface;
            Area = area;
            Points = new List<double[]>(points);
            Radii = new List<double>(radii);
            Radii.Sort();
        }

        /// <summary>The mean of its points.</summary>
        public double[] Middle()
        {
            double[] sum = new double[3];
            foreach (double[] p in Points) for (int a = 0; a < 3; a++) sum[a] += p[a] / Points.Count;
            return sum;
        }

        /// <summary>The same surface, area, and circles, wherever the face is.</summary>
        public bool Alike(FaceMark other)
        {
            if (Surface != other.Surface || Points.Count != other.Points.Count || Radii.Count != other.Radii.Count
                || Math.Abs(Area - other.Area) > 1e-4 + 1e-5 * Area) return false;
            for (int i = 0; i < Radii.Count; i++) if (Math.Abs(Radii[i] - other.Radii[i]) > PatternProof.Tolerance) return false;
            return true;
        }

        /// <summary>Whether the other face is this one after <paramref name="motion"/>.</summary>
        public bool MovedTo(Motion motion, FaceMark other)
        {
            if (!Alike(other)) return false;
            bool[] used = new bool[other.Points.Count];
            foreach (double[] p in Points)
            {
                double[] q = motion.Point(p);
                bool found = false;
                for (int i = 0; i < used.Length && !found; i++)
                    if (!used[i] && Motion.Distance(q, other.Points[i]) <= PatternProof.Tolerance) used[i] = found = true;
                if (!found) return false;
            }
            return true;
        }
    }

    public enum PatternFit
    {
        /// <summary>Every copy is where it should be, with every face, and there is no other copy.</summary>
        Proven,
        /// <summary>The copies have the original's faces, but stand somewhere else.</summary>
        Elsewhere,
        /// <summary>The faces don't show it, such as when a later step or another copy changed them.</summary>
        Unknown
    }

    public sealed class PatternFinding
    {
        public PatternFit Fit;
        public string Why;
        /// <summary>The numbers of the copies that aren't there. The original is 1.</summary>
        public readonly List<int> Missing = new List<int>();
    }

    /// <summary>Compares the faces of Inventor's copies with where SolidCraft would put them.</summary>
    public static class PatternProof
    {
        public const double Tolerance = 1e-4;

        /// <param name="seed">The faces of what is repeated.</param>
        /// <param name="made">The faces of the copies. The original's own faces may be among them.</param>
        /// <param name="copies">Where each copy stands, in SolidCraft's order; the first is the original.</param>
        /// <param name="suppressed">How many copies Inventor says are suppressed.</param>
        /// <param name="provenOnly">Only whether it is proven matters, so stop at the first sign that it isn't.</param>
        public static PatternFinding Compare(IList<FaceMark> seed, IList<FaceMark> made, IList<Motion> copies, int suppressed,
            bool provenOnly)
        {
            PatternFinding result = new PatternFinding { Fit = PatternFit.Unknown };
            if (seed.Count == 0) { result.Why = "what is repeated has no faces"; return result; }
            seed = Once(seed);
            List<FaceMark> pool = Once(made);
            bool[] used = new bool[pool.Count];
            foreach (FaceMark face in seed)
                for (int i = 0; i < pool.Count; i++)
                    if (!used[i] && face.MovedTo(Motion.Identity, pool[i])) { used[i] = true; break; }
            // Only faces that can match at all, so a long pattern doesn't compare every face with every other.
            List<List<int>> alike = new List<List<int>>();
            foreach (FaceMark face in seed)
            {
                List<int> list = new List<int>();
                for (int i = 0; i < pool.Count; i++) if (face.Alike(pool[i])) list.Add(i);
                alike.Add(list);
            }
            for (int k = 1; k < copies.Count; k++)
            {
                List<int> found = new List<int>();
                for (int f = 0; f < seed.Count; f++)
                    foreach (int i in alike[f])
                        if (!used[i] && !found.Contains(i) && seed[f].MovedTo(copies[k], pool[i])) { found.Add(i); break; }
                if (found.Count == 0)
                {
                    result.Missing.Add(k + 1);
                    if (!provenOnly || result.Missing.Count <= suppressed) continue;
                    result.Why = "more copies have no faces than Inventor says are suppressed";
                    return result;
                }
                if (found.Count < seed.Count)
                {
                    result.Why = "copy " + (k + 1) + " has only " + found.Count + " of the original's " + seed.Count + " faces unchanged";
                    return result;
                }
                foreach (int i in found) used[i] = true;
            }
            int left = 0, moved = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                if (used[i]) continue;
                left++;
                foreach (List<int> list in alike) if (list.Contains(i)) { moved++; break; }
            }
            if (moved > 0)
            {
                result.Fit = PatternFit.Elsewhere;
                result.Why = moved + " of the copies' faces are the original's, but not where the pattern's values put them";
            }
            else if (left > 0) result.Why = left + " of the copies' faces differ from the original's";
            else if (result.Missing.Count != suppressed)
                result.Why = result.Missing.Count + " of the copies have no faces, and Inventor says that " + suppressed + " are suppressed";
            else result.Fit = PatternFit.Proven;
            return result;
        }

        // Inventor can list one face for more than one copy or feature.
        internal static List<FaceMark> Once(IList<FaceMark> faces)
        {
            List<FaceMark> once = new List<FaceMark>();
            foreach (FaceMark face in faces)
            {
                bool known = false;
                foreach (FaceMark other in once) if (face.MovedTo(Motion.Identity, other)) { known = true; break; }
                if (!known) once.Add(face);
            }
            return once;
        }
    }
}
