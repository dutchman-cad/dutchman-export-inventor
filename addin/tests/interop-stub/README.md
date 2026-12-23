# Test-only stand-in for Inventor's library

`InventorStub.cs` lets CI compile the Inventor-facing code for .NET 8 on a machine without Inventor.
It is written by hand from Autodesk's public
[Inventor 2024 API reference](https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/ExtrudeFeature.htm).
Nothing in it comes from an Autodesk file. Never package, install, or run it.

A green build shows that our code compiles against the documented names and types. It doesn't show that
Inventor 2025 or 2026 has them, or that a call works there.

## Add a member

1. Open its page, `<Type>_<Member>.htm`. The page gives the type of the value and which arguments are outputs.
2. Add the member to its type, written as the comment at the top of `InventorStub.cs` says.
3. If the code doesn't compile against it, fix the code. Don't change the stand-in to fit the code.

## What it doesn't check

- **Late-bound reads.** Calls by name (`Property(x, "Name")`) and through `dynamic` compile whatever the name is.
  The loft, mirror, and cut members are declared although the code reads them this way, so that the code has them if
  it changes to typed reads.
- **Conversions.** The reference says that an `ExtrudeFeature` is derived from `PartFeature`. The stand-in
  leaves that out, so the code has to cast.
- **Values.** `Variant` and `Object` are both `object`. Enum values are the ones on the pages.

## Members that newer references leave out

The code uses these, and they are in the 2024 reference. If Inventor's own library no longer has them, **the add-in
won't compile there and the installer installs nothing.** The reference can also leave out a member that the
library still has, as with the table below.

| Member | Gone from | What the newer reference has |
|---|---|---|
| `FlangeDefinition`: `Edges`, `GetWidthExtentType` | 2025, 2026 | `EdgeSetCount` and `EdgeSetItem`, which gives a `FlangeEdgeSet` |
| `FlangeDefinition.BendPosition` | 2025, 2026 | `FlangePlacementType` is new there; whether it takes over is not confirmed |
| `ContourFlangeDefinition`: `Edges`, `GetWidthExtent`, `GetWidthExtentType` | 2026 | `ContourFlangeEdgeSetCount` and `ContourFlangeEdgeSetItem` |
| `ContourFlangeDefinition`: `DefaultWidthExtent`, `DefaultWidthExtentType` | 2026 | `WidthExtent` and `WidthExtentType` |
| `DisplayName` of `Document`, `PartDocument`, and `AssemblyDocument` | 2026 | `FullDisplayName` and `DisplayNameBasis` |

## Members without a page

The code reads these typed, and reads them in Inventor 2016. The references for 2018, 2022, 2024, 2025, and 2026
don't have the first three rows, so their types here come from the code or from the same member elsewhere.

| Member | What the reference has |
|---|---|
| `ExtrudeFeature`: `Profile`, `ExtentType`, `Extent`, `ExtentTwoType`, `ExtentTwo`, `IsTwoDirectional`, `TaperAngle`, `TaperAngleTwo` | The same names on `ExtrudeDefinition`; the tapers are `Variant` |
| `RectangularPatternFeature`: `XCount`, `YCount` | The same names on `RectangularPatternFeatureDefinition`, as `Variant` |
| `DistanceChamferDef`, `DistanceAndAngleChamferDef`, `TwoDistancesChamferDef` | Only their base, `ChamferDefinition` |
| `ButtonDefinitionSink_OnExecuteEventHandler` | The event, `ButtonDefinition.OnExecute`; .NET makes the handler's name |
| `get_Units()` on parameters, `get_Volume()` on bodies, `get_HasSaveCopyAsOptions()` on translators | The properties without `get_` |
