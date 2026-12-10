# Flange investigation (incomplete)

This change improves refusal diagnostics only. It does **not** implement flange
extraction or emission and does not meet the flange-support acceptance criteria.
The shared SolidCraft emitter is unchanged.

## Evidence and blocker

The supplied r6 neutral models contain 27 FlangeFeature and four
ContourFlangeFeature entries, all `kind: unsupported`. Their definitions have
already been discarded: no selected edges, extent, height reference, angle,
bend position, direction, relief, or contour path is available in those entries.
Final body metrics cannot uniquely recover those values. The logs do not supply
flange definitions either. Private fixture contents and measurements are not
copied into this change.

The installed 0.60.1 command schemas were inspected. `sheet.flange` supports edge
and contour modes; `sheet.path_flange` supports attached line paths. Edge mode
requires point selections and height, with explicit height reference, position,
angle, radius, direction and relief choices. Contour mode requires sketch curves
and distance; relief overrides are refused there. This establishes target
capabilities, but does not establish the source definitions or their exact
Inventor 2016 enum semantics.

No Inventor runtime or C# compiler is available here. An Inventor-side definition
capture (including resolved style relief and per-edge overrides), plus verified
2016 property/enum semantics, is needed to implement and validate the mapping.
No target option is claimed to be unsupported solely because that evidence is
missing. No guessed defaults or inferred dimensions are emitted.

## Per-part status

“Named refusal” below describes the changed diagnostic on a future export.
The saved fixture files remain unchanged. Evaluation is blocked by the missing
source definition, including the two requested hand-written script comparisons;
no successful geometry evaluation or metric match is claimed.

| Part | Feature | Before | After | Evaluation evidence |
| --- | --- | --- | --- | --- |
| S02a | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S02b | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S02c | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S02d | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S02h | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S02i | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S03a | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S03b | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S03c | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S03d | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S03f | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S04a | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S04b | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S04c | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S04d | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S04e | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S04f | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S04g | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S05a | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S06a | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S06b | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S06c | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S06d | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S08a | ContourFlangeFeature | Broad contour refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S08b | ContourFlangeFeature | Broad contour refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S09a | ContourFlangeFeature | Broad contour refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S09b | ContourFlangeFeature | Broad contour refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S11a | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S11b | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S12a | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |
| S14a | FlangeFeature | Generic refusal | Named refusal; still unsupported | Source definition absent; not evaluated |

## Checks

- Fixture inventory: confirmed 27 edge and four contour flange refusals.
- Command schemas: inspected installed 0.60.1 flange commands.
- `git diff --check`: passed.
- Added synthetic C# assertions for named options and unsupported/source-type
  preservation. Not run: no C# compiler on this machine.
- Rust emitter and golden files: unchanged; no Rust tests run.
- Still required: actual Extractor/ModelBuilder mapping, C# execution, emitter
  support and goldens if needed, and two exact script/body metric comparisons.
