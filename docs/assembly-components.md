# Components of an assembly

## Patterns, mirrors, and copies

- **Rectangular, circular, and along a feature:** every copy is placed where Inventor evaluated it, so
  skipped elements, uneven spacing, and feature-driven places are right. Each copy is held by a
  rigid joint to the component it was made from, named `Pattern:1 (Bolt:4)`. An element made
  independent in Inventor isn't held. The pattern itself (its count and spacing) isn't exported.
- **Suppressed elements** are left out.
- **Mirrored and copied components** are ordinary components to Inventor, often with a part file of
  their own. They are placed like any other. A placement that is itself a reflection is left out by name.

## Kinds of components

- **Grounded:** stays fixed. Inside a subassembly it is fixed to that subassembly;
  see [nested-assembly-constraints.md](nested-assembly-constraints.md).
- **Suppressed:** left out, and a relationship on it is named.
- **Reference:** placed and named. Inventor leaves it out of the assembly's mass, so the volume check does too.
- **Phantom:** placed and named. The setting only changes the parts list.
- **Virtual:** has no shape. It is named with its place.
- **Made in place:** an ordinary part, with an ordinary mate to the plane it was started on.
  Whether it adapts to its neighbors isn't exported.
- **Assembly features** (a hole or cut made in the assembly) change the parts only there. The parts arrive
  without them, and each feature is named, with the components it cuts when Inventor lists them.

## Representations

The active design view, positional, and level of detail representations are what is exported: places,
visibility, and suppression are read as Inventor shows them. A note names the active one and
the others when there is more than one. To export another, activate it first.

## Missing files

A part or subassembly whose file is missing, or can't be opened or read, is left out. It is named with its path, its
file, and where it stands. Everything else is exported, and relationships on the missing one are named. The volume check
is skipped then, because the total can't match.
