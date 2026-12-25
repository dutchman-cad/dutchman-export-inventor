# Assembly angle constraints

An Angle constraint becomes SolidCraft's `angle` relation: the direction on the second part stays at
that angle to the direction on the first, and everything else stays free (three moves and two turns).
Inventor leaves the same freedom, whichever solution is chosen.

- **Directed and undirected:** both come over at the angle the parts show. If Inventor counts from the
  back of a face, the direction is turned round, so SolidCraft shows Inventor's number (0 to 180).
- **Reference vector:** it only picks the side the part opens to. The part stands on that side already
  and SolidCraft stays with the nearest one, but it doesn't keep the vector. A note names it. An
  unreadable solution gets the same note.
- **0 or 180 degrees:** the directions are parallel, so the `parallel` relation is written.
- **Limits:** the `angle` relation has one angle and no range. A limited angle comes over when the same
  two parts have an Insert, or a coaxial mate, and both directions are square to that axis: it then
  limits the turn of that joint. Any other limited angle is left out by name.
- **Doesn't fit:** when the parts don't stand at the stated angle, the constraint is left out by name.
  An angle between a line and a plane may be one of these, if Inventor counts it from the plane.
