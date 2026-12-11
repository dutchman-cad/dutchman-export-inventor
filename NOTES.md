# Inventor 2016 chamfer input edges

The previous fallback queried guessed edge members on ChamferDefinition and
ChamferFeature. The Inventor 2016 member inventory confirms only
ChamferFeature.ChamferedEdges for this selection. In the full4 failures that
member returned null at the end of history: the chamfer had consumed its input
edges. Trying more property names could not recover that topology.

The reader now moves the history marker before the chamfer using
SetEndOfPart(true), reads ChamferFeature.ChamferedEdges, and materializes the
edge points and reference-face ordering there. It restores the marker with
SetEndOfPartToTopOrBottom(false) in finally, including on a failed read or
marker move. This follows the existing fillet reader's full-history convention.
Edges are still serialized through the existing PointOn selector and cm-to-mm
conversion; no replacement geometry or inferred edge selection is emitted.
Null selections remain explicit refusals.

Expected edge-chain rows to flip: P05a, P05b, P22a, X15a (four rows in the
supplied full4 summary). This is a prediction pending an Inventor 2016 rerun,
not a measured pass. The ten chamfer rows in that summary do not all have the
same failure: P05c, P05d and P22b fail type discovery; P05e, P05f and P22c fail
reference-face discovery. This edge fix does not claim those six rows pass.
The enum-load and reference-face issues require separate validation of their
2016 inputs.

Regression coverage in addin/tests/Program.cs checks the real feature member,
priority over guessed definition properties, refusal of missing/null inputs,
and recovery of a consumed selection under rollback. Existing rollback tests
cover restoring after read and marker-move failures.

Validation: git diff --check passed. No cargo was run. This machine has no
C# compiler/runtime (mcs, mono and dotnet are unavailable), so the C# tests,
XPS add-in compilation and Inventor fixture/mass comparison remain to run on
the Windows test machine or CI. No shared schema, emitter, golden or model
files changed.
