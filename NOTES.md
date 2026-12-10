# Flange implementation status

Partial implementation; the full acceptance criteria are not met.

The extractor now dispatches FlangeFeature and ContourFlangeFeature through a
late-bound definition reader instead of refusing before accessing the definition.
It reads distance extents, radius, edge-flange angle, bend position, height datum,
relief and selected straight-edge points. Non-distance extents, curved edges,
symmetric direction, non-tear relief dimensions, and unreadable properties fail
with named diagnostics. Units and closed option maps live in ModelBuilder.

The shared emitter change is limited to guarded sheet_flange emission and retaining
Inventor source_type in unsupported diagnostics. A model/golden pair and an
unknown-override refusal test cover its new entry point. C# synthetic assertions
cover conversion, enum mapping and invalid input.

## Outstanding correctness work

No Inventor API runtime/reference assembly or C# compiler was available for
verification. The late-bound BendOptions, ReliefShape, HeightDatum and EdgeSet
property names and enum types must be checked on Windows. The reader refuses
missing properties; this may still refuse every real edge flange. Bend-position,
height-datum and direction semantics require geometric validation before claiming
exact support. EdgeSet overrides are deliberately refused, but the API access
itself is unverified. Corner/junction overrides remain unimplemented.

Contour definitions read their profile but remain explicitly refused because
attachment edges and material side are not translated. No contour command is
emitted. This is an implementation gap, not a demonstrated SolidCraft limitation.
The saved fixtures lack definitions because the prior extractor refused them;
that is not a blocker to extraction work and is not claimed as one here.

## Per-part status

No private fixture geometry or measurements are published. All parts require a
new Windows export; no body-count, volume or area match is claimed.

| Part | Feature | Before | After | Evaluation evidence |
| --- | --- | --- | --- | --- |
| S02a | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S02b | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S02c | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S02d | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S02h | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S02i | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S03a | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S03b | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S03c | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S03d | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S03f | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S04a | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S04b | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S04c | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S04d | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S04e | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S04f | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S04g | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S05a | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S06a | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S06b | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S06c | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S06d | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S08a | ContourFlangeFeature | Broad contour refusal | Extent/radius/profile reader; attachment refused | Not evaluated |
| S08b | ContourFlangeFeature | Broad contour refusal | Extent/radius/profile reader; attachment refused | Not evaluated |
| S09a | ContourFlangeFeature | Broad contour refusal | Extent/radius/profile reader; attachment refused | Not evaluated |
| S09b | ContourFlangeFeature | Broad contour refusal | Extent/radius/profile reader; attachment refused | Not evaluated |
| S11a | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S11b | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S12a | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |
| S14a | FlangeFeature | Generic refusal | Definition reader added; Windows validation pending | Not evaluated |

## Checks

- Installed SolidCraft 0.60.1 sheet command schemas inspected.
- cargo fmt --all: passed (formatting only).
- git diff --check: passed.
- C# synthetic tests: added, not run (no compiler).
- Rust golden/refusal tests: added, not run; GitHub CI still required.
- Two synthetic base-sheet plus edge-flange scripts (opposite flip values) were
  prepared in .lane and submitted together as buildq light job
  1796930409.486238-a7143dd8. Queued behind seven jobs at submission; no CLI
  success or metric comparison is claimed. The queued job may be dropped when
  this lane ends, so rerun .lane/evaluate.sh through buildq if needed.
- Remaining: complete contour attachment and corner/edge option mapping, validate
  Inventor API access, run C# and Rust tests, evaluate synthetic scripts and
  compare real fixture metrics after Windows re-export.
