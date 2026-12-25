# Inventor contour flanges

Contour flanges attached to a sheet are now exported as one edge flange per bend and edge, measured from their faces. See
[inventor-sheet-measuring.md](inventor-sheet-measuring.md). Not tried in Inventor yet.

Standalone contours export as `sheet.flange` with `type: contour`.
Positive and negative widths follow the sketch normal; negative reverses the
extrusion. A symmetric neutral width is the total width. Replay uses half on
each side. Thickness, radius, K-factor, and resolved bend reliefs go on the sheet
rule. The measured thickness side places the material.

## Thickness side

`thickness_side` says on which side of the profile the sheet
thickness is: `left`, `right`, or `centered`. A replayed contour flange has it on the step
itself, and SolidCraft's `orientation` follows it: `side2`, `side1`, or `center`. When the side
can't be measured, the contour flange is refused; before, the sheet was put on the right without a
warning. A refused one has it in `source_values`.

- **Travel direction:** the order of the curves in `curves` (`path.curves` on a
  refused flange). A path with one curve runs from that curve's exported `start`
  to its `end`; exported arcs run counterclockwise.
- **Normal:** `n` is the exported sketch plane's `x_dir` cross `y_dir`. It isn't
  Inventor's own sketch normal, which can point the other way.
- **Side:** with travel direction `t`, `left` is `n` cross `t`: your left when
  `n` points at you and the path runs upward. `right` is the opposite.
  `centered` means half the thickness is on each side.

`ContourFlangeDefinition` has no member for this side. The API reference was
checked for 2018, 2020, and 2022 to 2027 ([2022 page][definition]); the 2016 page
isn't online. The side is therefore measured from `ContourFlangeFeature.Faces`:
one face lies on a path curve, and another a sheet thickness away from it. Every
curve that shows such a pair must give the same side. Otherwise the side is absent
and `unread` says why, for example when later features removed the faces. The
reader never assumes a side.

[definition]: https://help.autodesk.com/cloudhelp/2022/ENU/Inventor-API/files/ContourFlangeDefinition.htm

The standalone reader accepts a planar line and arc path with a distance width
and a linear K-factor rule. Every missing object becomes a named refusal.
An absent edge collection after creation does not prove a standalone sheet:
Inventor can consume attachment edges.

The reader never moves the end of part. A contour flange is
standalone only when no unsuppressed feature comes before it: then there is no
earlier body and no edge to attach to. With an earlier feature and no listed
edges it is refused by name, because Inventor can consume the attachment edges.

Refused contour flanges keep width, direction, the sign of the sketch normal, path references, attachment edges,
and sheet settings where readable in `source_values`; see [source values](source-values.md).
A null collection is reported as unread when gathering attachment observations.
On Inventor 2016 a standalone contour flange has no edge collection at all.

## Interop review

New typed members are `ContourFlangeDefinition.GetWidthExtentType` and
`GetWidthExtent`, both documented since Inventor 2011. The thickness side, width
extents, and minimum remnant follow the API reference and haven't been tried in
Inventor. New runtime probes include
`ContourFlangeDefinition.MiterGap`,
`CornerOptions.CornerReliefShape`, `CornerOptions.CornerReliefSize`, and
`BendOptions.MinimumRemnant`. A probe that fails is listed as unread. The remnant
was read as `BendReliefRemnant` before. The API reference doesn't list that name, and
Inventor 2016 doesn't have it. The remaining typed contour, flange, path, edge, and body members were
already used in Extractor.cs.
