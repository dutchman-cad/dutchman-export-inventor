# Loft mapping, round 2

Cause: round 1 conservatively rejected rail lofts and every non-null
MapPointCurves collection because their members were absent from the original
interop inventory. The expanded Inventor 2016 inventory supplies those members.
Sections remain LoftDefinition.Sections (ObjectCollection), with direct Profile
items; no LoftSections type is assumed. Regular loft support is retained.

Implemented: kLoftWithRails reads LoftRails.Count / Item, then LoftRail.Rail.
HasConditions gates validation of Condition; only free conditions are accepted.
Rails must consist of exported exact planar sketch lines/arcs/circles on one
sketch. Existing Path.SketchEntity extraction is reused. No tessellation occurs.

MapPointCurves.Count / Item, MapPointCurve.PointCount and GetPositionPoint(index)
produce ordered connectors, one anchor per section. Each position must match an
exported line endpoint in that section's selected Profile (1e-8 cm tolerance).
Anchors use the exported sketch line orientation and at=0 or at=1. This avoids
assuming GetPosition's numeric parameter has the shared connector convention.
Empty/null map collections produce no connectors. Incomplete maps are refused.

Other verified members retained: LoftFeature.Definition; LoftDefinition.LoftType,
FirstSectionCondition, LastSectionCondition, Closed, Centerline,
MergeTangentFaces, Operation; Profile.Parent and profile paths/entities.
No private inventory content was copied into the repository.

Precisely unsupported: kLoftWithCenterline; kLoftWithAreaGraphSections (including
LoftSectionDimensions driving/driven position/size constraints); closed lofts;
non-free section/rail conditions; MergeTangentFaces=false; point/face/edge
sections; interior/arc/spline/3D map positions; model-edge or 3D rail paths;
rails spanning sketches or using unexported curves. A rail loft with no rails
is refused. LoftSectionDimension and 3D sketch APIs are available, but the
shared mapping does not establish equivalent area-graph or 3D sketch behavior.
No required type is missing for the implemented subset.

Rows expected to flip: P11a, P11b, P32a, P32b are the four loft-warning rows in
invexp-full4/summary.txt. They are candidates, not verified passes: a row flips
only if all its loft inputs fit the exact subsets above and no other feature
blocks it. Runtime Inventor export and mass-property comparison are still needed.

Tests: LoftWallTests retains regular-loft option/refusal coverage and rail JSON
serialization; adds acceptance of rail topology, endpoint connector orientation,
and rejection of interior, degenerate and unexported endpoint anchors. Tests
are written but not executed (lane instruction: no cargo). git diff --check
passed. XPS compilation and COM fixture export remain to run on Windows.
Shared solidcraft-emit, model-schema, tests/golden and tests/models are unchanged;
existing emitter connector and rail pass-through requires no shared-file change.
