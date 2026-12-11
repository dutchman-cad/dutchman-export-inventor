Coil frame export

Cause: ReadCoil assumed a world +Z axis and positive world X radial
section centre. It also required the profile plane to be world XZ. Valid
Inventor coils with other axes or phases were therefore skipped.

Read the real Inventor 2016 CoilFeature inputs: Profile, AxisEntity,
Extent, ExtentType, ClockwiseRotation, AxisDirectionReversed, Taper,
FlatStartType, FlatEndType, and Operation. No CoilDefinition is used.
Axis geometry uses WorkAxis.Line (through the existing compatibility
reader), SketchLine.Geometry3d, or Geometry, with Line.RootPoint/Direction
or LineSegment.StartPoint/Direction. Profile placement uses
SketchCircle.CenterSketchPoint.Geometry and PlanarSketch.SketchToModelSpace.

Project the section centre onto the normalized infinite axis. This gives
the helix base independently of the arbitrary axis root; the perpendicular
distance gives its radius. Pass the evaluated sketch name and an explicit
axis origin/dir through coil_native parameters. The native solid.coil
sketch placement supplies the radial phase and section plane, performing
the placement into its internal +Z/+X sweep frame without an approximate
world-axis rotation or changing handedness. Existing clockwise, reversed,
and boolean-operation values remain intact. This also preserves the
section plane rather than assuming its normal follows a particular world
axis. Zero, nonfinite, or unreadable axis geometry is refused explicitly.
Existing independent refusals for unsupported taper and flat ends remain.

No shared emitter, schema, golden, or model files changed. The existing
emitter forwards coil_native parameters, including sketch, unchanged.
The installed solidcraft-cli commands --id solid.coil confirms support for
sketch placement and explicit {origin, dir} axes.

Rows expected to lose this frame refusal (mass-property results require
rerun): P23a, P23b, P23c, X10a, X10b, X10c, X10d, X10e, X10f, X10g.
Later unsupported inputs can still produce an explicit refusal.

Validation: git diff --check passed. Added C# compatibility regressions for
tilted and negative axes, negative/arbitrary radial phase, normalization,
axis-root invariance, placed parameter serialization, and invalid axes.
C# tests and XPS compilation were not run: no C# compiler is installed in
this lane. Inventor 2016 fixture replay and mass-property comparisons are
pending Windows/CI. No cargo commands were run.
