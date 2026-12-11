# Inventor extrusion options

## Round 12 evidence (grouped before changes)

12 solid extrusion failures, plus one surface extrusion:
- X01a, X01b, X02c, X03b, X03c: disconnected regions kept as one source body; unrelated, still refused by name.
- X09a: ellipse/spline profile; unrelated, still refused by name.
- X11a, X11b, E01d: kToExtent only accepted body faces.
- E01c: second distance direction repeats first, causing opposite-direction validation failure.
- E01e: FromEntity/ToEntity unavailable, ExtendFromFace/ExtendToFace readable.
- E01f: nonzero taper sign and corner mapping unverified.
- E03e: open surface profile; unrelated, still refused by name.

## Construct status

- DONE: asymmetric two-distance extent. Inventor's SetDistanceExtentTwo has no direction argument. Derive the second side opposite the first rather than using ExtentTwo.Direction; preserve signed sketch-normal handling and swap distances when needed. Candidate flip: E01c.
- DONE for parallel work planes: To extent becomes an exact signed distance; From/To becomes signed distance plus start_offset. Existing body-face To mapping retained. Candidate flips: X11a, X11b, E01d, E01e, conditional on API aliases and parallel source planes. No source scoring has run; no confirmed flips claimed.
- DONE for parallel work-plane starts: distance-from-face extent reader uses distance, direction and signed start offset. No round 12 fixture identified for this subtype. Dispatch names remain provisional pending the XPS property dump.
- REFUSED by name: finite or curved start faces, slanted work planes and two-directional From/To or distance-from-face. Flattening them would change geometry or discard face boundaries. Exact start-surface mapping remains blocked on source property/option evidence.
- REFUSED by name: nonzero taper, including second-side taper. SolidCraft documents positive as outward; the available private fixture builder assigns Inventor angles but does not prove its geometric sign/corner convention. Source mass/face evidence is still needed before enabling this mapping. Full brief acceptance is therefore not achieved.

## API evidence and fallback

Read earlier NOTES from origin/exp-inv-sheetmetal, origin/exp-inv-feat-a, origin/exp-inv-feat-b and origin/exp-inv-shared-kinds. Inspected private DE-06/DE-13 probe code; those probes do not establish extrusion option geometry.
Private inv2016/build_inventor.vb lines 1102–1123 show SetToExtent accepting planes, SetFromToExtent with planes and two extension flags, and directionless SetDistanceExtentTwo. No private recipes or probe data are included here.
Target fallback: ToEntity, ToFace, ToPlane, Entity. From fallback: FromEntity, FromFace, FromPlane. Distance-from-face fallback: FromFace, FromEntity, FromPlane, Face. Every failed chain names every attempted member. Null values count as failed reads. Parallel infinite planes do not need extension flags; finite face starts remain refused.

## Validation

- Four new models passed JSON Schema validation.
- All four new goldens evaluated successfully with released solidcraft-cli 0.60.2; checked analytic volume, area, six planar faces and Z bounds.
- Synthetic C# tests added for opposite second side, flipped normal, signed plane span, fallback ordering and exhausted-chain diagnostic.
- Rust golden comparison test added for all four models.
- git diff --check passed.
- C# cannot compile here (no .NET); C# tests, Rust golden comparisons and Inventor fixture mass/face scoring remain to run on CI/Windows. No cargo/buildq jobs started.

## Shared changes

Only additive schema/test changes; existing emitter already supports distance, distance2 and start_offset. Mirror every file below into Fusion:

- crates/solidcraft-emit/tests/golden.rs
- model-schema/model.schema.json
- tests/models/inventor_distance_from_plane.json
- tests/models/inventor_from_to.json
- tests/models/inventor_to_plane.json
- tests/models/inventor_two_sides.json
- tests/golden/inventor_distance_from_plane.solidcraft.json
- tests/golden/inventor_from_to.solidcraft.json
- tests/golden/inventor_to_plane.solidcraft.json
- tests/golden/inventor_two_sides.solidcraft.json
