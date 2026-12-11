# Inventor hole variants

## Done

Sketch-point drilled, counterbore and countersink holes retain evaluated world
centres and the existing inward direction conversion. Distance holes now read
FlatBottom/FlatBottomed and, for a conical drill, BottomTipAngle/DrillPointAngle/
TipAngle (parameter Value or a double in radians). No missing angle implies a
default. Flat blind holes use 180 degrees; conical simple holes use the shared
emitter's drilled command. Through-all holes retain their existing behavior.
Spotface maps to counterbore, with SpotFaceDiameter/CBoreDiameter and
SpotFaceDepth/CBoreDepth fallback chains. Clearance holes retain the actual
HoleDiameter; no nominal screw size is substituted. Missing members report all
names attempted. Synthetic C# tests cover flat, conical, old API fallback,
missing members, invalid angles and unrepresentable conical variants.

The shared schema now declares the already-emitted tip_angle_deg field. The
emitter rejects invalid angles and conical counterbore/countersink bottoms
instead of silently flattening them. Added three model/golden pairs and Rust
comparison/refusal tests.

## Refused by name and why

- Tapped: thread geometry is not translated; a clearance cylinder is not a tap.
- Linear, concentric and on-point placement: no established evaluated entry plane
  getter; the diagnostic includes PlacementType. Sketch points only are enabled.
- To-face/to-object and other extents: ExtentType is named; no arbitrary distance
  or through-all substitution.
- Symmetric extent: no single drilling direction represents it.
- Conical-bottom counterbore, spotface and countersink: the shared command only
  cuts a drill cone for type drilled. Flat bottoms are supported.
- Unknown HoleType, missing placement points, missing/null bottom/spotface
  properties, and invalid angles remain explicit failures.

## Evidence and fixture expectations

R12's 156 rows contain no Hole refusal text. Published Inventor hole failures
S13a/S13b/S13c/S13d concern an existing Face1 entry position; this change does not
claim to fix those sheet-metal fixtures. P03a/P03b through holes already match.
O02a is a candidate for the new blind drill path; it is absent from R12, so a
flip cannot be asserted before a Windows export. O06a's simple/counterbore/
countersink features can export with supported placement/extents, but its tapped
feature remains refused, so the complete fixture is not expected to flip.
No measured source-fixture flip is claimed.

Earlier exp5-inv-flange NOTES confirm the old-interop late-bound fallback pattern,
but provide no hole getter evidence. New bottom and spotface spellings are
candidate API names, not claims established by a DE-06/DE-13 property dump.
A Windows Inventor rerun must confirm those getters and depth semantics before
claiming source mass/face equivalence. Private fixture contents were not copied.

## Validation

SolidCraft CLI 0.60.2 eval: all three new goldens EXIT 0, no feature warnings.
Analytic volume checks (tolerance 1e-6 mm3) pass:
- box_blind_drilled: 11813.365062947034 mm3, 8 faces.
- box_spotface: 11729.823031791278 mm3, 10 faces.
- box_blind_countersink: 11784.277304453502 mm3, 9 faces.

JSON parsing and git diff --check pass. Rust and C# tests are written but not run:
no cargo or .NET compiler is available under this lane's rules. CI must compile
and run them; Windows must verify actual Inventor extraction and scorer results.

## Shared changes

Mirror these files byte-for-byte into the Fusion repository:
- crates/solidcraft-emit/src/lib.rs
- crates/solidcraft-emit/tests/golden.rs
- model-schema/model.schema.json
- tests/models/box_blind_drilled.json
- tests/models/box_spotface.json
- tests/models/box_blind_countersink.json
- tests/golden/box_blind_drilled.solidcraft.json
- tests/golden/box_spotface.solidcraft.json
- tests/golden/box_blind_countersink.solidcraft.json
