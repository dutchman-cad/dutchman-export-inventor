Base: inv-sheet-cut-profiles

A refused sheet-metal cut now keeps its region in one more case. When the cut used
a piece of a spline together with a piece of a line or arc, the region is given by a
point inside it. The export still listed it under `unread`, because the piece of the
spline wasn't in the exported sketch. The point doesn't need that piece, so it is kept.

- When a curve of the sketch couldn't be read, the region is still named in `unread`.
- A region written with its curves still needs every curve it names.
- The docs now say this. They also say that the sketch must lie in the same plane, and
  that a refused cut never turns a spline's record.

Tests were added for both cases. The code has not been compiled, the tests have not
been run, and nothing was tried in Inventor.
