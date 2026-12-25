# Inventor flange bend positions

Positions and angles that this page calls "not verified yet" are now exported from the flange's measured faces instead of their names. See
[inventor-sheet-measuring.md](inventor-sheet-measuring.md). Not tried in Inventor yet.

A distance edge flange exports when its bend position is `kBendPositionOutsideBaseFace`
and its angle is 90 degrees or less. It is written as SolidCraft `position: inside`. Other positions
and larger angles are not supported yet. The refusal reports the feature, the position,
and "not verified yet". A position that cannot be read is refused
too; there is no default.

## Enum names

Inventor 2016's `FlangeDefinition.BendPosition` is a `BendPositionEnum`:

| Name | Value | Export |
| --- | --- | --- |
| `kBendPositionOutsideBaseFace` | 75009 | `inside`, up to 90 degrees |
| `kBendPositionAdjacentFace` | 75010 | not verified yet |
| `kBendPositionInsideBendFace` | 75011 | not verified yet |
| `kBendPositionTangentToSideFace` | 75012 | not verified yet |
| `kBendPositionInnerEdgeOffset` | 75013 | not verified yet |
| `kBendPositionOuterEdgeOffset` | 75014 | not verified yet |

## Reasoning per position

A name alone does not say which face or edge it refers to, so a position is mapped only
when bodies Inventor built agree with one SolidCraft position. The SolidCraft positions
are described in the table under "What the SolidCraft positions build".

**`kBendPositionOutsideBaseFace`: `inside`.** Eight flange bodies built by Inventor 2016
on a 100 x 60 x 2 mm sheet with inner radius 1 were compared: single flanges at 90 degrees
(heights 20 and 25) and at 60 degrees (height 20), and five bodies with two meeting
flanges at 90 degrees. Every body stays within the 100 x 60 outline at 90 degrees, so the
flange's outer face is on the picked edge. The 60 degree body reaches y = 70 and
z = 18.3205 with volume 15726.06, which is `inside`. `material_outside`, which the
exporter wrote before, reaches y = 71.1547 and at 90 degrees stands 2 mm outside the
picked edge.

The earlier mapping went unnoticed because it also lowered an outer datum height by
thickness times tan(angle/2). The two errors cancel in volume and area but not in the
position of the flange.

**`kBendPositionAdjacentFace`: not verified yet.** The name suggests a bend that starts
at the picked edge (`outside`). No body built with it has been compared.

**`kBendPositionInsideBendFace`: not verified yet.** It could be the inner virtual sharp on
the picked edge (`material_outside`), but the name does not establish that.

**`kBendPositionTangentToSideFace`: not verified yet.** Fusion's position of the same name
differs from SolidCraft `tangent` below 90 degrees, so the name is not enough.

**`kBendPositionInnerEdgeOffset` and `kBendPositionOuterEdgeOffset`: not verified yet.**
What the offset is measured from is not established.

**Angles above 90 degrees: not verified yet.** `inside` is defined from the outer virtual
sharp. No Inventor body above 90 degrees shows that Inventor uses the same reference there.

## Height datum

With the position corrected, each Inventor datum is the SolidCraft datum of the same name
and the height is written unchanged: `kHeightDatumOuter` to `height_from: outer` and
`kHeightDatumInner` to `height_from: inner`. The outer datum is confirmed by the bounding
boxes above. The inner datum is confirmed by volume only: a 90 degree body with height 20
has 15828.32 mm³, as `inside` with `height_from: inner` predicts.
`kHeightDatumTangent` is refused.

## Partial widths

Partial width flanges take the same position mapping. No Inventor body with a partial
width has been compared with SolidCraft at this position.

## Bodies needed to confirm each position

Build a 100 x 60 x 2 mm face from (0, 0) to (100, 60) with bend radius 1, thickened
toward +Z. Add one full width flange toward +Z on the edge at y = 60, height 20 from the
outer faces. Build it twice: once at 60 degrees, once at 120 degrees. Set only the bend position. For each body record
the volume (mm³) and the bounding box.

| Inventor position | Bodies | Expected if it equals the candidate |
| --- | --- | --- |
| `kBendPositionOutsideBaseFace` | 120 degrees only | `inside` |
| `kBendPositionAdjacentFace` | 60 degrees, 120 degrees | `outside` |
| `kBendPositionInsideBendFace` | 60 degrees, 120 degrees | `material_outside` |
| `kBendPositionTangentToSideFace` | 60 degrees, 120 degrees | `tangent` |
| `kBendPositionInnerEdgeOffset` | 60 degrees, 120 degrees; offsets 0 mm, 3 mm | no candidate yet |
| `kBendPositionOuterEdgeOffset` | 60 degrees, 120 degrees; offsets 0 mm, 3 mm | no candidate yet |

For the inner datum, also build `kBendPositionOutsideBaseFace` with height 20 from the inner
faces, once at 60 degrees, once at 90 degrees. Expected: 15957.00 mm³ with largest y 70.5774 and z
19.3205, and 15828.32 mm³ with largest y 60 and z 22.

## What the SolidCraft positions build

Height 20 from the outer faces, computed from the closed forms. The smallest x, y, and z
are 0 and the largest x is 100.

| `position` | 60 degrees: volume, y, z | 120 degrees: volume, y, z |
| --- | --- | --- |
| `inside` | 15726.06, 70, 18.3205 | 14759.30, 57.8038, 17.3205 |
| `outside` | 16072.47, 71.7321, 18.3205 | 15798.53, 63, 17.3205 |
| `material_outside` | 15957.00, 71.1547, 18.3205 | 15452.12, 61.2679, 17.3205 |
| `tangent` | 15552.85, 69.134, 18.3205 | 15198.53, 60, 17.3205 |
