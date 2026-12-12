using System;
namespace Dutchman.Export.Inv
{
    // Kept in the Inventor adapter: the shared assembly schema remains unchanged.
    public static class FlexiblePlacement
    {
        public static double[] Local(object occurrence, double[] parent)
        {
            dynamic proxy = occurrence;
            double[] world = AssemblyPlacement.Rows((r,c) => (double)proxy.Transformation.Cell[r,c]);
            var inverse = new double[12];
            for (int r = 0; r < 3; r++)
            {
                for (int c = 0; c < 3; c++) inverse[r*4+c] = parent[c*4+r];
                for (int k = 0; k < 3; k++) inverse[r*4+3] -= inverse[r*4+k] * parent[k*4+3];
            }
            return AssemblyPlacement.Compose(inverse, world);
        }
    }
}
