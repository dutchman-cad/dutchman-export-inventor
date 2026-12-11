# Mirror plane export: blocked on Inventor 2016 member evidence

The full4 evidence identifies five rows with the same MirrorPlane read failure:
P09a, P09b, P29a, X14a, and X14b.

Current cause: ReadMirror in addin/inventor/Extractor.cs calls
EdgeCompatibility.FeatureInput(feature, "MirrorPlane"). That helper tries
Definition.MirrorPlane and then Feature.MirrorPlane. Both paths fail with
DISP_E_UNKNOWNNAME in the recorded Inventor run. This does not establish the
correct replacement member or whether MirrorFeature has a Definition object.

The supplied private inv2016-members.txt was checked: its type headers do not
include MirrorFeature. No replacement interop members were used or guessed.
Per the brief's explicit missing-type stop rule, obtain the Inventor 2016
MirrorFeature member listing with the fleet-side member inspection script
before implementing the fix. Include the actual plane input's declared type
and its geometry members if those are not covered by that listing.

No exporter code or tests were changed. Shared crates/solidcraft-emit,
model-schema, tests/golden, and tests/models remain unchanged.

Expected validation targets after implementation are P09a, P09b, P29a, X14a,
and X14b. Their MirrorPlane read errors should disappear; mass-property matches
cannot yet be promised because ReadMirror also rejects feature parents for
inexact joined replay. The source selections must be checked on a real rerun.

Checks completed: inspected the supplied interop type headers, the five full4
failure rows, and the current ReadMirror/FeatureInput paths. No cargo, build,
or tests ran. Regression tests, XPS compilation, and real Inventor fixture
validation remain blocked pending the missing member evidence and code fix.
