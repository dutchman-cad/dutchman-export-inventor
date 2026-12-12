# Shared Fusion and Inventor visibility union

The shared paths are `crates/solidcraft-emit`, `model-schema`, `tests/golden`,
and `tests/models`. The per-application exporters remain separate.

Inventor already included the equivalent of Fusion's recursive visibility
propagation: `flatten_placements` passes ancestor visibility down to every leaf.
The union retains that implementation and Inventor's named-body visibility,
Info notes for unknown body names, and slider/cylindrical joint regressions.
Fusion's first-hidden-occurrence and nested-hidden-parent scenarios remain
covered. Their old warning expectations become Info notes for unknown target
body names; named bodies are hidden without a loss note.

## Golden derivation

Relative to the Fusion snapshot, `assembly_hidden.json` gives the extrude the
explicit body name `Plate` and records that same name in the body inventory.
The second placement is hidden and the first is visible, testing visibility of a
copied occurrence independently. The derived golden adds `body_name` equal to
`Plate__component_1` to the extrusion and a trailing placement visibility command
for `Plate__component_1 (__inv_component_1:2)`. All geometry is retained. These
are the existing Inventor fixture and golden, unchanged by this union.
A complementary regression hides the first placement using `Plate__component_1`
and checks that geometry commands remain identical. Hidden parents hide both
placements. The standalone `hidden_body` fixture and golden are also retained.

## Validation

Replayed both goldens that differ from (or are absent in) the Fusion snapshot
using the released SolidCraft 0.61.0 Linux CLI with `run --results --json-out`:

- `tests/golden/assembly_hidden.solidcraft.json`: exit 0.
- `tests/golden/hidden_body.solidcraft.json`: exit 0.

Replay outputs are under `.lane/`; no geometry commands or goldens needed
changing after replay. `cargo fmt --all` and `git diff --check` pass. Rust tests
were not run: this lane permits no cargo invocation except formatting. The
shared Rust regression tests still need CI validation.

The delivery archive `.lane/shared-union.tar` contains exactly the four shared
paths above, including all existing tests and fixtures from both branches.
