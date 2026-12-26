# Inventor contour flanges

Standalone contours export as `sheet.flange` with `type: contour`.
Positive and negative widths follow the sketch normal; negative reverses the
extrusion. A symmetric neutral width is the total width. Replay uses half on
each side. Thickness, radius, K-factor, and resolved bend reliefs go on the sheet
rule. Material placement uses the default side1 setting.

## Second width distance

Since Inventor 2023 a distance width can have a second distance on the other side
of the sketch: [`IsDistanceWidthExtentAsymmetric`][asymmetric] says whether it is
used, and [`DistanceWidthExtentTwo`][two] holds it. A `sheet_contour` has a width on
one side, or a total width with half on each side. So:

| Second distance | Export |
| --- | --- |
| the Inventor library has no such member (2016 to 2022), or it isn't used | as before |
| equal to the first | `symmetric`, with `distance_mm` the sum of both |
| different from the first | refused as `ContourFlange_second_width`; both distances are in the reason and in `source_values.width_extent` |
| can't be read, or isn't a positive length | refused as `ContourFlange_second_width`, with the reason |

[asymmetric]: https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/ContourFlangeDefinition_IsDistanceWidthExtentAsymmetric.htm
[two]: https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/ContourFlangeDefinition_DistanceWidthExtentTwo.htm

### Other extents with a second distance

The 2022 and 2026 references were compared for every feature the exporter reads.
Pages are under `https://help.autodesk.com/cloudhelp/2026/ENU/Inventor-API/files/`.

| Extent | Page | Second distance | Export |
| --- | --- | --- | --- |
| Contour flange width | `ContourFlangeDefinition.htm` | since 2023 | see above |
| Extrusion that starts from a face or work plane | `DistanceFromFaceExtent.htm` | `IsTwoDirectional` and `DistanceTwo`, since 2018 | from a work plane: `two_sides` with `start_offset_mm`; it was ignored before. From a face: refused, as before |
| Extrusion by a distance | `ExtrudeDefinition.htm` | `ExtentTwo`, since 2012 | `two_sides`, as before |
| Edge flange width | `FlangeDefinition.htm`, `OffsetWidthExtent.htm` | two offsets | measured on the bend, as before |
| Edge flange height, face, cut, hole, rib, thicken, hem | `DistanceHeightExtent.htm`, `FaceFeatureDefinition.htm`, `CutDefinition.htm`, `DistanceExtent.htm`, `HoleFeature.htm`, `RibDefinition.htm`, `ThickenFeature.htm`, `HemDefinition.htm` | none | unchanged |

None of this has been tried in Inventor.

## Thickness side

`source_values.thickness_side` says on which side of the profile the sheet
thickness is: `left`, `right`, or `centered`. It is there on replayed and on
refused contour flanges, and the export to SolidCraft doesn't use it.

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
