# Flange direction, round 2

## Cause and implementation

The full4 evidence has 28 detailed rows whose first refusal is flange direction
unavailable. The old extractor guessed HeightExtent.Direction,
HeightExtentDirection, FlangeDirection and Direction. None was readable.
The reflected Inventor 2016 FlangeDefinition and FlangeFeature expose no
standalone direction property. FlangeDefinition.HeightExtent is the source
extent; SetDistanceHeightExtent takes PartFeatureExtentDirectionEnum.

The supplied member list does NOT include the concrete HeightExtent interfaces.
It therefore cannot establish a replacement direction getter name. Rather than
invent another spelling, FlangeCompatibility.ReadFlip queries the installed
interop interfaces supported by the actual HeightExtent COM object and selects
a readable, non-indexed property typed exactly PartFeatureExtentDirectionEnum.
This also works when the runtime type is __ComObject. The actual property name
is obtained from installed metadata, not assumed from the setter argument.
No private reference content is copied into the repository.

Members used: FlangeDefinition.HeightExtent and the supported extent interface's
reflected enum getter. kPositiveExtentDirection (20993) maps to flip=false;
kNegativeExtentDirection (20994) maps to flip=true. kSymmetricExtentDirection
(20995) and unknown values have no exact single-sided mapping and are refused.
Missing metadata, no supported getter, unreadable getters, and ambiguous getter
names are explicit refusals. No Boolean side or positive-direction default is
inferred. Existing bend-position, datum, relief and attachment validation remains.

## Rows expected to change

S02a, S02b, S02c, S02d, S02h, S02i,
S03a, S03b, S03c, S03d, S03e, S03f,
S04a, S04b, S04c, S04d, S04e, S04f, S04g,
S05a, S06a, S06b, S06c, S06d, S11a, S11b, S12a, S14a.

These 28 rows should advance past the old direction refusal if their extent
implements a readable direction-enum getter. This is an expectation to verify
on XPS, not a measured fixture pass. If the concrete extent exposes no such
getter, the new diagnostic says so explicitly. Full mass-property passes are
not promised: the evidence also reports null Edges and unavailable relief
members, and datum and bend-position mappings may refuse next.

## Tests and remaining validation

Added pure-core regression cases using interface-backed extents: positive,
negative, symmetric, unknown numeric value, throwing getter, absent getter,
null extent, invalid enum metadata, and ambiguous direction properties.
These exercise metadata discovery and reading as well as the flip mapping.

No cargo, compilation, or runtime tests were run. No dotnet, mono, or mcs is
installed locally. XPS must compile against Inventor 2016, run the addin test
runner, and re-export the 28 rows to verify actual COM interface discovery and
record subsequent refusals or passes. No buildq job was started.

Shared crates/solidcraft-emit, model-schema, tests/golden, and tests/models are
unchanged; this fix requires no shared-file changes. git diff --check passed.
