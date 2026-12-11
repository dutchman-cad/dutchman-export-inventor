# Rectangular pattern rows (P07a, P07b, P25a, P25b, S13b, S13c, S13d, X12a, X12b, X12c)

Cause, identical for all 10 rows (full8 logs): the export warning is
`RectangularPatternFeature: could not be read: ... XSpacingType: Unknown name
(DISP_E_UNKNOWNNAME)`. The pattern is skipped before the separation proof is
reached, so the proof was not the blocker. Inventor 2016 names the member
`XDirectionSpacingType` / `YDirectionSpacingType` (PatternSpacingTypeEnum);
`XSpacingType` does not exist on `RectangularPatternFeature` there.

Fix: `Extractor.ReadPattern` reads the spacing type through `PathCompatibility.Read`
trying `<axis>DirectionSpacingType` then `<axis>SpacingType` (feature then Definition).

Members used (all in the 2016 list): XDirectionSpacingType, YDirectionSpacingType,
XCount, YCount, XSpacing, YSpacing, XDirectionEntity, YDirectionEntity,
XDirectionMidPlanePattern, YDirectionMidPlanePattern, NaturalXDirection,
NaturalYDirection, ComputeType, OrientationMethod. No missing types.

Expected: the 10 rows get past the read. They flip to match if the optimized-compute
copies are provably separate (AABB proof) and mass agrees; any that then refuse will
name pattern_geometry_overlap or another reason in the next pass. Not verified: no
.NET compiler or Inventor on this host, so the add-in and tests were not built or run.
