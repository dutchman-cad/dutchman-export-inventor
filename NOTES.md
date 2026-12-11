# Inventor rectangular pattern

## Done

Accept kOptimizedCompute and kIdenticalCompute for rectangular rigid copies.
Keep circular compute behavior unchanged. Preserve existing straight edge,
sketch-line and work-axis directions, NaturalX/YDirection reversal, feature/body
parents, two directions, and one-direction suppression handling.
Map kDefault to per-copy spacing and kFitted to total extent, converting cm to mm.
Reject nonfinite counts before casting. Check each active direction's midplane flag
using evidenced X/YDirectionMidPlanePattern names, with per-member feature/Definition
fallback and alternate X/YMidPlanePattern names; missing members list every path tried.

Evidence: private inventor-rectpattern-rp/PROVENANCE.md and results.json: RP01/02
spacing and reversal, RP03 XDirectionMidPlanePattern, RP05 kFitted total distance,
RP06 path mode with unreadable XSpacing. No private geometry or probe data copied.

## Refused by name

Adjusted/unknown compute types require instance recomputation, unavailable in the
rigid-transform command. Midplane patterns need centered placements. kFitToPathLength
needs path extraction (its spacing is not readable); unknown spacing enums also refuse.
Curved direction geometry, mixed feature/body parents, and two-direction suppressed
instances retain their existing named refusals. No approximation added.

## Expected fixture changes

P07a, P07b, P18a, P25a, P25b, S13b, S13c, S13d, X12a, X12b, X12c:
expected to pass the rectangular-pattern compute gate (all 11 full2 rows name
kOptimizedCompute). Exact final score flips remain unverified until Inventor export
and mass/face scoring; later failures or the explicit restrictions above may remain.
RP01/02/04/05 are supported placements; RP03 and RP06 intentionally refuse by name.

## Validation

Synthetic C# tests cover accepted/refused compute, midplane refusal, spacing modes,
and invalid counts, alongside existing conversion/reversal/skip tests. Not compiled:
this host has no .NET. Rust golden comparison tests added; CI must run them (no cargo
on this host). Released solidcraft-cli 0.60.2 evaluated both new goldens successfully:
each has six closed boxes, total volume 72000 mm3 and 36 faces. Covers fitted extent,
reversed first axis, second-axis spacing, feature selection and body selection.
git diff --check passes. No buildq jobs started.

## Shared changes

- crates/solidcraft-emit/tests/golden.rs
- tests/models/rectangular_pattern_inventor_fitted.json
- tests/models/rectangular_pattern_inventor_bodies.json
- tests/golden/rectangular_pattern_inventor_fitted.solidcraft.json
- tests/golden/rectangular_pattern_inventor_bodies.solidcraft.json

No schema or emitter behavior changes needed: existing rectangular command fields
represent the supported placements. Mirror the listed shared files to the Fusion repo.
