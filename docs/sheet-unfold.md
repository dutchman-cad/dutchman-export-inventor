# Inventor unfold and refold

UnfoldFeature and RefoldFeature export to SolidCraft 0.61 `sheet.unfold` and
`sheet.refold` only when their selected bends exactly cover every bend of the
stationary face’s sheet body. The exporter reads the body’s bends before the
feature under end-of-part rollback and restores the end of part afterwards.
The stationary planar face supplies a point in millimetres for `fixed`.
Partial selections are refused by feature name and operation: `sheet.unfold` and
`sheet.refold` take no bend selection and operate on every bend only. Missing or
ambiguous inputs are refused. Equal selection counts alone are insufficient: every
body bend must also belong to the selection. Empty selections are refused.

The shared emitter requires the input body to have an established replay name;
`sheet_face.body_name` is passed through to the base sheet command. Unnamed or
unknown bodies are refused before emitting unfold or refold commands.

Shared files are synchronized with Fusion `shared-unfold` at `4a2f96f`.
Inventor-only flange fixtures and their tests are documented in NOTES.md.
Synthetic goldens cover command translation; Inventor 2016 compilation and
Windows replay are required to verify the typed interop and geometry.

The released 0.61.0 command catalog confirms that `sheet.unfold` accepts only
`body` and `fixed`; `sheet.refold` accepts only `body`. Neither accepts bend
identifiers. Selected-bend operations cannot be represented exactly by those
commands. Synthetic C# coverage checks full, partial, mismatched, and empty
selections for both operations without depending on Inventor COM.

Inventor 2016 can report an empty UnfoldFeature.Bends collection after a later
Refold consumes the unfolded bends. If an active Refold follows an empty Unfold,
the exporter moves the end of part just after the Unfold, enumerates its bends
with `foreach`, and maps each to its one-based position in the component's
existing Bends collection. The end of part is restored to the bottom in a
`finally` block even if moving fails or reading throws. The part is never saved.
A refused move retains the “the bend list is empty” diagnostic. Refold selections
still use explicit integer indexing before rollback. No Definition property is
used, and empty selections never imply all bends.

Synthetic tests cover consumed bends and component bend ids. They also check
restoration after failures and an empty selection without a later Refold.
A live Inventor 2016 check must confirm Face1, Flange1, Unfold1, Cut1, Refold1
exports with the correct whole-sheet bend coverage, restores the end of part
after success and failure, leaves the saved file unchanged, and replays with the
expected geometry. Partial selections must remain refused.
