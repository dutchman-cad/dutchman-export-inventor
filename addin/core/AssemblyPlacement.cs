using System;
namespace Dutchman.Export
{
    public static class AssemblyPlacement
    {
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
                if (Object.Equals(item.Get("visible"), false))
                    throw new InvalidOperationException((string)item.Get("name") + ": hidden occurrence cannot be omitted while preserving assembly mass; show it in Inventor and export again");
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
