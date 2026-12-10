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
