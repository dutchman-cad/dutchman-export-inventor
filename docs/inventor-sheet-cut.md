# Inventor sheet-metal cuts

A `CutFeature` is read from its sides, not from its options. Not tried in Inventor yet.

1. When every side runs straight along the sketch's normal, the cut is an ordinary extruded cut with the
   feature's distance or through-all extent.
2. When the cut goes around a bend, it becomes three steps: unfold, cut, refold. First its corners are laid flat
   and must lie on the sketch's outline. With a bend of angle `a`, inner radius `R`, thickness `T`, and K factor `K`,
   a point `s` past the bend lies `a (R + K T) + s` past the bend's start.

Example: `R` = 1, `T` = 2, `K` = 0.44, 90 degrees. The bend is 2.9531 mm long when flat, so a slot that reaches 10 mm past the
bend's start in the sketch ends 7.0469 mm up the wall.

Everything else is refused as before: another extent, sides that lean, a sketch that isn't on a face of the
sheet, a cut that reaches past the first bend, or a flat shape that doesn't fit.

Refused cuts retain the chosen profile regions, extent, direction with the sign of the sketch normal, and known across-bend source values where readable. See [source values](source-values.md).
See [inventor-sheet-measuring.md](inventor-sheet-measuring.md) for the measuring itself.
