# Inventor sweep and revolve options

## Done

Sweep: replace Definition-only dispatch with ordered feature/Definition fallback
reads for Profile, Path, SweepType, Orientation/ProfileOrientation, TwistAngle,
TaperAngle and Operation. Missing or null members report every spelling tried.
Existing ordered planar paths and perpendicular/parallel orientation feed the
shared sweep kind without changing its command contract.

Revolve: retain full sweeps; map positive angular, symmetric angular and positive
first/negative second angular extents to the existing revolve kind, angle2_deg
and symmetric fields. Read IsTwoDirectional explicitly rather than discarding
ExtentTwo; fallback Extent2 is tried if ExtentTwo is unavailable. Validate finite
angles and total span. Add Inventor 120/30-degree model and golden.

Synthetic C# tests exercise fallback diagnostics, feature precedence, definition
access, named rail/twist/taper refusals, nonfinite values, symmetric direction,
and second-angle validation. Rust golden comparison includes the new fixture.

## Refused by name and why

Sweep guide rail/surface modes name their SweepType: the shared emitter has no
verified exact mapping. Nonzero/nonfinite TwistAngle and TaperAngle each name
the option. Unknown orientation, nonplanar paths, multi-sketch paths and inexact
curves remain refused. No geometric approximation is introduced.

Revolve to/from face extents name ExtentType: converting limiting faces to exact
angular boundaries is not implemented. Negative first direction, unknown second
direction, symmetric plus second extent, and over-360 spans remain refused.
Missing IsTwoDirectional is refused rather than assumed false. The fallback
spellings are compatibility candidates, not newly verified Inventor 2016 API
observations. DE-06/DE-13 materials concern shell/coil, not these option members.

## Fixture expectations

R12 sweep failures: P10a, P10b, P14a, P14b. These are candidates to flip if the
feature-level fallback exposes the path-only settings; no measured flip claimed.
R12 revolve failures: P02a, P02b, X13a, X13b already fail in ReadProfile. This
change does not claim to fix those profile failures. Two-sided option handling
can be assessed only once the selected profile is readable.

## Validation

Released SolidCraft CLI 0.60.2: new revolve_inventor_two_sides golden evaluated
successfully. Existing sweep_inventor golden evaluated successfully.
No cargo or .NET compilation run here. CI must compile the C# projects and Rust
emitter/golden tests. Inventor must validate API members and compare fixtures'
mass properties and face counts against source. No buildq job submitted.

## Shared changes

- crates/solidcraft-emit/tests/golden.rs
- tests/models/revolve_inventor_two_sides.json
- tests/golden/revolve_inventor_two_sides.solidcraft.json

No schema or production emitter changes. Mirror these files byte-for-byte to Fusion.
