# Inventor sheet metal R12

## Status

Partial: reader diagnostics and synthetic regression tests done. Exact export and source matching remain blocked; no fixture flips are claimed.

The first_failing_feature field is empty for these R12 rows. Grouping below uses the first unsupported feature in reason. Face1 mass differences are whole-part differences after later features were skipped, not proof that the base face itself is wrong.

- Contour Flange: 4 — S08a, S08b, S09a, S09b
- Corner Round: 5 — S07a, S07b, S07c, S15a, S15b
- Flange1: 27 — S02a, S02b, S02c, S02d, S02h, S02i, S03a, S03b, S03c, S03d, S03f, S04a, S04b, S04c, S04d, S04e, S04f, S04g, S05a, S06a, S06b, S06c, S06d, S11a, S11b, S12a, S14a

## Per construct

- Face: existing sheet_face reads thickness, bend radius, linear unfold K-factor and thickness direction. Existing golden evaluates successfully on 0.60.2. Source matching still requires Inventor rerun.
- Flange: refused by name. R12 HeightExtent is readable but is not DistanceExtent. Edges is null and BendOptions/EdgeSet/CornerOptions probes are unavailable. Added independent height extent type, distance/value, direction, angle, bend position and datum probes. Do not infer default widths, miters or relief from missing properties. Exact mapping is blocked on source API evidence from Inventor; no Inventor runtime or .NET compiler is available here.
- Contour Flange: refused by name. R12 Definition.Profile and Extent are unavailable, as are attachment candidates. SolidCraft sheet.flange contour creates a body, while sheet.path_flange attaches an open chain to an edge; choosing one without source attachment/side information would approximate. No new shared kind added.
- Corner Round: existing radius/selected-edge fillet path retained. R12 fails on an unknown property. Added precise property diagnostics and independent Radius, Edges and CornerRoundEdgeSets probes so a rerun identifies the API shape instead of reporting only Unknown name. Missing selections remain refused, never expanded to all edges.
- Hem/Fold/Cut: none appears as the first unsupported feature in the 36 R12 rows above. No new translation claimed; unsupported cases retain named refusals. CLI exposes sheet.hem and sheet.fold but availability alone does not establish Inventor equivalence.

## Validation

- git diff --check: passed.
- Existing sheet_face and sheet_flange goldens: solidcraft-cli 0.60.2 eval --quiet passed (exit 0).
- Synthetic C# coverage added for independent corner-round probes and edge-flange extent probes; not executed (no .NET on this host).
- No Rust or schema changes; cargo not run.
- Still required: compile/run C# tests in CI; Inventor source probe rerun, exact API mapping implementation, then all 36 source mass/face comparisons. This patch does not meet the all-fixtures-match goal.

## Shared changes

None. Shared schema, emitter, goldens and models remain unchanged.
