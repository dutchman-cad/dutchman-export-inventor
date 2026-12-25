# Bring over Inventor's assembly relationships, limits, and patterns

An assembly now arrives in SolidCraft with more of the relationships it has in Inventor, and its parts stay where
Inventor shows them.

## What changes for you

- **More constraints come over:** angles, tangents (a cylinder or sphere on a plane), points and lines on
  faces, and constraints with limits. They may use the assembly's own planes and axes.
- **Subassemblies and patterns hold together:** a rigid subassembly moves as one, and a copy in a component pattern
  follows its original. Joints and constraints inside subassemblies come over too.
- **Joint limits are right:** they count from where the part stands. A locked joint arrives as a rigid one.
- **Nothing jumps:** a relationship that doesn't fit where its parts stand is left out and named.
- **One bad part no longer stops the export:** a missing or unreadable file is named with its place,
  and everything else is exported.

## Still left out, and named

Transitional and symmetry constraints, rotation constraints, tangents between other surfaces, one-sided limits,
rest positions, and features made in the assembly itself. The full table is in
`docs/assembly-relation-capabilities.md`.

## Not checked yet

Nothing here has been compiled, tested, or run. The add-in needs a recorded smoke run in Inventor before
merging. `docs/assembly-open-facts.md` lists the Inventor members that are assumed, with read-only macros to check them.
