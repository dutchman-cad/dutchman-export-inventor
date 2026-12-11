# Inventor loft, rib/web and emboss/engrave

## Done

LoftFeature, RibFeature and EmbossFeature now export onto the shared `loft`, `rib`/`web`
and `emboss` kinds instead of refusing unconditionally. Pure builders and the ordered
fallback reader are in `addin/core/LoftWallCompatibility.cs`; the Inventor readers are
`ReadLoft`, `ReadRib` and `ReadEmboss` in `addin/inventor/Extractor.cs`.

- **Loft**: 2-50 profile sections (selected profile regions per section), guide rails
  (planar-sketch curves), center line, operation. Inputs evidenced in R12 (P11a/P11b):
  `Definition.Sections`, `Definition.LoftRails`, `Definition.Closed`, `Definition.Operation`
  (all read). Others (`Type`, `IsSolid`, section `Condition`, `CenterLine`) are optional
  probes with fallback spellings.
- **Rib / web**: one open sketch path, thickness, thickness direction (positive / negative /
  symmetric), extent (distance -> `depth_mm`, to-next -> none), parallel/normal to the sketch
  plane (parallel = `in_plane`, normal = `normal`), extend-profile, web flag.
- **Emboss / engrave**: closed profile regions (one loop each), depth, planar target face
  (`PointOnFace`), mode from `EmbossType` name.

## Refused by name (every spelling tried is in the reason)

Closed-loop loft (the loft kind has no closed flag); area loft; surface loft; point, face or
edge sections; any non-free section end condition (tangent/smooth/direction/weight); rails
together with a center line; rails/center line on non-planar sketches or made of model edges;
rib extent other than distance/to-next; rib or web whose `IsWeb`, thickness, direction or
extent cannot be read (never defaulted); emboss that is wrapped, on a non-planar face, both
emboss+engrave, with islands in a region, or with text/spline profile curves. Failures append
the existing `FeatureReadRefusal` audit of source properties.

## Assumptions to confirm on Windows (no Inventor here)

- 2016 getter spellings for rib and emboss are not evidenced in any probe output; chains are
  candidates only: rib `Thickness|RibThickness`, `ThicknessDirection`, `ExtentType`/`Extent.Distance`,
  `ParallelToSketchPlane|IsParallelToSketchPlane|ParallelToSketch`, `ExtendProfile|ExtendProfileToBody|Extend`,
  `IsWeb|Web|IsWebFeature`; emboss `EmbossType|Type`, `Depth|EmbossDepth`, `Face|FromFace|EmbossFace`,
  `WrapFace|Wrap|IsWrapped`. Each is also tried under `Definition.`.
- Parallel-to-sketch-plane -> `in_plane` is by geometry reasoning, not verified.
- Loft section/rail geometry is only checked on a mass compare of P11a/P11b.

## Fixture expectations

Expected to flip: P11a, P11b (loft, R12 "Loft1: mass properties differ"), provided the
sections are plain profiles with free conditions and no rails. No rib/emboss fixture is in the
published grid; none claimed. All pending Windows rerun and scorer compare.

## Validation

- `cargo fmt --all` ran clean (after removing two stray `}` in `golden.rs`, below).
- SolidCraft CLI 0.60.2 `eval --quiet` of every golden: all pass, including the new one.
- C# synthetic tests (`LoftWallTests`) written and inspected, not run (no .NET).
- Rust golden test awaits CI (no cargo here).

## Shared changes

Mirror into the Fusion repo:
- `crates/solidcraft-emit/tests/golden.rs` (new `inventor_rib_normal_symmetric_matches_golden`;
  also removes two unmatched `}` that left the file unparsable)
- `tests/models/inventor_rib_normal_symmetric.json`
- `tests/golden/inventor_rib_normal_symmetric.solidcraft.json`

No schema or emitter change.
