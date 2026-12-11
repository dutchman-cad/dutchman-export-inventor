Inventor assembly constraints -> shared joint kind

Done (addin/core/ConstraintMapper.cs, read in addin/inventor/AssemblyExtractor.cs):
- Mate / Flush, planar face or work plane on both sides, parallel normals -> planar.
- Mate / Flush, cylindrical face, circular/linear edge or work axis on both sides, coaxial -> cylindrical.
- Mate point/point (work point, vertex), coincident -> ball.
- Insert, coaxial circular edges or cylinders -> revolute (rotation assumed free; the
  rotation-locked rigid case cannot be told apart from the API, so it is not guessed).
- Cylindrical + planar Mate/Flush square to the axis on the same occurrence pair -> revolute.
- All joints are as_built: the occurrence matrix already carries the offset and solution, so the
  joint records only the remaining freedom. Frame: world mm, point on operand A, z = operand A
  direction, x perpendicular. No offset/flip/limits are emitted.

Refused by name (assembly.refusals, so the emitter rejects the model): Angle (needs an
angle relation with orientation/solution; the joint enum has none), Tangent (no exact joint,
never replaced by rigid), every other constraint type (Transitional, Rotation, Motion, ...),
non-parallel plane pairs, non-coaxial axes, offset points, mixed operand kinds, operands on the
assembly origin or a nested occurrence, constraints inside nested subassemblies, unreadable
operands, and two or more constraints on one occurrence pair that do not reduce to revolute
(refusal lists every name). Existing Joints probe refusal kept.

2016 API names: AddMate/Flush/Insert/Angle/TangentConstraint evidenced by the fixture builder
(fixtures-lead build_inventor.py). Reading uses EntityOne/EntityTwo (not evidenced in probe
outputs; read via dynamic, a failure becomes a named refusal), FaceProxy.SurfaceType/Geometry
(Plane.RootPoint/Normal, Cylinder.BasePoint/AxisVector), EdgeProxy.GeometryType/Geometry
(Circle.Center/Normal, LineSegment.StartPoint/EndPoint), WorkPlane/WorkAxis/WorkPointProxy,
VertexProxy, ContainingOccurrence. Geometry is read in cm and converted to mm.

Shared changes: none. The schema, emitter and joint_* goldens/models from the joints lane are
already present and used unchanged.

Fixtures: no flip claimed with confidence. A01a-e, A02a-b, A03a-b, A04a-b, A05a-b, A06a-b,
A07a-b, A09a-b, A10a-b currently fail with "assembly: the exporter reads parts only" in the
published grid; they can only flip where the recipe uses Mate/Flush/Insert on top-level
occurrences, and live Inventor validation is still required.

Checks: C# cannot compile here; ConstraintMapperTests added to addin/tests/Program.cs and
checked by inspection (C# 5 constructs only). Joint goldens are evaluated by the joints lane.
