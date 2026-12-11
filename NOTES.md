# Inventor direct edits

## Status by construct

- Move Face: refused by name. Added an explicit reader-first audit of both
  Definition and feature layouts for MoveType/MoveFaceType, Faces, Distance,
  DirectionReversed, and Transformation. Translation, rotation, and normal offset
  cannot safely share offset semantics without a source mode and sign probe.
- Delete Face: refused by name. Added Faces, Heal, and DeleteAll diagnostics.
  Surface deletion and healed solid deletion must not be conflated.
- Replace Face: refused by name. Added Faces, ReplacementFace, and TargetFace
  diagnostics. SolidCraft supports planar replacement; source surface identity,
  planarity, and target extension semantics are not established here.
- Face Draft: remains refused by name with its existing independent audit of
  Faces, PullDirection, DraftAngle, NeutralPlane, and Direction. No evidence
  establishes the neutral/pull and signed-angle convention for exact replay.

This change improves actionable refusals only. Geometry mapping, new construct
models/goldens, and mass/face matching are blocked on source getter and semantic
readback evidence. No fixture ID is expected to flip to match from this change.
No unsupported geometry is silently approximated.

## Evidence and validation

Inspected the released 0.60.2 command catalog: solid.offset_face supports signed
outward distance; solid.transform_face supports translation/rotation;
solid.replace_face supports planar targets; solid.draft takes neutral, pull,
and angle. Existing shared offset_faces and draft kinds cover offsets/drafts.
Inspected Inventor round 12 results and the earlier flange lane notes; neither
provided the required direct-edit mode/sign evidence. DE-06 shell and DE-13 coil
probe directories describe other constructs, not these direct-edit semantics.

Synthetic C# tests cover each direct-edit refusal with throwing, null, and
readable getters, ensuring every audit proceeds independently and readable
properties alone do not authorize emission. C# tests were not run: this machine
has neither dotnet nor msbuild. Windows CI must compile/run addin/tests.
`git diff --check` passed. No cargo/buildq job was started.

## Shared changes

None. No schema, emitter, golden, or model files changed.
