# Remaining Inventor 2016 chamfers

Partial fix; exact reference-face export is BLOCKED on missing member evidence.

The full4 summary identifies P05c, P05d and P22b as type discovery failures:
the reader attempts to load ChamferTypeEnum, which is absent in Inventor 2016.
The supplied member inventory confirms ChamferFeature.DefinitionType returns
ChamferDefinitionTypeEnum: kDistance (26881), kDistanceAndAngle (26882), and
kTwoDistances (26883). The reader now decodes that enum and maps those names
to the existing exporter kind names. Regression cases exercise all three
names through the feature DefinitionType fallback and preserve unknown names
for explicit refusal. No numeric values or geometry are guessed.

P05e, P05f and P22c fail reference-face discovery. The supplied inventory has
only the base ChamferDefinition (Application, Parent, Type), not
DistanceAndAngleChamferDefinition or TwoDistancesChamferDefinition. Those two
types must be inventoried on the Windows/fleet side, including their size and
reference-face members, before an exact implementation can be written. Per the
brief's instruction to stop rather than guess when a needed type is missing,
this lane leaves reference-face handling unchanged. The existing rollback and
edge-selection implementation is retained.

Rows expected to clear the type-discovery failure: P05c, P05d, P22b. These are
not claimed to flip to passing mass comparisons: subtype parameter/reference
reads still need verification. P05e, P05f, P22c remain blocked. No six-row
success is claimed without the real Inventor rerun.

Validation: git diff --check passed. C# tests were added but not executed:
dotnet, mcs and mono are unavailable here. No cargo or buildq jobs were run.
Remaining validation: C# regression executable, XPS compilation, Inventor
2016 export and fixture/mass comparisons on Windows after obtaining the
missing subtype member evidence and completing reference-face support.

Shared crates/solidcraft-emit, model-schema, tests/golden and tests/models
were not changed. Private member inventories were not copied into the repo.
