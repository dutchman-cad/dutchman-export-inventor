# Coil and Split late-binding names

## Coil — done: fallback reads; source match pending

The invexp-full2 summary identifies TaperAngle=unavailable for all ten
Coil fixtures, while Profile, AxisEntity, Extent and the other feature-level
inputs are readable. Keep those existing feature-level reads. Taper now tries
Taper, TaperAngle, Extent.Taper and Extent.TaperAngle, each also through
Definition. Missing values refuse with every attempted path; zero is never
assumed. The alternative spellings are plausible fallbacks, not confirmed 2016
getter evidence. DE-06/DE-13 output files were not located in the inspected
fixture directories; no successful live getter resolution is claimed.

Expected candidates to lose the missing-taper refusal: P23a, P23b, P23c,
X10a, X10b, X10c, X10d, X10e, X10f, X10g. Actual flips require a Windows rerun.
Existing exactness guards still refuse taper, flat ends, noncircular sections,
and unsupported axis/start frames by name; not all ten are expected to match
until their geometry passes those guards.

## Split — done: fallback reads; source match pending

The five full2 failures are generic DISP_E_UNKNOWNNAME, without the failing
member name. Replace all three direct reads with named compatibility reads:
- Tool: SplitTool, SplitToolEntity, SplittingTool.
- Input body: SurfaceBody, InputBody, Body.
- Mode: SplitBody, IsSplitBody, SplitType.

Every spelling also tries Definition. These are plausible chains pending 2016
getter confirmation. No absent input is defaulted. Boolean false is preserved;
recognized symbolic body modes retain both sides. Numeric/unknown modes and
trim modes refuse explicitly rather than treating any nonzero enum as true.
Face splits and non-work-plane tools still refuse by name. The current schema
cannot preserve trim-side semantics, so trim fixtures remain refused.

Candidates for rerun: E03a, E03b, E03c, P30a, P30c. No mass/face flip is asserted
before Inventor getter confirmation and scorer comparison.

## Tests and checks

- Synthetic C# tests added for taper aliases, Definition fallback, exhaustive
  missing-taper names, Split tool/body aliases, false mode preservation,
  symbolic body mode, unknown numeric and trim refusal, missing-tool names.
- C# compilation/execution pending Windows/.NET CI; no dotnet installed here.
- git diff --check passed.
- Released SolidCraft CLI 0.60.2 eval --quiet passed (exit 0) for existing
  coil_native_inventor, split and split_names goldens. Logs: .lane/eval-*.log.
- No new construct/schema/emitter behavior: existing models and goldens cover
  unchanged output shapes. No cargo or full suite run.
- Still required: Windows add-in build and synthetic tests, live 2016 property
  resolution, re-export all 15 fixtures and compare source mass and faces.

## Shared changes

None. No files in crates/solidcraft-emit, model-schema, tests/golden or
 tests/models changed.
