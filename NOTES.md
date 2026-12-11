# Contour flange mapping

Implemented Inventor 2016 ContourFlangeDefinition Path, DefaultWidthExtentType,
DefaultWidthExtent (DistanceExtent.Distance/Direction), ExtentDirection,
Operation, Edges, BendRadius, BendOptions and unfold-rule reads. No speculative
Profile or width aliases are used. Standalone distance contours emit an open
sketch chain with normal-aware reversal and total-width symmetry. Attached,
auto-mitered attached, joining and unsupported-extent cases retain named refusals.
The earlier attempt's refusal is replaced; its sheet.flange schema discovery
was useful. No private fixture names or measurements were added.

Fusion mirror: shared changes are crates/solidcraft-emit/src/lib.rs (new
sheet_contour kind), model-schema/model.schema.json, emitter golden tests, and
three synthetic tests/models + tests/golden pairs. Fusion need not emit this
kind until its own source mapping exists. The shared contract uses mm and a
resolved sheet rule. Existing sheet_face and edge sheet_flange are unchanged.

Validation: cargo fmt --all and git diff --check. All three synthetic scripts
replayed successfully in released SolidCraft 0.61: one closed sheet each, no
timeline errors, positive/negative widths on opposite sides, symmetric width
centered on the sketch plane. All three models pass JSON Schema validation.
No cargo build/test was run under the lane's no-cargo rule. Still required:
CI emitter golden/refusal tests and Windows compilation against Inventor 2016,
then real Inventor export/replay comparison (including default material-side
placement and symmetric source width). Target CLI replay validates target
commands, not the live source COM reads or source geometric equivalence.
