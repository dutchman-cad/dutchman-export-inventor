using System;
namespace Dutchman.Export
{
    public static class AssemblyPlacement
    {
        public static double[] Identity() { return new double[] { 1,0,0,0, 0,1,0,0, 0,0,1,0 }; }

        public static double[] Compose(double[] parent, double[] child)
        {
            var result = new double[12];
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 4; c++)
                {
                    for (int k = 0; k < 3; k++) result[r*4+c] += parent[r*4+k] * child[k*4+c];
                    if (c == 3) result[r*4+c] += parent[r*4+3];
                }
            return result;
        }

        // Proxy geometry is in the owning definition's space. Only points translate.
        public static void ConstraintWorld(ConstraintEntity entity, double[] world, string path)
        {
            if (entity == null) return;
            entity.Point = Transform(world, entity.Point, true);
            entity.Dir = Transform(world, entity.Dir, false);
            if (entity.Occurrence != null) entity.Occurrence = path + "/" + entity.Occurrence;
        }

        private static double[] Transform(double[] matrix, double[] value, bool point)
        {
            if (value == null) return null;
            var result = new double[3];
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++) result[r] += matrix[r*4+c] * value[c];
                if (point) result[r] += matrix[r*4+3];
            }
            return result;
        }

        // Inventor Matrix.Cell is one-based row,column. Only translation is in cm.
        public static double[] Rows(Func<int, int, double> cell)
        {
            var rows = new double[12];
            for (int r = 1; r <= 3; r++)
                for (int c = 1; c <= 4; c++)
                {
                    double v = cell(r, c);
                    if (Double.IsNaN(v) || Double.IsInfinity(v)) throw new ArgumentException("non-finite occurrence matrix");
                    rows[(r-1)*4+c-1] = c == 4 ? v*10 : v;
                }
            double det = rows[0]*(rows[5]*rows[10]-rows[6]*rows[9])
                - rows[1]*(rows[4]*rows[10]-rows[6]*rows[8])
                + rows[2]*(rows[4]*rows[9]-rows[5]*rows[8]);
            if (det < 0) throw new InvalidOperationException("mirrored occurrence matrix requires body reflection; only resolved mirrored documents with rigid placements are supported");
            for (int a = 0; a < 3; a++)
                for (int b = 0; b < 3; b++)
                {
                    double dot = 0;
                    for (int c = 0; c < 3; c++) dot += rows[a*4+c] * rows[b*4+c];
                    if (Math.Abs(dot - (a == b ? 1 : 0)) > 1e-8)
                        throw new InvalidOperationException("non-rigid occurrence matrix (scale, shear, or singular placement)");
                }
            return rows;
        }
    }
}

namespace Dutchman.Export
{
    public static class AssemblyFeature
    {
        /// <summary>A hole, cut, or other feature made in the assembly itself shapes placed parts, not their files,
        /// so the parts arrive without it. Name it, so the difference has a cause.</summary>
        public static string Refusal(string path, string name)
        {
            return (path.Length == 0 ? name : path + "/" + name)
                + ": assembly feature is not translated; the parts arrive without it";
        }
    }

    public static class AssemblyVolume
    {
        // Same relative tolerance as the part mass validator. Rigid placement preserves volume.
        public static void Validate(JObj documents, JArr occurrences, double expectedMm3)
        {
            double actual = Total(documents, occurrences);
            if (Double.IsNaN(expectedMm3) || Double.IsInfinity(expectedMm3) || expectedMm3 < 0 ||
                Math.Abs(actual - expectedMm3) > 1e-4 * Math.Max(Math.Abs(expectedMm3), 1e-12))
                throw new InvalidOperationException(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "assembly volume mismatch: exported {0:F6} mm3, Inventor {1:F6} mm3 (relative tolerance 0.0001)", actual, expectedMm3));
        }

        private static double Total(JObj documents, JArr occurrences)
        {
            double total = 0;
            foreach (JObj item in occurrences)
            {
                if (Object.Equals(item.Get("suppressed"), true)) continue;
                var children = item.Get("children") as JArr;
                if (children != null) { total += Total(documents, children); continue; }
                var document = documents.Get((string)item.Get("document")) as JObj;
                if (document == null) throw new InvalidOperationException("assembly volume: missing referenced document");
                var bodies = document.Get("bodies") as JArr;
                if (bodies == null) throw new InvalidOperationException("assembly volume: missing part bodies");
                foreach (JObj body in bodies)
                {
                    if (!(body.Get("volume_mm3") is double)) throw new InvalidOperationException("assembly volume: missing numeric part volume");
                    double volume = (double)body.Get("volume_mm3");
                    if (Double.IsNaN(volume) || Double.IsInfinity(volume) || volume < 0)
                        throw new InvalidOperationException("assembly volume: invalid part volume");
                    total += volume;
                }
            }
            if (Double.IsNaN(total) || Double.IsInfinity(total)) throw new InvalidOperationException("assembly volume: non-finite total");
            return total;
        }
    }
}
