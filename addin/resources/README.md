# Command icons

The export and About SVG drawings are copied from the Apache-2.0 Fusion exporter,
`dutchman-export-fusion/addin/resources`. The sail and hull derive from the
Apache-2.0 Dutchman app mark; the arrow and information badges belong to the
exporter. This repository's LICENSE applies. No Autodesk artwork is used.

`icon.svg` and `icon-dark.svg` are the full drawings. `icon-16.svg` and
`icon-16-dark.svg` simplify the sails at small sizes. `inventor/CommandIcon.cs`
translates their paths and colors to GDI drawings at Inventor's standard 16 pixel
and large 32 pixel sizes, with transparent corners. The drawings are compiled into
the add-in, so installation needs no separate image files or image renderer.
