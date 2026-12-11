# Inventor threads and chamfers

## ThreadFeature — done for cosmetic; modeled refused by name

ThreadFeature now emits the existing shared `thread` kind with a millimetre
cylindrical-face selector and catalogue designation. Inventor ThreadFeature is
cosmetic; optional Modeled/IsModeled flags, when exposed, are checked and true is
refused. Explicit modeled geometry is not approximated as cosmetic: its profile,
handedness and limits have not been established for replay. Non-cylindrical,
multiple-face and multiple-body selections are refused by name.

Fallbacks: ThreadInfo/ThreadInformation, ThreadDesignation/Designation,
ThreadedFace/ThreadedFaces. Required-input failure reports all names tried.
Collections use the existing Indexed helper for 2016 interop. No Path/File uses
were introduced.

Added synthetic C# tests and an Inventor cosmetic-thread model/golden. The modeled
shared kind and its existing golden remain available, but this reader deliberately
refuses modeled input until a complete exact mapping is established.

## ChamferFeature — done for standard variants; setbacks refused by name

Retains shared equal-distance, two-distance and distance-angle mapping and existing
reference-face ordering validation. Added first-distance DistanceOne fallback,
second-distance DistanceTwo fallback, ChamferAngle fallback, and
Face1/Face/ReferenceFace fallback with every tried name in failures. Existing
ChamferType/DefinitionType/runtime-subtype and edge collection fallbacks remain.
Nonzero Setback/SetbackDistance/CornerSetbacks inputs are now refused explicitly;
shared chamfer has no corner-setback representation. Unknown setback collection
shapes refuse with the property name. Missing optional setback members retain the
ordinary definition behavior. Non-planar/ambiguous or mixed reference orderings
continue to refuse rather than guess.

Synthetic C# tests cover fallback diagnostics and zero/nonzero setbacks; existing
chamfer builder tests and two-distance/distance-angle models/goldens cover sizes,
units, angles, and reference ordering.

## Fixture expectations

Round 12 evidence: P05a/P05b and X15a failed on Definition.Edges; P05c/P05d failed
on the chamfer type chain; P05e/P05f failed on distance-angle reference mapping.
The existing edge/type fallback work plus this lane's reference aliases target
P05a–P05f and X15a. In particular P05e/P05f may flip if their adjacent faces satisfy
the exact planar ordering check. These are candidates, not measured flips; no
Inventor host is available here. Round 12 has no ThreadFeature failure row, so no
specific thread fixture flip is claimed. Setback fixtures remain explicit refusals.

## Validation

- `git diff --check`: passed.
- Released solidcraft-cli 0.60.2 eval: inventor_thread_reader passed (volume
  3141.592653589793 mm3, 3 faces); chamfer_two_distances passed (11960 mm3,
  7 faces); chamfer_distance_angle passed (11988.452994616207 mm3, 7 faces).
- CLI reports and scratch scripts are under .lane/.
- C# tests added, inspected but not compiled: no .NET compiler here.
- Rust golden assertion added; cargo not run on this machine. CI must compile
  Rust/C#, compare the new model/golden, and Windows must validate API dispatch
  and fixture mass/face matches. No buildq job is running.

## Shared changes

Mirror these additive files/changes into the Fusion repository:

- crates/solidcraft-emit/tests/golden.rs (new Inventor reader golden assertion)
- tests/models/inventor_thread_reader.json (new cosmetic Inventor model)
- tests/golden/inventor_thread_reader.solidcraft.json (new expected script)

No shared schema or emitter implementation changes were needed.
