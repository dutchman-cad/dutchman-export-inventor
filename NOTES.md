# Extrude taper

Cause: ReadExtrude rejected every finite nonzero taper before building the
neutral feature, then always wrote taper_deg=0. This skipped E01f's -5 degree
Extrusion1 even though the existing emitter supports signed taper and taper2.

Members used (verified against the private Inventor 2016 member inventory):
ExtrudeFeature.TaperAngle and TaperAngleTwo return Parameter; Parameter.Value
is radians. IsTwoDirectional, ExtentType, ExtentTwoType, Extent, ExtentTwo,
and DistanceExtent.Direction/Distance establish which distance owns each angle.
ExtrudeDefinition also exposes TaperAngle/TaperAngleTwo, but those Object-valued
inputs are unnecessary: the feature Parameters provide evaluated values.
No private inventory content has been copied into the repository.

Export converts radians to degrees without negating or taking absolute values.
For two distance sides, the angles are reordered with the distances when the
first Inventor side is negative in the exported sketch frame. Explicit zero on
the other side is retained, preventing inheritance of the first angle. Single
side and symmetric features retain their existing extent direction semantics.
Nonfinite angles still fail with the source side named.

The existing emitter expresses these as taper_deg -> taper and taper2_deg ->
taper2. No emitter capability is missing for these distance tapers. Shared
crates/solidcraft-emit, model-schema, tests/golden and tests/models are unchanged.

Expected flips: the brief's seven-row E01f taper cohort should lose this refusal;
the supplied full4 summary individually identifies only E01f with this exact
reason. E01f should export Extrusion1 with taper_deg=-5. A mass-property pass is
an expectation, not a measured result: Inventor replay must verify sign/corner
geometry and any subsequent warnings before declaring the cohort passing.

Tests added to the C# runner: signed/zero angles, all single-side directions,
two-side direction and normal flips, distinct angles and explicit second zero,
and NaN/infinity on either source side. git diff --check passes. No cargo run.
This machine has no dotnet, mono or mcs executable, so the C# runner and the XPS
Inventor build were not run. Remaining: Windows XPS build, C# tests, E01f and
seven-row cohort export/rebuild mass-property comparison through CI/buildq.
