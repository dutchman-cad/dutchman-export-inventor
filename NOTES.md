# Flange extent and direction (inv-flange-r4)

## Cause per row (all 28 FlangeFeature rows, e.g. S02a, S02b)
The full8 logs no longer show "flange direction unavailable"; they show
`flange height extent type 83995648 (unrecognised)`. The extent kind was read from
`HeightExtent.Type`, but `PartFeatureExtent.Type` is an `ObjectTypeEnum` (the COM object
class id 83995648), not a `PartFeatureExtentEnum`. Every row therefore failed the extent
check before the direction was reached; the direction getter (`HeightExtent.Direction`)
does not exist on the flange extent either.

## Members used (all present in the 2016 member list)
- `FlangeDefinition.HeightExtentType` (`PartFeatureExtentEnum`), `FlangeDefinition.HeightExtent`
- `DistanceHeightExtent.Distance`, `.FlangeDirection` (`PartFeatureExtentDirectionEnum`), `.HeightDatumType`
- Enum values: `kFlangeDistanceExtent`, `kFlangeLegacyDistanceExtent`, `kFlangeToExtent`;
  `kPositiveExtentDirection=20993` (flip false), `kNegativeExtentDirection=20994` (flip true),
  `kSymmetricExtentDirection=20995` (refused, no sheet.flange equivalent).

All access is typed (explicit cast to `DistanceHeightExtent`); the run-time interface
reflection in `FlangeCompatibility.ReadFlip` is removed.

## Refusals kept
`kFlangeLegacyDistanceExtent` (`LegacyDistanceHeightExtent` has no `HeightDatumType`),
`kFlangeToExtent`, symmetric direction.

## Rows expected to flip
The flange rows whose extent is `kFlangeDistanceExtent` with a positive/negative direction
and a single straight edge should now pass the extent and direction steps. Rows then still
refused for other reasons (multiple edges, non-tear relief, EdgeSet overrides, curved
edges) stay refused with their own message; which of the 28 those are is only known from
a new run. Not compiled or run here (no .NET or Inventor on this host); CI builds the
logic and tests.
