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
            return rows;
        }
    }
}
