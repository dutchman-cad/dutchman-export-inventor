# Inventor flange height datums

Each Inventor 2016 height datum is the SolidCraft `height_from` of the same name, and the
height is written unchanged:

- `kHeightDatumOuter` to `outer`.
- `kHeightDatumInner` to `inner`.

`kHeightDatumTangent` was not measured and is refused by name. The virtual sharp names of
newer Inventor releases keep their direct mapping.

The datums are read together with the bend position. Measurements, and the limits on the
angle, are in [inventor-bend-positions.md](inventor-bend-positions.md).
