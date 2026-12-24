namespace Dutchman.Export.Inv
{
    // Kept independent of interop types so the argument contract can be tested
    // without Inventor. The actual objects are Inventor 2016 COM objects.
    internal static class StoredBodyTransfer
    {
        internal static void Add(dynamic transientObjects, dynamic transientBRep,
            dynamic baseFeatures, object storedBody, object solidOutput)
        {
            // A transient copy goes in through a definition: Inventor 2016 refuses it
            // in NonParametricBaseFeatures.Add. No linked definition is needed.
            object copy = transientBRep.Copy(storedBody);
            dynamic entities = transientObjects.CreateObjectCollection();
            entities.Add(copy);
            dynamic definition = baseFeatures.CreateDefinition();
            definition.BRepEntities = entities;
            definition.OutputType = (dynamic)solidOutput;
            baseFeatures.AddByDefinition(definition);
        }
    }
}
