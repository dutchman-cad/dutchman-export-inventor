# Assembly angle constraints

Angle constraints are refused by constraint name and SolutionType. Directed,
undirected, and reference-vector solutions remain unsupported: the shared emitter
accepts rigid, revolute, slider, cylindrical, pin_slot, planar, and ball joints.
Its angle parameter tilts mated origins; that does not encode an independent
Inventor angle relation or its solution selection. Stored occurrence placements
alone do not preserve those restrictions during later movement.

The exporter reads AngleConstraint.SolutionType before attempting operands. An
unreadable property is reported as `unreadable SolutionType`; unknown enum values
are retained verbatim. Neither case emits a substitute joint. Suppress the named
constraint in an export copy only if exporting stored placements is intended.
