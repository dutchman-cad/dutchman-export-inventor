# Inventor fillet variants

## Variable radius

Done: endpoint-variable serialization onto the existing shared fillet kind, with
explicit start orientation, positive finite radii and cm-to-mm conversion. The
reader tries StartRadius/RadiusOne/Radius1, EndRadius/RadiusTwo/Radius2,
StartVertex/StartPoint, IntermediateRadii/IntermediatePoints/RadiusPoints, and
RadiusInterpolation/InterpolationType/RadiusLaw. It requires an explicitly linear
law, no intermediate stations, and exactly one selected edge. Other laws, mixed
sets and ambiguous multi-edge orientation refuse by name. No implicit radius-law
or orientation defaults are supplied.

P04d and P04e are candidates for improvement, not confirmed flips: the 2016 XPS
property dump must establish the actual member names and law. R12 only proves
that these were nonconstant edge sets; earlier branch notes explicitly lacked
verified interpolation/orientation evidence. Spline/station variants remain
refused rather than approximated.

## Setback

Done: uniform per-vertex setbacks onto shared setbacks, preserving selected edge
sets. Unequal per-edge distances and mixed variable/setback definitions refuse.
Collection fallback names are SetbackVertices/SetbackVertexSets/SetbackSets,
then SetbackVertexCount/SetbackCount with SetbackVertexItem/SetbackItem.
Entries require Vertex/Point and SetbackDistances/Distances. Missing metadata
(including whether setbacks are absent) refuses with all attempted names instead
of silently losing corners. This may expose a new named refusal on constant
fillets until the pending 2016 property probe confirms those members.

No fixture flip claimed for setback without the pending property dump and scorer.

## Face and all-round/all-fillet selections

Done: explicit input-edge collection dispatch (Edges/InputEdges/EdgeCollection)
for edge fillet sets; no generated-face boundary expansion or all-body edge guess.
Face/full-round definitions remain refused by FilletType because there is no
verified exact edge-list mapping. All-edge selections work only when Inventor
returns the full explicit selected edge collection as a constant-radius edge set.
Other representations refuse with attempted property names. P04a-c, X14a/b and
X15b need rerun; no new source-match claim is made for them.

## Validation

- Added synthetic C# tests for endpoint orientation, units, law/station refusal,
  invalid radius, fallback diagnostics and uniform/unequal setbacks.
- Added Inventor variable/setback models and goldens to the existing Rust golden
  test. Both scripts evaluated successfully with released SolidCraft CLI 0.60.2:
  variable 7 faces, volume 11979.97462370818 mm3; setback 15 faces, volume
  11982.798804967992 mm3. No feature errors or warnings.
- C# compilation/tests and Rust emitter golden comparisons await GitHub CI;
  no .NET runtime here, no cargo permitted here. No buildq job queued.
- Inventor API member validation and source mass/face matching await XPS/scorer.

## Shared changes

Existing schema/emitter kinds reused; no schema implementation changes.
Mirror every file below byte-for-byte to Fusion:

- crates/solidcraft-emit/tests/golden.rs
- tests/models/inventor_fillet_variable.json
- tests/models/inventor_fillet_setback.json
- tests/golden/inventor_fillet_variable.solidcraft.json
- tests/golden/inventor_fillet_setback.solidcraft.json
