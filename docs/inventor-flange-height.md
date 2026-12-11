# Inventor flange height datums

Inventor 2016 flanges were measured against SolidCraft's `sheet.flange` `height_from`.
The two 2016 names are swapped relative to SolidCraft's: a flange built with
`kHeightDatumOuter` stands where SolidCraft's `inner` datum puts it, and one built with
`kHeightDatumInner` stands where SolidCraft's `outer` datum puts it. The offset between
the two is the sheet thickness times tan(angle/2) along the flange, which is 2 mm at 90
degrees and about 1.15 mm at 60 degrees for a 2 mm sheet.

The exporter maps the 2016 names that way. The 2016 tangent datum was not measured, so
the exporter refuses it by name instead of emitting a guess. The virtual-sharp names of
newer Inventor releases keep their direct mapping.

The goldens `sheet_flange`, `sheet_flange_inner`, `sheet_flange_outer_60`, and
`sheet_flange_inner_60` cover both datums at 90 and 60 degrees.
