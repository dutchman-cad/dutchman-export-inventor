# Inventor disconnected regions and To extents

## Done

Disconnected profile regions now remain in one extrude feature with every selected
region, using the existing shared extrude schema and emitter. Removed the
connectivity gate; retained the operation helper for callers. Synthetic C# tests
cover disjoint new/cut selections and serialization of both loops.

To extents retain the existing parallel work-plane distance mapping and face
selection mapping to solid.extrude's `to`, direction and extend_to_face. Target
lookup now tries ToEntity, ToFace, ToPlane, Entity, Face until it finds a usable
Face, WorkPlane or singleton FaceCollection. Unsupported values no longer stop
the fallback chain. Failure lists every name tried. Added validated finite target
point serialization and synthetic coverage. Direction and ExtendToFace are
required reads with named failure diagnostics.

## Evidence and named refusals

R12 has five disconnected refusals: X01a, X01b, X02c, X03b, X03c.
Expected to remove those refusals; source mass/face matching awaits rerun.
R12 has three kToExtent refusals: X11a, X11b, E01d (the brief says four;
no fourth kToExtent row exists in that result set). X11 note describes a post
ending on either the curved or flat face of a D-shaped base. These are candidate
flips pending actual returned COM target types. Current branch already supports
parallel work planes, which may already address E01d.

The full2 summary no longer records these refusals and reports broad mismatches,
so no match claim is made. DE-06/DE-13 evidence directories did not provide To
getter evidence in their text/JSON files. Fallback spellings are candidates, not
verified Inventor 2016 API claims. Earlier exp5 notes likewise require Windows
getter confirmation. Multiple target faces, unsupported target types,
nonparallel work planes, symmetric face directions and two-directional To
extents remain explicitly refused. Missing required options never imply defaults.

CLI creates two bodies for two disconnected regions, whereas Inventor may group
these as lumps of one body. The geometry is preserved in the new golden, but
later body-dependent operations and scorer face matching need fixture reruns.

## Validation

- git diff --check passed.
- CLI 0.60.2 eval: both new goldens passed, exit 0.
  Disconnected: two 12000 mm3 bodies. To-face cut: one 11250 mm3 body.
  Reports and logs are in .lane/.
- C# tests written and inspected; not executed (no .NET on this host).
- Rust golden comparisons await GitHub CI; no cargo run.
- Still required: Windows compile/synthetic tests, export all eight identified
  fixtures, confirm getters and compare source mass properties and faces.

## Shared changes

Mirror these additive files/changes into the Fusion repository:
- crates/solidcraft-emit/tests/golden.rs
- tests/models/extrude_disconnected.json
- tests/models/extrude_to_body_face.json
- tests/golden/extrude_disconnected.solidcraft.json
- tests/golden/extrude_to_body_face.solidcraft.json

No production shared emitter or schema change was necessary.
