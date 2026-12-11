# Contour flange and corner round

## Corner round — reader implemented; source validation pending

Added late-bound CornerRoundEdgeSets aliases at Definition, CornerRoundDefinition,
and feature level, with per-set radius and selected edges. Single-radius definitions
try Definition, CornerRoundDefinition, then feature Radius/Edges. Missing/null
members advance the chain; readable invalid selections refuse rather than falling
back. Input edge points are read with the feature rolled back; the end-of-part
marker is restored in finally. Multiple constant-radius groups use the existing
fillet path. No body-wide edge inference or style radius defaults.

S07a, S07b, S07c, S15a, S15b are candidate flips if the 2016 runtime exposes one of
these shapes. None is claimed to match yet. The synthetic sheet corner-round
model/golden verifies the target operation, not the private source parts.

## Contour flange — refused by name; exact translation blocked

S08a, S08b, S09a, S09b still refuse. R12 reports BendRadius readable, Edges null,
and Profile, Extent, attachment and bend options unavailable. Earlier sheetmetal
notes likewise have no verified contour attachment mapping. The reader now tries
Profile/Path/ContourFlangePath/Sketch, Extent/DistanceExtent/WidthExtent/Distance,
Edge/Edges/AttachmentEdge/EdgeSet.Edges, ThicknessDirection/MaterialSide/Direction,
and relief aliases independently. Failures list every attempted name in that
category. Names beyond R12 are hypotheses for the pending XPS property dump.
A readable category is explicitly reported as unverified, never emitted as an
approximate body or attachment. Exact contour export is blocked on that property
dump and source attachment/material-side/relief semantics. No contour golden
claims an implemented mapping.

## Validation

- git diff --check passed.
- Released SolidCraft 0.60.2: new inventor_corner_round golden eval --quiet passed,
  exit 0. Log is in .lane/corner-round-eval.log.
- Synthetic C# tests cover alias ordering, null/missing fallbacks, full attempted
  name diagnostics and corner-round cm-to-mm serialization. Not run: no .NET.
- Added Rust golden comparison; not run here (no cargo permitted).
- Still required: CI compilation/C# tests and Rust golden comparison; Inventor
  property dump and all nine source mass/face comparisons. All-fixtures matching
  remains unverified; contour translation remains blocked as described above.

## Shared changes

Additive files for mirroring to the Fusion repository:
- crates/solidcraft-emit/tests/golden.rs (new golden test)
- tests/models/inventor_corner_round.json
- tests/golden/inventor_corner_round.solidcraft.json

No schema or emitter implementation changes.
