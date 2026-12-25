# Inventor partial flange widths

Centered widths, unequal setbacks, and reliefs with a size are now exported from measured faces, so the refusals below hold only for the first of the two ways a flange is read. See
[inventor-sheet-measuring.md](inventor-sheet-measuring.md). Not tried in Inventor yet.

Offset, width with offset, and from-to width extents now use measured bend
cylinders instead of Inventor definition offsets. Attachment endpoints are copied
before the feature; cylinders are read with the history marker immediately after
it. The history marker is restored even on refusal. Measurements use centimeters
internally and emit millimeter `start_setback` and `end_setback` values.

The reader requires exactly two nearby cylinders parallel to each selected straight
edge, with matching axial spans inside that edge. Different setbacks on separate
edges, missing cylinders, inconsistent cylinders, centered widths, non-Tear relief,
and edges meeting at corners are not supported yet. Existing independent-edge
clearance requirements still apply. Per-edge overrides are measured rather than
silently discarded.

Equal setbacks require no orientation. Unequal setbacks remain a named refusal:
the Inventor reader does not yet retain a proven base thickness growth direction.
A picked face normal and the flange flip do not establish that
direction. SolidCraft's start is the end met walking with the sheet on the left,
viewed from the base thickness growth side. The measurement helper accepts a
proven direction for future callers, but the Inventor adapter supplies none.

Fake cylinder-span tests cover equal widths, unit conversion, inconsistent spans,
missing cylinders, out-of-edge spans, and unknown growth direction. Windows
Inventor replay is still required to validate the COM topology path; synthetic
span tests do not establish real Inventor geometry equivalence.
