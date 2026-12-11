# Inventor mirrors

Work planes and planar faces map to an explicit model-space plane in millimetres.
The exported plane records the evaluated geometry at export time.
Identical-compute extrudes and revolves replay as selected features, without
copying unrelated geometry in their resulting body. Other feature types and
compute modes retain `Mirror_features` refusals.

Body mirrors preserve NewBodyOperation: new bodies use `combine: false`,
joining the original uses `combine: true`. RemoveOriginal is refused as
`Mirror_remove_original`; missing option inputs are refused as
`Mirror_body_options`, rather than silently choosing an operation.

Synthetic join/new-body goldens extend the offset-plane body mirror example.
Windows Inventor extraction must still be verified on the target release.

## Selected-feature replay prerequisites

`solidcraft-emit` serializes selected-feature mirrors to `solid.mirror`; it does
not implement that command's geometry replay. No SolidCraft kernel or command
executor is included in this repository. Extending replay to holes, fillets,
chamfers and flanges requires a downstream SolidCraft change before widening
`ModelBuilder.MirrorFeatureSources` in the Inventor extractor.

Synthetic command fixtures `mirror_hole`, `mirror_fillet` and
`mirror_edge_flange` pair neutral models in `tests/models/` with expected scripts
in `tests/golden/`. These cover serialization, not successful geometry replay.
The fillet selects one vertical edge of a rectangular block and reflects it to
the opposite edge; the flange reflects a boundary edge to its opposite boundary.
The hole reflects an off-plane placement within the block. Downstream execution
must verify reflected placement, direction, and exact edge/face correspondence,
including a named refusal when no exact counterpart exists.
