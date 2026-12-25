# Inventor unfold and refold

A first face now carries its body's name, so that unfold and refold find the sheet. Before, every one of them was skipped in SolidCraft. See
[inventor-sheet-measuring.md](inventor-sheet-measuring.md). Not tried in Inventor yet.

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

Inventor 2016 selection reads use the documented feature `Bends` collection's
one-based `Count`/`Item` access before end-of-part rollback. A COM enumerator
returning no items is not evidence that no bends were selected. The exporter
snapshots the selected bend objects first, then reads the input body's bends
under rollback. Complete identity coverage maps to whole-sheet unfold/refold;
partial, unreadable, empty, duplicate, null, or changing selections remain named
“not supported yet” refusals. No undocumented definition properties or implicit
“empty means all” fallback are used. Fake collections cover indexed reads with
an empty enumerator, rollback invalidation, and each selection-read refusal.
If an active later Refold has consumed an Unfold's selection, an initially empty
collection is retried with the end of part just after the Unfold. This uses the
same Count/Item snapshot reader, then maps selected objects to one-based positions
in the component's existing bends before restoring history. The input body's
coverage is checked under rollback before the Unfold using those ids. History is
restored to the bottom in finally even if moving or reading fails; the part is
never saved. A refused move retains the empty bend diagnostic. An empty selection
without a later active Refold remains refused.

Synthetic tests cover consumed selections, component bend ids, and restoration
after read and move failures, alongside the indexed selection tests above.
Live Inventor 2016 replay must confirm whole-sheet coverage, unchanged saved
data, and the resulting geometry. It must also confirm that history is restored
whether the read succeeds or fails.

Refused unfolds and refolds retain their bends, with each bend's position, angle, and inner radius, and the stationary face point as source values where readable. See [source values](source-values.md).
