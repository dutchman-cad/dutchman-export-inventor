# Inventor unfold and refold

UnfoldFeature and RefoldFeature export to SolidCraft 0.61 `sheet.unfold` and
`sheet.refold` only when their selected bends exactly cover every bend of the
stationary face’s sheet body. The exporter reads the body’s bends before the
feature under end-of-part rollback and restores the end of part afterwards.
The stationary planar face supplies a point in millimetres for `fixed`.
Partial selections are refused by feature name with “unfold of selected bends:
SolidCraft unfolds every bend only”. Missing or ambiguous inputs are refused.

The shared emitter requires the input body to have an established replay name;
`sheet_face.body_name` is passed through to the base sheet command. Unnamed or
unknown bodies are refused before emitting unfold or refold commands.

Shared files are synchronized with Fusion `shared-unfold` at `4a2f96f`.
Inventor-only flange fixtures and their tests are documented in NOTES.md.
Synthetic goldens cover command translation; Inventor 2016 compilation and
Windows replay are required to verify the typed interop and geometry.
