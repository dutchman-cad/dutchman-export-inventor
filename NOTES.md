Inventor 2016 edge feature compatibility

Chamfer kind dispatch now tries Definition.ChamferType, feature DefinitionType,
feature ChamferType, then late-bound Angle, Distance1/Distance2, and Distance
signatures. Failed probes retain property names and dispatch steps in warnings
or the final refusal. Equal-distance edges and distance are read exactly as
before. Two-distance and distance-angle definitions retain the existing explicit
reference-face mapping refusal; no equal-distance approximation is exported.

Constant-radius fillets capture the original end-of-part marker neighbours,
move the marker before the feature, and materialize edge points and radii before
restoring the original position in finally. Failed rollback/read attempts can use
feature input Edges only for a single constant-radius set. Generated Faces are
refused explicitly because their boundaries cannot identify consumed inputs
exactly. Marker restoration failures refuse the feature rather than trying more
reads against a potentially changed history.

Added synthetic C# dispatch and rollback tests to the existing core runner,
including missing ChamferType, dispatch precedence, definition signatures,
consumed edges readable after rollback, and restoration on move/read failure.
No schema or golden changes.

Validation: git diff --check passed. No compiler or tests run on fleet per lane
instructions. Pending: GitHub C# core tests and golden evaluation; Windows
Inventor 2016 interop build and the measured seven chamfer/six fillet part rerun,
including verification that a middle-of-history marker is preserved.
