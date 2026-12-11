# Inventor edge flange

## Done

Removed the unconditional refusal after a successful edge-flange read. Replaced the
DistanceExtent cast (which fails in R12) with late-bound height parameter access.
Added ordered, null-aware fallback reads for height, angle, radius, direction,
height datum, bend position, relief and attachment edges. Missing required fields
refuse with every attempted property spelling. Existing closed enum mappings and
cm/radian conversion feed the existing sheet_flange kind and sheet.flange command.
No new schema kind or emitter behavior was needed.

Synthetic C# tests cover unavailable and null properties, ordered fallback success,
and exhaustive missing-selection diagnostics. Added a reverse, 60-degree, 15 mm
flange model, golden, and Rust golden comparison test.

## Refused by name / limits

Only straight, single-edge flanges with explicit recognized direction, height
datum, position and tear relief can emit. Non-null EdgeSet overrides, unreadable
EdgeSet, multiple edges needing corner handling, curved edges, unknown enums,
missing properties, non-tear relief and contour flanges remain refused. Missing
width/relief settings never imply defaults. No fixture flip is claimed.

Evidence: R12 reasons show HeightExtent=read, Edges=null, BendRadius=read, and
unavailable BendOptions/EdgeSet/CornerOptions probes. Earlier sheetmetal NOTES
confirm the cast failure. The 2016 fixture builder uses CreateFlangeDefinition
(edges, angle, height), BendRadius, CornerOptions.CornerReliefShape and MiterGap;
it does not demonstrate getter names. New fallback spellings are candidates,
not API claims. The pending XPS property dump must confirm getters and enum types.
The CLI commands sheet.flange output confirms edges, height, angle, radius,
height_from, position, flip and bend_relief_shape parameters.

## Fixture expectations

All 27 remain pending Inventor verification (expected flips cannot be asserted):
S02a, S02b, S02c, S02d, S02h, S02i; S03a, S03b, S03c, S03d, S03f;
S04a, S04b, S04c, S04d, S04e, S04f, S04g; S05a;
S06a, S06b, S06c, S06d; S11a, S11b; S12a; S14a.
Complete source mass/face matching is blocked on Inventor getter evidence and a
Windows rerun; this host has neither Inventor nor a .NET compiler.

## Validation

- git diff --check passed.
- SolidCraft CLI 0.60.2 eval --quiet: existing sheet_flange and new
  sheet_flange_reverse goldens both passed, exit 0. Logs in .lane/.
- C# synthetic tests written, inspected, not executed (no .NET).
- Rust golden comparison awaits GitHub CI; no cargo run here.
- Still required: Windows build/tests, property-dump confirmation, source export
  rerun and scorer mass/face comparisons for all 27 fixtures.

## Shared changes

Mirror these additive shared files into the Fusion repository:
- crates/solidcraft-emit/tests/golden.rs
- tests/models/sheet_flange_reverse.json
- tests/golden/sheet_flange_reverse.solidcraft.json

No schema or production emitter change.
