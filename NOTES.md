# Pattern compute compatibility

The Inventor 2016 full4 evidence reports 11 P07a rectangular and 4 P08a
circular rows skipped for kOptimizedCompute. This checkout already accepts
optimized rectangular options, but circular extraction still required identical
compute. Both modes copy seed geometry; adjusted-to-model compute can change
termination and remains refused by name.

Read the 2016 feature members directly through FeatureInput (no unavailable
pattern definition types): ComputeType, ParentFeatures, PatternElements,
XCount/YCount, XSpacing/YSpacing, XDirectionEntity/YDirectionEntity,
NaturalXDirection/NaturalYDirection, XDirectionSpacingType/YDirectionSpacingType,
XDirectionMidPlanePattern/YDirectionMidPlanePattern, OrientationMethod;
for circular patterns AxisEntity, Count, Angle, FitWithinAngle,
NaturalAxisDirection, and MidPlanePattern. Parent RangeBox and its MinPoint and
MaxPoint provide conservative seed bounds. No private reference data is copied.

The exporter unions seed bounds and transforms all eight corners for each
placement, using the same emitted directions, spacing/extent, axis, angle,
and reversal. Strictly separated occurrence boxes prove that copies do not
interact with each other. Touching or overlapping boxes, unavailable/nonfinite
bounds, adjusted compute, centered placement, and non-identical rectangular
orientation retain named refusals. Bounding boxes can reject valid geometry;
this is deliberately conservative. Proof is capped at 1000 occurrences and
includes suppressed occurrences so unverified skip ordering cannot weaken it.

Expected candidates to flip: P07a x11 and P08a x4, provided their seed bounds
are separated. These are expectations, not measured passes: Inventor fixture
re-export and mass-property comparison are still required. No fixture or shared
schema/emitter/golden/model files changed.

Added pure C# regression cases for both compute modes, adjusted refusal,
rectangular spacing and fitted grids, touching/overlap, reversed circular full
and partial sweeps, axis overlap, and invalid bounds. Tests were not executed
in this lane; no cargo was run. CI must compile the core/tests and the Inventor
2016 XPS, run the C# tests, and re-export the 15 affected fixture rows.
