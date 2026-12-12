# Inventor contour flanges

Standalone contour flanges with a planar open sketch path and a distance width
extent export as `sheet.flange` with `type: contour`. Lines and arcs retain their
sketch curve ids. Positive and negative directions follow the Inventor sketch
normal; negative reverses extrusion. Symmetric distance is a total width in the
neutral model and becomes half that distance on each side in SolidCraft.

The sheet rule carries thickness, bend radius, linear K-factor, and resolved bend
relief dimensions. The contour uses SolidCraft's default side1 material placement.
Reliefs at the ends of an isolated, full-width contour do not interact with an
existing panel. Auto-mitering, face extension, and corner settings have no
attachment edges to act on in this case.

Edge-attached contours (including auto-mitering across edges), contours joining
an existing body, non-distance width extents, non-planar paths, and nonlinear
unfold rules remain named refusals. No existing-body join is approximated by a
new sheet body.
