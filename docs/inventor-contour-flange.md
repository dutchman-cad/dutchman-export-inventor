# Inventor contour flanges

Standalone contours export as `sheet.flange` with `type: contour`.
Positive and negative widths follow the sketch normal; negative reverses the
extrusion. A symmetric neutral width is the total width. Replay uses half on
each side. Thickness, radius, K-factor, and resolved bend reliefs go on the sheet
rule. Material placement uses the default side1 setting.

The standalone reader accepts a planar line and arc path with a distance width
and a linear K-factor rule. Every missing object becomes a named refusal.
An absent edge collection after creation does not prove a standalone sheet:
Inventor can consume attachment edges.

The reader rolls the end of part back to before the feature, reads its attachment
edges again, and checks for an existing body. Only an empty or absent edge list
with no earlier body establishes a standalone sheet. A prior body causes a named
refusal, even when the edge list is empty. The history marker is restored in a
finally block after successful or failed reads. Failure to read or restore history also
refuses the feature.

Refused contour flanges keep width, direction, path references, attachment edges,
and sheet settings where readable in `source_values`; see [source values](source-values.md).
A null collection is reported as unread when gathering attachment observations.
The null edge collection is a probable explanation for the old crash, not a
confirmed diagnosis.

Nothing has run on Inventor yet. The maintainer smoke run must cover a standalone
contour flange and one following an existing sheet. Test a consumed edge
collection and failed optional reads. Confirm the end of part stays where it was.

## Interop review

The new typed member is `PartComponentDefinition.GetEndOfPartPosition`
(with two object output arguments). Existing code notes that late dispatch of this
method fails in 2016; this reader uses the typed call. New runtime probes include
`ContourFlangeDefinition.MiterGap`,
`CornerOptions.CornerReliefShape`, `CornerOptions.CornerReliefSize`, and
`BendOptions.BendReliefRemnant`. These are fail-soft probes, not claims of 2016
availability. They require review on Inventor 2016. The remaining typed contour, flange, path, edge, and body members were
already used in Extractor.cs. The history query must succeed before rollback;
otherwise the feature is refused without moving the marker.
