# Inventor multi-region extrudes and selected-face splits

The exporter reads every selected ProfilePath from ExtrudeFeature.Profile.
Material paths become regions and subtractive paths remain loops of their region.
The neutral extrude retains all selected regions in one feature. Join, cut, and
intersect preserve their operation. Connected new-body regions also export.

Disconnected new-body regions retain the named `MultiRegionNewBody` refusal:
Inventor keeps one multi-lump body while SolidCraft creates separate bodies.
Serializing several regions is supported, but does not resolve that body identity
difference. Splitting the source feature into several new-body commands would
change downstream body references and is not an exact mapping.

Face splits with FaceSplitSplitAll enabled read the input body's faces before
the feature. For selected faces the input selection is
not exposed (`FacesOrBody` has no getter in Inventor 2016), so the exporter takes
the faces that come apart, found by comparing the part before and after the split.
Synthetic regressions cover retained multi-region operations and selections,
disconnected new-body refusal, and the faces that come apart.
