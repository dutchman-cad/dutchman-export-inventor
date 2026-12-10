# Coil, sweep and selected-profile revolve

Implementation is written; acceptance is **not yet verified**. The private r6
models were inspected locally; no fixture contents are included here. They have
unsupported timeline items and body summaries, but no source sketches for these
features. Consequently a successful re-export on Inventor is needed to establish
per-part results, not merely a rerun of those neutral models.

The shared emitter changes are limited to two new feature branches and a common
helper; existing Fusion extrusion and revolve emission is unchanged. Synthetic
coil and sweep model/script goldens cover the new command forms.

## Exactness boundaries

Coils carry profile, sketch-line axis, pitch, revolutions, handedness and axis
direction. Height is read and checked against pitch times revolutions. Nonzero
taper, flat/transition ends, holes and flipped sketch normals refuse. Missing COM
properties fail closed with the feature name. Definition property names and their
direction conventions still require validation against the installed Inventor
interop on Windows; there is no C# compiler on this lane machine.

Sweeps carry ordered planar sketch curves and perpendicular/parallel orientation.
Guide rails, twist, taper, unknown orientation and paths across multiple sketches
refuse. Non-planar paths explicitly refuse because fitted 3D splines are inexact.

Revolves may read a partial sketch only while validating their selected profile.
Every selected boundary and the axis must still resolve to an exact supported
entity. Other features cannot reuse that partial sketch without validation.
Unsupported ellipse/spline boundaries still refuse. Negative-direction revolves
remain refused pending an established direction mapping.

## Per-part status

“After” below describes the implemented reader, not an observed new Inventor run.
All evaluation comparisons remain pending.

| Part | Before | After / remaining verification | Eval evidence |
| --- | --- | --- | --- |
| X10a | CoilFeature untranslated | Guarded sketch coil; confirm COM reads and hand | Candidate hand script queued |
| X10b | CoilFeature untranslated | Guarded sketch coil; confirm reversed axis | Candidate hand script queued |
| X10c | CoilFeature untranslated | Guarded sketch coil; confirm handedness | Not run |
| X10d | CoilFeature untranslated | Guarded sketch coil; check pitch/height consistency | Not run |
| X10e | CoilFeature untranslated | Guarded sketch coil; check pitch/turns consistency | Not run |
| X10f | CoilFeature untranslated | Guarded sketch coil; verify end conditions | Not run |
| X10g | CoilFeature untranslated | Guarded sketch coil; verify oblique axis placement | Not run |
| P10a | SweepFeature untranslated | Planar exact curve path reader | Not run |
| P10b | SweepFeature untranslated | Planar reader; verify orientation | Not run |
| P14a | SweepFeature untranslated | Non-planar path refused by name | Not run |
| P14b | SweepFeature untranslated | Non-planar path refused by name | Not run |
| P02a | Partial sketch refused | Selected-profile validation | Not run |
| P02b | Partial sketch refused | Selected-profile validation; positive extent required | Not run |
| X13a | Partial sketch refused | Selected-profile validation; positive extent required | Not run |
| X13b | Partial sketch refused | Selected-profile validation; negative extent still refused | Not run |

## Checks

- `cargo fmt --all`: passed.
- `git diff --check`: passed.
- Targeted Rust coil golden test through buildq: refused by buildq's public-code
  CI policy; must run in draft GitHub CI. Sweep golden also awaits CI.
- Synthetic C# tests added for unit conversion, handedness, taper refusal and
  ordered sweep path; compilation/execution pending Windows CI.
- Two hand-written candidate coil scripts and a CLI evaluation driver are private
  under `.lane/`. Their dimensions are hypotheses consistent with body summaries,
  not recovered source geometry. buildq job `1796930293.005647-6f6fca1f` queued
  behind five Dutchman jobs. No body-count/volume/area comparison result yet.

Acceptance still blocked on fresh Inventor extraction and the two CLI evaluations.
Do not claim the 15 parts export exactly from this implementation alone.

## Round 2: evaluated script corrections

The shared emitter change is minimal: omit `end_cut` for sketch-profile coils.
SolidCraft 0.60.1's complete `solid.coil` schema explicitly refuses `end_cut`,
`diameter`, `section`, `section_position`, `section_size`, `start_angle` and
`height_measure` with `sketch`; none is emitted. The sketch supplies the section,
radius, start phase and section/end planes. Inventor's sketch-line axis maps to
`axis`, pitch and revolutions to `pitch` and `revolutions`, handedness to
`clockwise`, axis direction to `reversed`, and operation to `operation`. Height
is checked against pitch times revolutions by the reader. Nonzero taper and
flat/transition ends remain refused by name rather than approximated. There is
no built-in section emission branch needing an `end_cut` parameter.

The synthetic sweep previously put its profile in its path plane and generated
no volume. Its profile is now a centered 10 × 20 mm rectangle on XZ and its
separate XY sketch contains a 20 mm path through the profile center at the start.
The resulting prism has volume 4000 mm³ and area 1600 mm², matching the corrected
model summary. The coil's copied revolve summary was also corrected to the
measured synthetic coil (volume 21991.148575128555 mm³, area
5759.227038639955 mm²). These synthetic measurements are not private-part
re-export evidence; the per-part Inventor limitations above still apply.

Every checked-in golden was evaluated directly with the specified SolidCraft
0.60.1 binary, from `tests/golden`, using `solidcraft-cli eval <file>`. All 14
returned exit 0 with no timeline errors. Logs and the repeatable evaluation
driver are in `.lane/`.

| Golden | Bodies | Total volume (mm³) |
| --- | ---: | ---: |
| box | 1 | 12000 |
| box_counterbore | 1 | 11516.1947313472 |
| box_fillet | 1 | 11785.3981633974 |
| box_hole | 1 | 11717.2566611769 |
| chamfer | 1 | 11980 |
| coil | 1 | 21991.1485751286 |
| construction_plane | 1 | 12000 |
| crossed_rectangle | 1 | 12000 |
| move | 1 | 12000 |
| remove | 0 | -0 |
| revolve | 1 | 12566.3706143592 |
| revolve_two_sides | 1 | 4712.38898038469 |
| sheet_face | 1 | 2400 |
| sweep | 1 | 4000 |

`cargo fmt --all -- --check` and `git diff --check` passed. Rust golden
emission tests remain for GitHub CI; no cargo build/test was run on fleet.
The updated coil and sweep golden comparisons cover the corrected emission and
fixture placement. No C# changes were needed in this round; existing synthetic
C# tests still require Windows CI.
