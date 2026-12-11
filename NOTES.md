# Inventor evaluated work features

## Done

Work planes are resolved from Inventor's evaluated Plane, with Geometry as a
late-bound fallback. This handles offset, angled, three-point, tangent and
midplane constructions without reimplementing their dependency graphs. Their
construction definitions do not determine a sketch's in-plane rotation: retain
SketchToModelSpace for the absolute sketch origin and both axes. Validate that
frame and report the sketch name on failure. No origin-plane substitution.

Work axes resolve Line then Geometry; work points resolve Point then Geometry.
Validate finite coordinates and nonzero directions before using geometry.
Plane consumers (mirror, split, extrusion limits), pattern and coil axes, and
work-geometry metadata use these readers. Failed metadata items report their
name and allow subsequent items to be read. Missing, null, invalid or wrong-type
evaluated geometry refuses with the work feature name and all aliases attempted.
Plane/Line/Point are the typed API properties already used in this repository;
Geometry is a candidate fallback, not a claim of a demonstrated 2016 getter.
No definition-property spellings are assumed.

## Refused by name / limits

Unevaluated definitions are refused rather than approximated from incomplete
construction inputs. Singular/non-finite sketch frames are refused by sketch
name. Existing restrictions on slanted extrusion limits, coil orientation, and
revolve axes outside the profile sketch remain: resolving work geometry cannot
remove downstream emitter limitations. Work points are exported as absolute
metadata; this does not add new point-based feature kinds. Work-plane and axis
frames retain the evaluated normal/direction; an arbitrary in-plane orientation
is never invented for a plane. Sketches supply their own full frame.

## Fixture expectations

No specific R12 fixture flip claimed: the results contain no named unresolved
work-feature failure; P09a/P09b mirror failures describe feature replay limits.
DE-06/DE-13 construction families should retain their exact evaluated placement
when referenced, subject to the dependent feature's existing support. Live
Inventor fixture export and mass/face scoring are still required.

## Checks

Added synthetic C# tests for five construction labels using an absolute rotated
frame, cm-to-mm placement, null fallback, exhaustive named refusal, invalid
vectors and singular frames. These exercise evaluated geometry, not construction
API calls. C# cannot compile on this machine; Windows/CI must run addin/tests.
Added a rotated/translated box model and golden and a Rust golden comparison.
Released solidcraft-cli 0.60.2 eval passed: closed solid, 6 faces, volume 12000 mm3,
area 3800 mm2. Log and measurements are in .lane/. git diff --check passed.
No cargo run; CI must run the targeted work_plane_frame_matches_golden test.

## Shared changes

- crates/solidcraft-emit/tests/golden.rs (additive golden registration)
- tests/models/work_plane_frame.json
- tests/golden/work_plane_frame.solidcraft.json

No schema or emitter behavior changes. Mirror these files to the Fusion repo.
