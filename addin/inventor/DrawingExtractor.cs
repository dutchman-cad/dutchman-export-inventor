using System;
using System.Collections.Generic;
using System.Globalization;

namespace Dutchman.Export.Inv
{
    // Interop-independent access permits the same adapter to run against test fakes.
    public sealed class DrawingExtractor
    {
        private readonly Func<object, string> enumName;
        public DrawingExtractor(Func<object, string> names = null)
        {
            enumName = names ?? (value => value.ToString());
        }

        public JObj Extract(dynamic doc)
        {
            var sheets = new JArr();
            var refusals = new JArr();
            string source = null;
            string projection = null;
            foreach (dynamic sheet in doc.Sheets)
            {
                string name = sheet.Name;
                var views = new JArr();
                var dimensions = new JArr();
                string p = doc.StylesManager.ActiveStandardStyle.FirstAngleProjection ? "first" : "third";
                if (projection != null && projection != p) refusals.Add(name + ": mixed drawing projections refused");
                projection = p;
                foreach (dynamic view in sheet.DrawingViews)
                {
                    string vn = view.Name;
                    string kindName = enumName(view.ViewType);
                    string kind = kindName == "kStandardDrawingViewType" ? "base" : kindName == "kProjectedDrawingViewType" ? "projected" : kindName == "kSectionDrawingViewType" ? "section" : kindName;
                    if (kind != "base")
                    {
                        refusals.Add(name + "/" + vn + ": drawing view " + kind + " refused; dependent views require generated parent IDs; other view kinds have no shared mapping");
                        continue;
                    }
                    string reference;
                    try
                    {
                        dynamic descriptor = view.ReferencedDocumentDescriptor;
                        if (descriptor.ReferenceMissing || descriptor.ReferenceSuppressed) throw new InvalidOperationException("missing or suppressed reference");
                        reference = descriptor.ReferencedDocument.FullFileName;
                        if (string.IsNullOrEmpty(reference)) throw new InvalidOperationException("unsaved reference");
                    }
                    catch (Exception ex)
                    {
                        refusals.Add(name + "/" + vn + ": unresolved drawing source: " + ex.Message);
                        continue;
                    }
                    if (source == null) source = reference;
                    if (!string.Equals(source, reference, StringComparison.OrdinalIgnoreCase))
                        refusals.Add(name + "/" + vn + ": drawing source model mismatch");
                    string orientation = Orientation(enumName(view.Camera.ViewOrientationType));
                    double scale = view.Scale;
                    views.Add(new JObj().Add("name", vn).Add("kind", "base").Add("source_model", reference)
                        .Add("orientation", orientation).Add("scale", scale.ToString("R", CultureInfo.InvariantCulture) + ":1")
                        .Add("position_mm", new double[] { (double)view.Position.X * 10, (double)view.Position.Y * 10 }));
                }
                int index = 0;
                foreach (dynamic dimension in sheet.DrawingDimensions)
                {
                    // Inventor dimensions have no stable Name property. Collection order supplies an identity.
                    ++index;
                    string dn = "dimension-" + index.ToString(CultureInfo.InvariantCulture);
                    string kind = enumName(dimension.Type);
                    dimensions.Add(new JObj().Add("name", dn).Add("kind", kind));
                    refusals.Add(name + "/" + dn + ": drawing dimension " + kind + " refused; associative dimensions require generated view IDs");
                }
                sheets.Add(new JObj().Add("name", name).Add("width_mm", (double)sheet.Width * 10)
                    .Add("height_mm", (double)sheet.Height * 10).Add("views", views).Add("dimensions", dimensions));
            }
            // A CAD path is retained as evidence, never rewritten to a fictitious SolidCraft file.
            if (source == null) refusals.Add("drawing: no resolved referenced model");
            else refusals.Add("drawing: source " + source + " is a CAD reference; supply a mapped SolidCraft design before replay");
            return ModelBuilder.Root("2016", (string)doc.DisplayName, new JArr(), new JArr(), new JArr(), new List<string>(), null)
                .Add("drawing", new JObj().Add("name", (string)doc.DisplayName).Add("projection", projection ?? "third")
                    .Add("source_model", source ?? "unresolved").Add("sheets", sheets).Add("refusals", refusals));
        }

        private static string Orientation(string value)
        {
            switch (value)
            {
                case "kFrontViewOrientation": return "front";
                case "kBackViewOrientation": return "back";
                case "kTopViewOrientation": return "top";
                case "kBottomViewOrientation": return "bottom";
                case "kLeftViewOrientation": return "left";
                case "kRightViewOrientation": return "right";
                case "kIsoTopRightViewOrientation": return "iso_front_right";
                case "kIsoTopLeftViewOrientation": return "iso_front_left";
                case "kIsoBottomRightViewOrientation": return "iso_back_right";
                case "kIsoBottomLeftViewOrientation": return "iso_back_left";
                default: return value; // The emitter names unsupported custom cameras.
            }
        }
    }
}
