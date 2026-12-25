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
            return AssemblyPlacement.Compose(AssemblyPlacement.Inverse(parent), world);
        }
    }
}
