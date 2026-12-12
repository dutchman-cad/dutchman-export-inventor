# Nested assembly constraints

Constraints in rigid Inventor subassemblies use the same mapper as top-level constraints.
The extractor composes the enclosing occurrence placements to transform geometry
points and directions into root assembly space. It qualifies operand occurrence names
with the enclosing path. Native occurrence placements stay parent-relative in the model.

Flexible subassemblies remain refused by occurrence name. Their constraints are also
refused by qualified constraint name because definition placements cannot represent
the evaluated flexible solution. Native assembly joints inside subassemblies remain
unsupported.

The synthetic `assembly_nested_mate` model covers two rigid nesting levels with
noncommuting rotations and translations, two part occurrences, and one planar mate.
The core tests check the same world point and normal before constraint mapping.
