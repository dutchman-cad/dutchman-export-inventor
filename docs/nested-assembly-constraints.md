# Relationships inside subassemblies

SolidCraft gets every part directly under the design, without its subassemblies. This is how
what a subassembly does is kept.

- **Rigid subassembly:** its parts are held together by rigid joints, named `Sub:1 (rigid)`,
  `Sub:1 (rigid 2)`, and so on. Its own constraints and joints come over as well.
- **Flexible subassembly:** each placement has its own positions. The constraint is read in the
  subassembly's document, taken into the part it is on, and out again where this placement has that part.
  Then it is checked like any other, so one that doesn't fit is left out by name.
- **Grounded parts:** a part grounded in a subassembly is fixed to that subassembly, not to the
  world. In SolidCraft it is grounded only when everything above it is grounded too.
- **A subassembly's own planes and axes:** a constraint on them goes to a part that is fixed to
  the subassembly. Without such a part it is left out by name.
- **The top assembly's own planes and axes:** the joint's first side is the design itself.
- **Parts deep inside:** a constraint names the whole path, so two parts with one name don't mix. If
  the path can't be read and the name isn't unique, the constraint is left out by name.
