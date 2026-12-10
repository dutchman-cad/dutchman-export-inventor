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
| P07a | RectangularPatternFeature refused | Handwritten stand-in: CLI run/eval exit 0; 1 body, volume 11623.008881569222 mm3, area 6026.194671058467 mm2; agrees with saved model within 1e-9 |
| P07b | RectangularPatternFeature refused | Handwritten stand-in: CLI run/eval exit 0; 1 body, volume 11497.345175425631 mm3, area 6101.592894744623 mm2; agrees with saved model within 1e-9 |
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
- Round 2: all 14 `tests/golden/*.solidcraft.json` evaluated directly from
  `tests/golden` with SolidCraft 0.60.1; every process exited 0.
- Both pattern models now start with a sketch and new-body extrude named Seed,
  with body_name Seed. Goldens were reconstructed from the box seed commands
  following emit_sketch/emit_extrude and the unchanged pattern pass-through.
  No shared emitter change was needed. Rust emit(model) equality tests remain
  for CI; cargo was not run on this machine.
- P07a/P07b handwritten scripts and run/eval output are private under `.lane/`.
  Both `run <script> --results` and `eval <script>` ran directly and exited 0.
  The scripts use the saved 60 x 40 x 5 plate and diameter-4 seed hole at
  (5,5,5), then assumed 10 mm X/Y spacing with counts 3 x 2 and 4 x 2.
  Logs/warnings contain no original pattern parameters; these are permitted
  synthetic stand-ins, not recovered Inventor definitions. Their measured body
  counts, volumes and areas match the saved models (absolute errors < 1e-9).
  Live Inventor extraction and original placement verification remain pending.
