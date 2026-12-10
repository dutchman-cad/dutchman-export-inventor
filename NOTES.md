# Inventor patterns

Extraction now reads rectangular and circular definitions, parent feature/body names,
straight edge/work-axis directions, natural direction flags, counts and distances.
Distances are converted from cm to mm; circular angles from radians to degrees.
Rectangular extent mode is preserved. Circular step angles are converted to the
endpoint span, with full turns handled without a duplicate endpoint.

Only identical compute is accepted. Curved paths, other spacing/compute options,
mixed parent types and suppressed occurrences are explicitly refused by name.
Skipped occurrences are read but refused because Inventor placement ordering has
not been verified against SolidCraft. Missing COM properties fail the feature.

The shared emitter change is minimal: two dispatch cases forward normalized
parameters to the corresponding SolidCraft commands. Synthetic public goldens
exercise rectangular extent and circular body patterns. No private geometry is
included in these tests.

## Per-part status

| Part | Before | After / evaluation evidence |
|---|---|---|
| P07a | RectangularPatternFeature refused | New extraction path; handwritten 3 by 2 hole script queued; expected 1 body, volume 11623.008881569 mm3, area 6026.194671058 mm2 |
| P07b | RectangularPatternFeature refused | New extraction path; handwritten 4 by 2 hole script queued; expected 1 body, volume 11497.345175426 mm3, area 6101.592894745 mm2 |
| S13b | RectangularPatternFeature refused | New extraction path; live extraction and geometry comparison pending |
| S13c | RectangularPatternFeature refused | New extraction path; live extraction and geometry comparison pending |
| S13d | RectangularPatternFeature refused | New extraction path; live extraction and geometry comparison pending |
| X12a | RectangularPatternFeature refused | New extraction path; live extraction and geometry comparison pending |
| X12b | RectangularPatternFeature refused | New extraction path; live extraction and geometry comparison pending |
| X12c | RectangularPatternFeature refused | New extraction path; live extraction and geometry comparison pending |
| P08a | CircularPatternFeature refused | New extraction path; live extraction and geometry comparison pending |
| P08b | CircularPatternFeature refused | New extraction path; live extraction and geometry comparison pending |

The saved neutral models contain no pattern definitions, so these files cannot
prove COM property names, compute options or placement semantics. An Inventor
rerun is required. The handwritten scripts reconstruct plausible placements;
they do not establish the original pattern settings.

## Checks

- SolidCraft 0.60.1 command schemas inspected for both pattern commands.
- cargo fmt --all and git diff --check passed.
- C# synthetic tests added; not run (no compiler available).
- Rust golden tests added; execution pending CI/buildq.
- Two handwritten private scripts are in ignored .lane/. Their SolidCraft runs
  were submitted as one buildq light work job, 1796930245.049067-ff4bcb9f,
  and were still queued at handoff. Body count, volume and area comparisons
  remain pending. No successful geometry evaluation is claimed.
