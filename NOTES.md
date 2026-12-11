# Remaining Inventor 2016 chamfers

Implemented the round-2 reference-face and subtype reads; retained the round-1
ChamferDefinitionTypeEnum decoding (kDistance, kDistanceAndAngle, kTwoDistances).

Cause: the base ChamferDefinition dispatch does not expose the subtype inputs.
The 2016 interfaces end in Def, not Definition. The old Face1 lookup and
Distance1/Distance2 guesses do not describe those interfaces.

Members used from the supplied Inventor 2016 inventory:
- DistanceChamferDef.Distance (Parameter).
- DistanceAndAngleChamferDef.Distance, Angle (Parameter), Face (Face).
- TwoDistancesChamferDef.DistanceOne, DistanceTwo (Parameter), Face (Face).

The extractor casts to those actual interfaces and reads their members directly.
Face is matched to the selected edge's adjacent faces by TransientKey, while
the history marker is before the feature. The existing planar face normal
ordering maps that exact reference to the shared flip value. Non-adjacent
references, non-planar faces, ambiguous normal ordering, and mixed flip values
remain explicit failures. Rollback restoration and original edge selection
are retained. Runtime type fallback now recognizes the real Def names too.

Rows expected to flip after the combined enum and subtype/reference fixes:
P05c, P05d, P05e, P05f, P22b, P22c. The first three type-discovery failures
(P05c, P05d, P22b) now reach the typed input reads; the other three previously
failed at Face1. Passing mass comparisons still require an Inventor rerun.

Tests added to the C# regression executable cover the three 2016 subtype
names, reference-face matching through separate wrappers with identical keys,
both adjacent-face enumeration orders, both reference choices, and rejection
of a non-adjacent reference. Existing enum and geometry/size checks remain.

Validation: git diff --check passed. No cargo or buildq jobs were run.
C# tests could not execute here: dotnet, mcs, and mono are unavailable.
Remaining validation: C# regression executable, Windows XPS compilation with
Inventor 2016 interop, six-row export and fixture/mass comparisons.

Shared crates/solidcraft-emit, model-schema, tests/golden and tests/models
were not changed. No private member inventory was copied into the repo.
