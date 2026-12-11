
# Inventor edge flange extent types

## Done
- `HeightExtent.Type` is now read first. Only `kDistanceExtent` maps onto `sheet.flange`
  (`height` + `height_from`). Any other type is refused by its own name via
  `ModelBuilder.FlangeRequireDistanceExtent` (`kToExtent` to-face/ToEntity, `kToNextExtent`,
  `kFromToExtent`, `kThroughAllExtent`, `kToSurfaceExtent`, unrecognised). `sheet.flange` has no
  to-face parameter, so to-face is a named refusal, not an approximation.
- Height datum: the 2016 builder evidence is `SetDistanceHeightExtent(distance, direction,
  HeightDatumTypeEnum.kHeightDatumInner)` and the note "HeightDatumType is the only placement
  option the API exposes". Read chain: `HeightDatumType`, `HeightExtent.HeightDatumType`,
  `HeightDatum`, `HeightExtent.HeightDatum`, `HeightExtent.HeightType`; enum type chain
  `HeightDatumTypeEnum`, `FlangeHeightDatumTypeEnum`, `FlangeHeightDatumEnum`. Mapping
  `kHeightDatumInner`->inner, `kHeightDatumOuter`->outer, `kHeightDatumTangent`->tangent (old
  `kOuter/InnerVirtualSharp` names kept). Failure lists every name tried.
- Direction chain now starts with `HeightExtent.Direction`, `HeightExtentDirection`.
- Bend position: the builder states FlangeDefinition has no bend-position member, so an
  unreadable `BendPosition` falls back to the single Inventor behaviour, "outside"; a readable
  one is still mapped strictly.

## Refused by name
Non-distance height extents (above), unknown datum values, unreadable datum or direction
(names tried are listed), plus everything the earlier flange lanes refuse (multi-edge, curved
edge, EdgeSet override, non-tear relief, contour flanges).

## Not verified
Getter names and the exact `kHeightDatumOuter/Tangent` spellings are unconfirmed (only
`kHeightDatumInner` is evidenced). No Inventor/.NET here. C# tests written, not run.

## Fixtures expected to flip (pending Windows rerun)
S02a S02b S02c S02d S02h S02i S03a S03b S03c S03d S03e S03f S04a S04b S04c S04d S04e S04f S04g
S05a S06a S06b S06c S06d S11a S11b S12a S14a (28). S08a/b, S09a/b are contour flanges: unchanged.

## Shared changes (mirror into the Fusion repo)
- crates/solidcraft-emit/tests/golden.rs (new test `sheet_flange_inner_matches_golden`)
- tests/models/sheet_flange_inner.json
- tests/golden/sheet_flange_inner.solidcraft.json
No schema or emitter change.

## Checks
- solidcraft-cli 0.60.2 eval --quiet: sheet_flange and sheet_flange_inner exit 0.
- C# not compiled (no .NET); Rust golden test runs in CI.
