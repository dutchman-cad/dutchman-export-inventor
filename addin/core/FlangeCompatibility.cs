using System;

namespace Dutchman.Export
{
    public static class FlangeCompatibility
    {
        // DistanceHeightExtent.FlangeDirection is a PartFeatureExtentDirectionEnum.
        // Only the two one-sided values map onto sheet.flange flip.
        public static bool FlipFromDirection(long direction)
        {
            if (direction == 20993) return false; // kPositiveExtentDirection
            if (direction == 20994) return true;  // kNegativeExtentDirection
            if (direction == 20995)
                throw new InvalidOperationException("flange direction kSymmetricExtentDirection has no sheet.flange equivalent");
            throw new InvalidOperationException("flange direction has no exact mapping: " + direction);
        }
    }
}
