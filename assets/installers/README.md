# Installer artwork

These original Dutchman SVG drawings come from the Fusion exporter in the same project and use
this repository's Apache-2.0 license. They contain no Autodesk marks. The ship and export arrow
identify Dutchman; the wizard says Dutchman Export.

The pale backgrounds and dark ink stay readable in light and dark system appearances. Pictures
have their own opaque backgrounds, so their contrast does not depend on the wizard's colors.

`python3 scripts/installers/artwork.py .lane/artwork` renders `installer.ico`, `wizard.bmp`
(164 × 314), `wizard-small.bmp` (55 × 55), and both wizard pictures at twice those dimensions.
It requires librsvg, ImageMagick, and Liberation fonts. All sources and rendered pictures are
required; a missing picture stops release packaging. Generated pictures stay in `.lane/`.
