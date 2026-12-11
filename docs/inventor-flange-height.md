# Inventor flange height datums

Inventor 2016 flanges were measured against SolidCraft's `sheet.flange` `height_from` at 90 and
60 degrees on a 2 mm sheet:

- `kHeightDatumInner` stands exactly where SolidCraft's `outer` datum puts it.
- `kHeightDatumOuter` stands short of SolidCraft's `outer` by the sheet thickness times
  tan(angle/2) along the flange: 2 mm at 90 degrees, about 1.15 mm at 60 degrees.

So both map to `outer`, and an outer-datum height is lowered by that offset. Outer-datum flanges
past 90 degrees were not measured, and the exporter refuses them by name instead of emitting a
guess. The 2016 tangent datum was not measured either and is refused by name. The virtual-sharp
names of newer Inventor releases keep their direct mapping.
