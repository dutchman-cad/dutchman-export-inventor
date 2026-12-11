# Inventor pattern and mirror slice

## Construct status

- Done: one-direction rectangular and circular suppressed placements emit shared
  `parameters.skip` (one-based, seed is instance 1). Collection cardinality must
  match either seed-inclusive or copy-only representation. Seed suppression and
  inconsistent cardinalities refuse by `pattern_skipped_instances`. Unsuppressed
  grids retain existing behavior. Two-direction suppressed grids remain refused
  by name: ordering has no verified Inventor 2016 mapping. No guessed grid index.
- Done: offset work-plane body mirrors emit explicit millimetre origin and unit
  normal through the existing shared `mirror` kind. Principal and oblique planes
  use the same exact reflection representation. Non-work-plane selections refuse
  by `Mirror_plane`; mixed selections and empty parents retain named refusals.
- Blocked: joined FEATURE mirrors. The installed 0.60.2 reference advertises
  `combine:true`, but a direct evaluation of an overlapping feature mirror about
  x=5 mm produced two closed 12000 mm3 bodies, total 24000 mm3, instead of their
  union. No warning or feature error was reported. Export retains `Mirror_features`
  refusal with this concrete reason; enabling it would silently mismatch source.
  A kernel fix or verified feature-tool replay/boolean mapping is needed.

## Evidence and fixture expectations

Read private R12 reasons and earlier exp-inv-feat-b / exp-inv-shared-kinds notes.
Existing Definition/member then Feature/member fallback records both names and
errors on failure, including PatternElements. No private recipes copied here.
The pending XPS dump must confirm element collection ordering/cardinality on 2016.

P07a, P07b, P08a, P08b, X12a, X12b, X12c, S13b, S13c, S13d are pattern rerun
candidates; only single-direction suppressed cases gain coverage in this slice.
No fixture flip is claimed before Inventor export and source scoring. P09a/P09b
remain blocked when their parents are features; offset body cases gain coverage.
The complete owner goal is not achieved by this slice.

## Validation

- SolidCraft 0.60.2 eval passed all three new goldens with no timeline errors:
  rectangular suppressed: one body, 18000 mm3; circular suppressed: three bodies,
  36000 mm3; offset body mirror: two bodies, 24000 mm3, reflected x bounds -30..10.
- Synthetic C# tests added for both collection cardinalities, skipped grid refusal,
  inconsistent counts, offset unit conversion and normal normalization.
- C# compilation/tests pending Windows/CI (no .NET here). Rust golden comparisons
  pending CI; no cargo or buildq jobs run. Inventor re-export and source mass/face
  comparison remain required. git diff --check passed.

## Shared changes

Lead must mirror these additive files byte-for-byte to Fusion:

- crates/solidcraft-emit/tests/golden.rs
- tests/models/rectangular_pattern_suppressed.json
- tests/models/circular_pattern_suppressed.json
- tests/models/mirror_bodies_offset.json
- tests/golden/rectangular_pattern_suppressed.solidcraft.json
- tests/golden/circular_pattern_suppressed.solidcraft.json
- tests/golden/mirror_bodies_offset.solidcraft.json

No schema or emitter changes: existing open pattern parameters and mirror plane
values already express these constructs.
