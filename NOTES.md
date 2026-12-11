# Revolve reader investigation

Blocked: the supplied Inventor 2016 interop member list does not include the types needed to verify this change. Per the brief, stop rather than guess their members. No reader or shared schema/emitter/model/golden files were changed.

## Cause and evidence

The fixture summary reports six null-reference failures for Revolution1, attributed to `ReadProfile line 0`. `ReadRevolve` calls `ReadProfile` before reading the axis or extent. This evidence does not identify the null member, and does not establish that the axis or extent caused the exception.

The current profile reader guards a null profile and a non-planar parent, but subsequently accesses profile paths, entities, and geometry. A runtime trace or instrumented fixture replay is needed to isolate the failing member. Do not substitute the entire sketch for the feature-selected profile.

## Required member inventory

Extend the private Inventor 2016 member inventory with `RevolveFeature`, `Profile`, `ProfilePath`, `ProfileEntity`, `SketchLine`, `SketchPoint`, `AngleExtent`, and `FullSweepExtent`. Include the actual declared axis and extent return types and their members; inventory `RevolveDefinition` only if the real feature exposes it. These are requests for inspection, not claims that those types or members exist in this interop version.

The current reader uses `Profile`, `Operation`, `AxisEntity`, and `ExtentType` directly, then probes `Extent`, `Direction`, `Angle`, `IsTwoDirectional`, and `ExtentTwo`/`Extent2` through compatibility reflection. None of these revolve-specific access paths is verified by the supplied inventory. No new members were used.

The inventory contains an extent enum table (including full sweep and angle values), but enum values alone cannot verify feature property access or extent payloads. The private inventory was not copied into the repository.

## Expected rows and validation

Target rows: P02a, P02b, P26a, P26b, X13a, X13b. All six currently report a skipped Revolution1 and mass-property mismatch. No rows are claimed fixed. A verified implementation must replay these fixtures and check both the absence of the warning and mass properties before claiming they flip.

Read-only checks: inspected the fixture summary, inventory type headings and revolve/extent matches, and the reader call order. No cargo, build, or tests were run. Code and regression tests remain blocked on the missing member inventory and identification of the null member. After that evidence is available, add regression coverage for the actual profile failure and exact axis/extent reads, compile the XPS add-in, run core tests through buildq, and replay the six fixtures on Inventor 2016.
