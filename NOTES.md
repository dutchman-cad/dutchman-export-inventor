# Full30 first-stop groups

The saved older-head results contain 256 recipes: 207 matches, 43 errors and six mismatches. Only the 49 non-matches are grouped below. Counts and recipe ids are coverage metadata; no source names, dimensions, or measurements are reproduced. The first stop in results.json is checked against the model unsupported entries and warnings, export log, and available eval timeline. Missing eval files alone are not failures: successful validation often needs no second-look eval file.

“Already addressed” describes code on this branch, not a new measured full pass. Later failures may emerge after re-export.

| First refusal / stop | Count | Recipe ids | Branch disposition |
|---|---:|---|---|
| Multiple-edge flange corners | 7 | S03a, S03b, S03c, S03d, S03e, S03f, S05a | Already addressed for meeting corners by corner mapping; unsupported options still refused. Re-export required. |
| Inventor 2016 joint limit switches | 5 | A15a, A15b, A15c, A17a, A17b | Already addressed by bundle (2016 joint switches). Re-export required. |
| Contour flange options | 4 | S08a, S08b, S09a, S09b | Already addressed for standalone distance contours; attached contours retain named refusals. Re-export required. |
| Hem mass mismatch | 4 | S04a, S04b, S04f, S04g | Already addressed by bundle hem length datum correction. Re-export required. |
| Partial bend unfold | 3 | S11a, S11b, S12a | Already addressed by bundle: complete selections mapped; partial selections precisely refused. |
| Angle orientation / solution | 2 | A04a, A04b | Already clarified by bundle with solution-type diagnostics; directed and reference-vector semantics remain unsupported. |
| Disconnected new-body extrusion | 2 | X01a, X01b | Named refusal retained; source multi-lump body differs from shared body grouping. |
| Flexible subassembly placements | 2 | A24a, A24b | Named refusal retained; no resolved per-instance flexible placement mapping. |
| Loft correspondence mismatch | 2 | P11a, P11b | Already addressed by unequal section-edge-count refusal; exact seam correspondence is unverified. |
| Mirrored holes | 2 | S13c, S13d | Already addressed by feature mirror replay. Re-export required. |
| Selected-face split input | 2 | E03d, P30b | Named refusal retained; 2016 does not expose the consumed selection. |
| Tangent contact | 2 | A06a, A06b | Already clarified by bundle; named refusal retained. |
| iPart stored-body transfer | 2 | A26a, A26b | Already addressed: collection-based NonParametricBaseFeatures.Add. Re-export required. |
| Double hem | 1 | S04c | Already addressed by bundle as a named source-kind refusal. |
| Ellipse / spline sketch | 1 | X09a | Named refusal retained; exact curve translation missing. |
| Mirrored fillets | 1 | X14a | Already addressed by feature mirror replay. Re-export required. |
| Mirrored flange | 1 | S14a | Named refusal retained; shared mirror cannot replay sheet flanges. |
| Rolled hem | 1 | S04e | Already addressed by bundle as a named source-kind refusal. |
| Sheet face joining existing body | 1 | S10a | Named refusal retained; bend and junction translation missing. |
| Sheet-metal cut | 1 | S15b | This change: SheetCut_unmapped names profile, extent, material side, and across-bend semantics. |
| Spiral coil extent | 1 | X10f | Named refusal retained; spiral extent has no exact mapping. |
| Surface extrusion with open profile | 1 | E03e | Named refusal retained; no exact surface extrusion mapping. |
| Teardrop hem | 1 | S04d | Already addressed by bundle as a named source-kind refusal. |

## Remaining work selected

The largest remaining groups have two recipes each: flexible subassemblies, selected-face splits, and disconnected new-body extrusions. Each already has a precise capability refusal. There is no demonstrated exact mapping for those groups. Among remaining vague refusals, the sheet-metal cut group is tied for largest at one recipe. Replace its generic unknown-feature message with `SheetCut_unmapped`, identifying the missing cut semantics without guessing an ordinary solid cut. Existing named flange, surface extrusion, sketch curve, and spiral extent refusals remain unchanged.

The bundle also changes slider-axis placement and hidden-body handling; neither is the first failure of these 49 rows, so neither is credited with removing a group here.

## P11a / P11b

Both eval timelines complete without a rolled-back or failed loft, but evaluated volume and area differ from the source model body measurements beyond the validator tolerance. This is geometric divergence, not a mass-unit or density conversion problem: the comparison uses volume and area. The source sections transition from polygon edges to a circle. Profile region points select regions; they do not specify the kernel's circle seam or automatic section correspondence. MergeTangentFaces only changes face partitioning and cannot explain a volume difference.

This branch already calls RequireMatchingSectionEdges before emitting the loft, with synthetic rejection coverage for unequal section edge counts. These recipes therefore receive the existing named automatic-section-mapping refusal on re-export rather than an apparently exact loft. No private measurement is used as a test expectation. An exact correspondence mapping remains unverified; the stored old models cannot gain the new extraction guard merely by replaying them.

## Unverified API members and validation

No new Inventor API member is introduced by this change. CutFeature profile, extent, material-side, and across-bend extraction are not implemented or verified against Inventor 2016; the refusal makes no claim that a particular getter exists. Resolved flexible occurrence placements and consumed selected-face split inputs remain unverified. Existing bundle mappings still require a fresh Inventor export and full30 validation.

The emitter is unchanged, so no new shared golden or SolidCraft replay is required for this refusal-only change. C# 5 synthetic coverage checks the refusal identity and each missing semantic. Runtime C# tests await Windows CI; no C# compiler or runtime is installed on this machine.
