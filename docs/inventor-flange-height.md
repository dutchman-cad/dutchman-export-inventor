# Inventor flange height datums

The tangent datum and every other height extent are now exported from the wall's measured length. See
[inventor-sheet-measuring.md](inventor-sheet-measuring.md). Not tried in Inventor yet.

Each Inventor 2016 height datum is the SolidCraft `height_from` of the same name, and the
height is written unchanged:

- `kHeightDatumOuter` to `outer`.
- `kHeightDatumInner` to `inner`.

`kHeightDatumTangent` was not measured and is refused by name. The virtual sharp names of
newer Inventor releases keep their direct mapping.

The datums are read together with the bend position. Measurements, and the limits on the
angle, are in [inventor-bend-positions.md](inventor-bend-positions.md).
