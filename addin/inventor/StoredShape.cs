using System;
using System.IO;
using Inventor;

namespace Dutchman.Export.Inv
{
    // Work only with in-document BReps. Never access a factory, parent document,
    // referenced file descriptor, or a derived component's linked definition.
    internal static class StoredShape
    {
        internal static string Kind(PartComponentDefinition def)
        {
            dynamic d = def;
            if (d.IsiPartMember) return "iPart member";
            if (d.ReferenceComponents.DerivedPartComponents.Count > 0) return "derived part";
            if (d.ReferenceComponents.DerivedAssemblyComponents.Count > 0) return "derived assembly";
            return null;
        }

        internal static JObj Read(Inventor.Application app, PartComponentDefinition def,
            string id, string name, string folder)
        {
            string tried = "SurfaceBodies; SurfaceBody.IsSolid; TransientBRep.Copy; "
                + "NonParametricBaseFeatures.CreateDefinition; BRepEntities; NonParametricBaseFeatures.Add; STEP.SaveCopyAs";
            Document scratch = null;
            string path = null;
            try
            {
                if (String.IsNullOrEmpty(folder)) throw new InvalidOperationException("snapshot output directory unavailable");
                if (def.SurfaceBodies.Count != 1 || !def.SurfaceBodies[1].IsSolid)
                    throw new InvalidOperationException("requires exactly one stored solid; missing, surface, and multiple bodies refuse");
                SurfaceBody body = def.SurfaceBodies[1];
                string bodyName = body.Name;
                // A new unlinked document prevents the translator from following references.
                scratch = app.Documents.Add(DocumentTypeEnum.kPartDocumentObject, "", false);
                dynamic target = ((PartDocument)scratch).ComponentDefinition;
                dynamic feature = target.Features.NonParametricBaseFeatures.CreateDefinition();
                ObjectCollection entities = app.TransientObjects.CreateObjectCollection();
                entities.Add(app.TransientBRep.Copy(body));
                feature.BRepEntities = entities;
                target.Features.NonParametricBaseFeatures.Add(feature);
                TranslatorAddIn translator = (TranslatorAddIn)app.ApplicationAddIns.ItemById["{90AF7F40-0C01-11D5-8E83-0010B541CD80}"];
                TranslationContext context = app.TransientObjects.CreateTranslationContext();
                context.Type = IOMechanismEnum.kFileBrowseIOMechanism;
                NameValueMap options = app.TransientObjects.CreateNameValueMap();
                if (!translator.get_HasSaveCopyAsOptions(scratch, context, options))
                    throw new InvalidOperationException("STEP translator options unavailable");
                path = System.IO.Path.Combine(folder, ".stored-" + Guid.NewGuid().ToString("N") + ".step");
                DataMedium medium = app.TransientObjects.CreateDataMedium();
                medium.FileName = path;
                translator.SaveCopyAs(scratch, context, options, medium);
                return StoredShapeCompatibility.Snapshot(id, name, bodyName, System.IO.File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(name + ": stored final shape unavailable: " + ex.Message + "; tried " + tried);
            }
            finally
            {
                if (scratch != null) scratch.Close(true);
                if (path != null && System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }
    }
}
