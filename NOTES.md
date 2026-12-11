# Inventor surface slice

## Thicken — done, bounded mapping

New-body ThickenFeature on one face of the sole solid from one preceding new
extrusion now uses the existing shared `thicken` kind. Explicitly names that
extrusion's replay body. Copies the selected face with surface.offset, then
surface.thicken, then removes the construction surface. Positive, negative and
symmetric directions are represented by signed thickness and symmetric mode.
Uses the existing DE-01 evidenced Direction, Distance, Operation, InputFaces,
AutomaticFaceChain, AutomaticBlending and CreateVerticalSurfaces names. Indexed
InputFaces access tries get_Item before the dispatch Item property fallback.
Existing join-positive/cut-negative solid-face offset mapping remains available.

Refused by name: multi-face inputs (sewing/adjacency unverified), automatic face
chain/blending, existing surface-body inputs without a replayed producer,
multiple preceding solid features, multiple extrusion profiles or source bodies,
and unknown operation/direction values. No guessed source body names.

## Other surface constructs — refused by name

BoundaryPatchFeature, StitchFeature/KnitFeature, SculptFeature,
TrimFeature/TrimSurfaceFeature and ExtendFeature/ExtendSurfaceFeature explicitly
refuse. No verified shared patch/stitch/sculpt/trim/extend replay exists in this
branch. Boundary continuity, sewing tolerance, region choice and extension tools
cannot be replaced by an approximate solid. These constructs are not implemented
by this one-construct slice; they need additional surface producers/commands.

## Fixture expectations

Round 12 results.json contains 156 rows and no thicken, patch, stitch, sculpt,
trim-surface or extend-surface named failures. No published fixture ID can be
honestly promised to flip from that evidence. The new synthetic
thicken_inventor model exercises the supported box-top symmetric new-body case.
Actual Inventor fixture export/mass/face comparison remains required on Windows.

## Validation

- solidcraft-cli 0.60.2 eval tests/golden/thicken_inventor.solidcraft.json: EXIT 0;
  two closed solids, 12 faces, volume 14400 mm3, area 6480 mm2, no feature errors.
  Added slab alone: volume 2400 mm3, area 2680 mm2, z bounds 9..11 mm.
- Python jsonschema validation of the new model: passed.
- git diff --check: passed.
- Synthetic C# tests added for direction/sign/symmetry, invalid sizes, face count,
  chain/blending, operations and named refusals. Not run: no .NET here.
- Rust golden regression wired into rule_fillet_and_thicken_goldens; CI must run
  it. No cargo executed on fleet. Actual Inventor 2016 extraction remains untested.

## Shared changes

Mirror these files byte-for-byte to the Fusion repository:
- crates/solidcraft-emit/src/lib.rs
- crates/solidcraft-emit/tests/golden.rs
- model-schema/model.schema.json
- tests/models/thicken_inventor.json
- tests/golden/thicken_inventor.solidcraft.json

Shared change is additive: optional remove_source_faces cleans up copies created
by source_faces. Existing thicken models keep their previous behavior.
