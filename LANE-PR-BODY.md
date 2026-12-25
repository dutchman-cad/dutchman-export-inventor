## What changes for you

A sheet-metal part from Inventor keeps its steps far more often. Before, one feature the exporter didn't know replaced the whole history by the finished shape.

Now exported as steps:

- Faces that join the sheet, beside a panel or at a bend with their own radius and relief.
- Edge flanges with any bend position, height, and width, and the trimmed corner between two 90 degree flanges.
- Contour flanges on edges, and contour rolls of one line.
- Hems up to a half turn, folds with any bend line location, rips, and corner chamfers.
- Cuts, also around a bend, and punched holes under the punch's name.

The sheet's rule carries the Inventor style's name and bend relief. Unfold and refold now find their sheet; before, SolidCraft skipped them. A contour flange lies on the measured side of its profile; before, it was always put on the right, without a warning.

## Still refused

Corner seams, lofted flanges, formed punches, bend tables, teardrop and rolled hems, walls that aren't rectangles, and other corners. The part then arrives as its finished shape, and the note gives the measured numbers.

## Not tested

Nothing here was compiled or run: not the add-in, not its tests, not the Rust tests, and not a replay in SolidCraft or Inventor. The assumed Inventor members and a read-only macro to check them are in `docs/inventor-sheet-measuring.md`.
