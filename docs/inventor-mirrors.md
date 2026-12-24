# Inventor mirrors

Work planes and planar faces map to an explicit model-space plane in millimetres.
The exported plane records the evaluated geometry at export time.
Extrudes, revolves, holes, fillets, chamfers, sweeps, lofts, ribs, coils, and patterns replay as selected features,
without copying unrelated geometry in their resulting body. Other feature types keep their `Mirror_features` refusal.

A fillet or chamfer needs the feature it rounds mirrored with it, told by the features that made the faces beside
it. An adjusted mirror (`kAdjustToModelCompute`), a rib, and a mirrored pattern need the mirrored faces to
match, or they are refused as `Mirror_unproven`. Mirrored faces that are somewhere else refuse any mirror of
features, as `Mirror_faces`. See [Inventor patterns](inventor-patterns.md) for how faces are compared.

Body mirrors preserve NewBodyOperation: new bodies use `combine: false`,
joining the original uses `combine: true`. RemoveOriginal is refused as
`Mirror_remove_original`; missing option inputs are refused as
`Mirror_body_options`, rather than silently choosing an operation.

Synthetic join/new-body goldens extend the offset-plane body mirror example.
Windows Inventor extraction must still be verified on the target release.

## What a refused mirror keeps

A refused mirror stays an `unsupported` timeline entry with the same reason. It also
carries `source_values` (see [source values](source-values.md)), so a reader can see
what Inventor was asked to mirror:

```json
"source_values": {
  "replayable": false,
  "plane": { "origin": [5, -10, 20], "normal": [0, 0.6, 0.8] },
  "compute_type": "kIdenticalCompute",
  "features": [
    { "id": "f7", "name": "Flange1", "type": "FlangeFeature" },
    { "name": "Flange2", "type": "FlangeFeature" }
  ],
  "unread": ["features[2].id: Flange2 has no exported timeline entry"]
}
```

- `plane` is in model space: the origin in millimeters and a unit normal, written
  like the plane of a mirror that is replayed.
- `compute_type` is the name in Inventor's `PatternComputeTypeEnum`.
- `features` lists the mirrored features in Inventor's order. `id` is the ID of the
  feature's own timeline entry. That entry may itself be refused or suppressed. `type` is
  Inventor's type name, as in `source_type`.
- `unread` names every value that is missing, as `field: reason`. Features are counted
  from 1. A feature without exactly one timeline entry of its name has
  no `id` and is named here. An unread half of the plane doesn't remove the other half.

Every refusal of a mirror gets the same values: a feature type or compute type that
can't be replayed, a refused plane, a refused source, or a refused body option. A
mirrored body is listed with its name and the type `SurfaceBody`, and never has an `id`.
SolidCraft gets the same script as before.

The members read are `MirrorPlaneEntity`, `ParentFeatures`, and `ComputeType` of
[MirrorFeatureDefinition](https://help.autodesk.com/cloudhelp/2025/ENU/Inventor-API/files/MirrorFeatureDefinition.htm).
This hasn't been tried in Inventor yet.

## Selected-feature replay prerequisites

`solidcraft-emit` writes selected-feature mirrors as `solid.mirror`, which SolidCraft
replays across the plane by feature name. The full Inventor recipe pass is the check that
each kind replays to the same shape. SolidCraft 0.62 does not mirror sheet-metal flanges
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
