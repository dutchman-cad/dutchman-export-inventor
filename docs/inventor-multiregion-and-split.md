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
the feature. Selected-face splits retain the named refusal
`Split: selected-face split input FacesOrBody is not exposed by Inventor 2016`.
The selection check runs before rollback or result-face inspection. Result Faces
and their owning SurfaceBody do not establish the original selected subset.

The supplied Inventor member dumps do not contain a SplitFeature entry. They
therefore provide no verified Definition getter or consumed-face collection that
would justify replacing this refusal. See NOTES.md for the remaining API audit.
Synthetic regressions cover retained multi-region operations and selections,
disconnected new-body refusal, and the selected-face selection gate.
