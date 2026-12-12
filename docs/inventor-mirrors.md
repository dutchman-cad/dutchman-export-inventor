# Inventor mirrors

Work planes and planar faces map to an explicit model-space plane in millimetres.
The exported plane records the evaluated geometry at export time.
Identical-compute extrudes, revolves, holes, fillets, and chamfers replay as selected features, without
copying unrelated geometry in their resulting body. Other feature types and
compute modes retain `Mirror_features` refusals.

Body mirrors preserve NewBodyOperation: new bodies use `combine: false`,
joining the original uses `combine: true`. RemoveOriginal is refused as
`Mirror_remove_original`; missing option inputs are refused as
`Mirror_body_options`, rather than silently choosing an operation.

Synthetic join/new-body goldens extend the offset-plane body mirror example.
Windows Inventor extraction must still be verified on the target release.

## Selected-feature replay prerequisites

`solidcraft-emit` writes selected-feature mirrors as `solid.mirror`, which SolidCraft
replays across the plane by feature name. Extrudes, revolves, holes, fillets,
and chamfers are mirrored this way; the full Inventor recipe pass is the check that
each replays to the same shape. SolidCraft 0.62 does not mirror sheet-metal flanges
yet, so a mirrored flange stays refused by name.

Synthetic command fixtures `mirror_hole` and `mirror_fillet` pair neutral models in `tests/models/` with expected scripts
in `tests/golden/`. These cover serialization, not successful geometry replay.
The fillet selects one vertical edge of a rectangular block and reflects it to
the opposite edge.
The hole reflects an off-plane placement within the block. Downstream execution
must verify reflected placement, direction, and exact edge/face correspondence,
including a named refusal when no exact counterpart exists.

## SolidCraft 0.62 verification

The Inventor reader normalizes object enum names before checking replay support,
such as `kHoleFeatureObject`. Fillet enum names are normalized too. Every selected source
must already appear exactly once as an exported, unsuppressed timeline feature.
Refused, missing, suppressed, or ambiguous sources produce a named
`Mirror_features` refusal with “not supported yet” wording.

Run `python3 scripts/check-inventor-mirror-replay.py CLI .lane/mirror-verification`
with the released SolidCraft 0.62 CLI. It compares the mirror with an explicit
reflected operation on the same base body. The hole pair has volume
11434.513322353834 mm³ and eight faces; the fillet pair has volume
11892.699081698724 mm³ and eight faces. Both comparisons pass within 1e-7 mm³.
These synthetic checks establish replay for those selections; they do not replace
the Inventor recipe pass or prove every edge correspondence.

The edge flange probe fails with `Flange1 cannot be patterned or mirrored yet`.
Consequently flange mirrors remain named refusals, even when the source flange
exports successfully. Copying its entire resulting body would also copy unrelated
geometry and is not an exact substitute. Non-planar planes and unsupported body
merge/removal options retain their named refusals. Windows extraction tests still
need to run against Inventor 2016.
