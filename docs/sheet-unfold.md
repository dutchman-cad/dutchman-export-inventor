# Inventor unfold and refold

UnfoldFeature and RefoldFeature export to SolidCraft 0.61 `sheet.unfold` and
`sheet.refold` only when their selected bends exactly cover every bend of the
stationary face’s sheet body. The exporter reads the body’s bends before the
feature under end-of-part rollback and restores the end of part afterwards.
The stationary planar face supplies a point in millimetres for `fixed`.
Partial selections are refused by feature name with “unfold of selected bends:
SolidCraft unfolds every bend only”. Missing or ambiguous inputs are refused.

The shared `crates/solidcraft-emit` schema handling must also be copied to
`dutchman-export-fusion` to keep that crate byte-identical between repositories.
Synthetic goldens cover command translation; Inventor 2016 compilation and
Windows replay are required to verify the typed interop and geometry.
