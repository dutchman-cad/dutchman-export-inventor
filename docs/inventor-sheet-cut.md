# Inventor sheet-metal cuts

`CutFeature` is refused as `SheetCut_unmapped`. Exact replay requires the cut
profile, extent, material side, and across-bend behavior. These semantics have
not been verified for Inventor 2016 extraction. An ordinary solid extrusion cut
is not a demonstrated equivalent for a cut crossing folded sheet faces.

The unsupported timeline item retains the source feature name and type. Complete
timeline exports stop at that item instead of silently omitting the cut.

Refused cuts retain the chosen profile regions, extent, direction with the sign of the sketch normal, and known across-bend source values where readable. See [source values](source-values.md).
