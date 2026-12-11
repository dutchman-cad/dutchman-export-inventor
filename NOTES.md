# Derived/member stored final shapes

## Done

- Derived parts, derived assemblies carried in part documents, and iPart members:
  detect the member/reference collections before feature replay. Export exactly
  one stored solid as existing `base_step`, including all downstream edits in the
  stored final shape rather than replaying the factory or derived history.
- Copy the in-document BRep into a new invisible, unlinked part; STEP translation
  sees only that copy. Never request a factory, linked derived definition, or
  external referenced document. The temporary STEP is beside the output model
  and is removed together with the scratch document after translation.
- Preserve source body identity by renaming only the STEP manifold root. No
  geometric reconstruction, tessellation, bounding-box substitution or defaults.
- Synthetic core tests cover root identity/escaping, incomplete STEP and multiple
  manifold solids. Added Inventor model and golden using the existing STEP cube.

## Refused by name

- Missing stored solid, surface-only and multiple-body snapshots; absent snapshot
  output directory; unavailable copy/base-feature/STEP APIs; non-manifold STEP.
  Reports include the attempted API names.
- iAssembly members: refuse before walking occurrences. There is no certified
  assembly-level stored BRep path; walking member occurrences could read linked
  files. Ordinary assembly behavior is otherwise retained.
- Detection API failures refuse instead of replaying potentially unrelated history.

## API evidence and validation limits

The round-12 results contain no explicit derived/iPart/iAssembly rows. No verified
DE-06/DE-13 probe evidence was located in the targeted fixture file listing.
The implementation therefore uses the plausible 2016 names IsiPartMember,
ReferenceComponents.DerivedPartComponents/DerivedAssemblyComponents,
IsiAssemblyMember, SurfaceBodies, TransientBRep.Copy,
NonParametricBaseFeatures.CreateDefinition/BRepEntities/Add, and STEP SaveCopyAs;
failures report the names tried. Windows Inventor 2016 compilation and runtime
validation are still required, especially the nonparametric base definition.

## Expected fixture flips

- DE-06 / DE-13: candidate derived/member cases with one stored solid; not claimed
  as verified flips. iAssembly-only cases remain explicit named refusals.
- No round-12 fixture ID can be confidently mapped to these constructs from the
  published reason texts; no additional flips claimed.

## Checks

- SolidCraft 0.60.2 evaluated the new golden successfully: one closed solid,
  volume 1000 mm^3, area 600 mm^2, six planar faces.
- `git diff --check`: passed.
- C# tests and add-in compilation: not run (no .NET/Inventor here).
- Rust CI emission/schema checks and Windows source-vs-export scoring remain.

## Shared changes

- tests/models/inventor_derived_snapshot.json
- tests/golden/inventor_derived_snapshot.solidcraft.json

Both reuse existing base_step support and tests/golden/base-0-0.step; no schema
or emitter change. Mirror these additive files to the Fusion repository.
