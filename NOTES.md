# Inventor add-in CI fix

The reported Unit/Joint crash is the point-mate case in ConstraintMapperTests:
both point entities deliberately have null Dir values. Points have no direction,
and a ball joint permits all rotations. Its two frames now share a fixed Z axis
and the perpendicular X axis rather than normalizing a missing direction.

Read every assertion in ConstraintMapperTests against the mapper: planar mates,
tilted-plane refusals, coaxial and offset inserts, cylindrical and ball mates,
cylinder-plus-plane combinations, uncombinable pairs, named unsupported-type
and top-level-occurrence refusals, and perpendicular frames. UnsupportedType
already runs before Operands and grouping, preserving the Angle, Tangent and
Transitional refusal text even with null entities. Operands rejects missing
entities before geometry; added exact-message assertions for either missing
operand on Mate, Flush and Insert. Existing point-mate coverage exercises the
actual crash path.

Checked null usage in every other Tests() method and Main in Program.cs.
ShellInputFaces rejects null; WorkGeometryCompatibility.Resolve advances to
the next alias; RequiredEdgeValue rejects null with the property name;
FlangeRead, ReadAlias and ExtrusionProperty advance through aliases and refuse
when exhausted. Feature/flange audits report null without dereferencing it.
Body omits a missing center, Root omits missing work geometry, and Json writes
null. Geometry/Sketch/Connectivity null results and optional region points are
intentional. No other matching null-dereference path was found by inspection.

Validation: git diff --check passed. No .NET compilation or execution was run
(no .NET here); the Add-in logic (windows-latest) CI runner still needs to run
the complete add-in test executable, including the new regression assertions.
No cargo commands were run. The existing solidcraft-emit changes were left
untouched, as were model-schema, tests/golden and tests/models.
