namespace Dutchman.Export.Inv
{
    // Kept independent of interop types so the argument contract can be tested
    // without Inventor. The actual objects are Inventor 2016 COM objects.
    internal static class StoredBodyTransfer
    {
        internal static void Add(dynamic transientObjects, dynamic transientBRep,
            dynamic baseFeatures, object storedBody)
        {
            // Copy accepts a SurfaceBody; ObjectCollection.Add accepts that copy.
            // NonParametricBaseFeatures.Add accepts the collection, not a body or
            // a NonParametricBaseFeatureDefinition. No linked definition is needed.
            object copy = transientBRep.Copy(storedBody);
            dynamic entities = transientObjects.CreateObjectCollection();
            entities.Add(copy);
            baseFeatures.Add(entities);
        }
    }
}
