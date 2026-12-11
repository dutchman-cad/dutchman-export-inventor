# Round 2 revolve reader investigation

Blocked by the brief's explicit instruction: “If a type you need is still missing, say which in NOTES.md and stop.” The updated private Inventor 2016 inventory has 3,931 lines but still lacks type entries for `Profile`, `ProfilePath`, `ProfileEntity`, `SketchLine`, and `SketchPoint`. These are needed to verify the failing profile traversal and sketch-line axis geometry. No implementation or regression tests were changed; no shared schema, emitter, model, or golden files were changed. The private inventory was not copied into the repository.

## Cause and evidence

All six target rows (P02a, P02b, P26a, P26b, X13a, X13b) still report a skipped Revolution1 with a null-reference exception at `ReadProfile line 0`, followed by a mass-property mismatch. `ReadRevolve` calls `ReadProfile` before reading the axis or extent. The precise null member remains unidentified: profile paths, entities, curve geometry, and sketch-line endpoints are read in that method. The existing null-profile and planar-parent checks do not establish which later member failed. Substituting the entire sketch for the feature-selected profile would not preserve selection.

## Members verified in the updated inventory

`RevolveFeature` and `RevolveFeatures` are now present. The feature directly exposes `Profile`, `AxisEntity` (Object), `Operation`, `Extent` and `ExtentTwo` (PartFeatureExtent), `ExtentType`, `ExtentTwoType`, and `IsTwoDirectional`. `AngleExtent` exposes `Angle` (Parameter) and `Direction` (PartFeatureExtentDirectionEnum). `FullSweepExtent` is present. No newly verified members were used in code because the required profile inventory remains missing.

There is no `RevolveDefinition` entry, and the listed `RevolveFeature` does not expose a definition property; a definition-based read is not warranted. The exact secondary extent property is `ExtentTwo`, not a speculative `Extent2` alias. A subsequent implementation should check `ExtentTwoType` before casting a second angle extent and preserve direction semantics.

## Required follow-up and expected rows

Supply the declared members for `Profile`, `ProfilePath`, `ProfileEntity`, `SketchLine`, and `SketchPoint`, including their indexed getters and geometry return types. Identify the failing member through a fixture trace or instrumented replay, then implement and regression-test the verified profile/axis/extent reads. Expected candidates to flip are P02a, P02b, P26a, P26b, X13a, and X13b; none is claimed fixed until replay confirms both removal of the warning and matching mass properties.

## Validation

Read-only checks confirmed the inventory line count and exact type headings, the six fixture-summary rows, and the reader call order. No cargo, compilation, or tests were run. XPS compilation, regression tests, and Inventor 2016 replay of all six rows remain pending the missing member inventory and implementation.
