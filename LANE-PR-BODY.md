Inventor patterns and mirrors that were refused, or that could come over wrong, now export when the copies show where they are.

**New for a user**

- Circular patterns: a full turn or part of one, by spacing or total angle, symmetric, around an axis, an edge, or a round face. Copies that keep facing the same way work too.
- Rectangular patterns along a curve or a chain of edges, with positions by true arc length, and symmetric patterns in one or both directions.
- Sketch-driven patterns: one copy for each point.
- Suppressed copies of a grid: SolidCraft leaves out the same ones.
- Mirrors and patterns of sweeps, lofts, and ribs, besides holes, fillets, and chamfers.
- The compute type "adjust", when the copies are the same anyway.

**How it stays safe**

Where Inventor's values have more than one meaning, the add-in tries each and keeps the one that matches every face of every copy. If none matches, the pattern is refused, the open question is named, and the part keeps its finished shape.

**What changes for parts that exported before**

- A circular pattern whose copies touch or lose a face is now refused. Before, the add-in assumed that the copies turn.
- A fillet or chamfer mirrored without the feature it rounds is now refused.

A pattern along a curve, a sketch-driven pattern, and a ring whose copies don't turn become one SolidCraft step for each copy.

Not compiled, not run, and not tried in Inventor. The unproven Inventor members and a macro that settles them are in docs/inventor-patterns.md.
