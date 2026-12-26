using System;
using System.Collections.Generic;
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

        /// <summary>The part's solids as one stored step. `listed` gets each solid with Inventor's own volume,
        /// area, and center of mass, which the model needs when there is more than one. A surface body is left out and named.</summary>
        internal static JObj Read(Inventor.Application app, PartComponentDefinition def,
            string id, string name, string folder, JArr listed, IList<string> warnings)
        {
            string tried = "SurfaceBodies; SurfaceBody.IsSolid; FaceShells; TransientBRep.Copy; "
                + "TransientObjects.CreateObjectCollection; ObjectCollection.Add; NonParametricBaseFeatures.CreateDefinition; NonParametricBaseFeatures.AddByDefinition; STEP.SaveCopyAs";
            try
            {
                if (String.IsNullOrEmpty(folder)) throw new InvalidOperationException("snapshot output directory unavailable");
                if (def.SurfaceBodies.Count == 0) throw new InvalidOperationException("no stored solid");
                List<JObj> snapshots = new List<JObj>();
                JArr read = new JArr();
                List<string> left = new List<string>();
                foreach (SurfaceBody body in def.SurfaceBodies)
                {
                    if (!body.IsSolid)
                    {
                        left.Add(name + ": the surface body " + body.Name + " isn't in the finished shape");
                        continue;
                    }
                    List<object> pieces = LumpSplit.Pieces(app.TransientBRep, body);
                    List<double> volumes = new List<double>();
                    for (int i = 0; i < pieces.Count; i++)
                    {
                        string bodyName = i == 0 ? body.Name : body.Name + " (" + (i + 1) + ")";
                        double[] mass;
                        snapshots.Add(Snapshot(app, pieces[i], id, name, bodyName, folder, out mass));
                        volumes.Add(mass[0]);
                        read.Add(ModelBuilder.Body(bodyName, mass[0], mass[1], new[] { mass[2], mass[3], mass[4] })
                            .Add("visible", body.Visible));
                    }
                    if (pieces.Count > 1)
                        StoredShapeCompatibility.CheckPieces(body.Name, body.get_Volume(0.000001), volumes);
                }
                JObj stored = StoredShapeCompatibility.Combine(id, name, snapshots);
                listed.AddRange(read);
                foreach (string note in left) warnings.Add(note);
                return stored;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(name + ": stored final shape unavailable: " + ex.Message + "; tried " + tried);
            }
        }

        // One solid in a new unlinked document: its STEP text, and volume, area, and center in Inventor's units.
        private static JObj Snapshot(Inventor.Application app, object solid, string id, string name,
            string bodyName, string folder, out double[] mass)
        {
            Document scratch = null;
            string path = null;
            try
            {
                // A new unlinked document prevents the translator from following references.
                scratch = app.Documents.Add(DocumentTypeEnum.kPartDocumentObject, "", false);
                dynamic target = ((PartDocument)scratch).ComponentDefinition;
                StoredBodyTransfer.Add(app.TransientObjects, app.TransientBRep,
                    target.Features.NonParametricBaseFeatures, solid, BaseFeatureOutputTypeEnum.kSolidOutputType);
                MassProperties properties = ((PartDocument)scratch).ComponentDefinition.MassProperties;
                try { properties.Accuracy = MassPropertiesAccuracyEnum.k_VeryHigh; } catch (Exception) { }
                Point center = properties.CenterOfMass;
                mass = new[] { properties.Volume, properties.Area, center.X, center.Y, center.Z };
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
            finally
            {
                if (scratch != null) scratch.Close(true);
                if (path != null && System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }
    }
}
