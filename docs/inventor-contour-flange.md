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

The reader never moves the end of part. On Inventor 2016 the program crashed soon
after a run that did, on three of four contour flange parts. A contour flange is
standalone only when no unsuppressed feature comes before it: then there is no
earlier body and no edge to attach to. With an earlier feature and no listed
edges it is refused by name, because Inventor can consume the attachment edges.

Refused contour flanges keep width, direction, path references, attachment edges,
and sheet settings where readable in `source_values`; see [source values](source-values.md).
A null collection is reported as unread when gathering attachment observations.
On Inventor 2016 a standalone contour flange has no edge collection at all.

## Interop review

No new typed member is used. New runtime probes include
`ContourFlangeDefinition.MiterGap`,
`CornerOptions.CornerReliefShape`, `CornerOptions.CornerReliefSize`, and
`BendOptions.BendReliefRemnant`. A probe that fails is listed as unread. On Inventor
2016 `BendReliefRemnant` isn't available; the others are. The remaining typed contour, flange, path, edge, and body members were
already used in Extractor.cs.
