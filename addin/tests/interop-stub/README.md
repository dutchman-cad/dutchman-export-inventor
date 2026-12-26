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

- **Late-bound reads.** Calls by name (`Property(x, "Name")`, `InteropMember.Read`) and through `dynamic` compile whatever the name is.
  The loft, mirror, and cut members are declared although the code reads them this way, so that the code has them if
  it changes to typed reads.
- **Conversions.** The reference says that an `ExtrudeFeature` is derived from `PartFeature`. The stand-in
  leaves that out, so the code has to cast.
- **Values.** `Variant` and `Object` are both `object`. Enum values are the ones on the pages.

## Members that newer references leave out

The 2024 reference has these 11 members, and newer ones don't. **They are left out of the stand-in on purpose**, so a
green build shows that the code compiles without them. Don't add them back.

The code asks Inventor's library for each one by name (`InteropMember` in `addin/core`). It reads the old member where the
library has it, and otherwise the new one. Only a member that the library doesn't have leads to the new one; an error
from Inventor stays an error. The reference can also leave out a member that the library still has.

| Member | Gone from | What the code reads instead |
|---|---|---|
| `FlangeDefinition.Edges` | 2025, 2026 | The `Edges` of every `EdgeSetItem`, up to `EdgeSetCount` |
| `FlangeDefinition.GetWidthExtentType` | 2025, 2026 | `WidthExtentType` of the edge's `FlangeEdgeSet` |
| `FlangeDefinition.BendPosition` | 2025, 2026 | Nothing: **the flange is refused by name.** `FlangePlacementType` is inward, outward, or both, and no page says which bend position each one is. |
| `ContourFlangeDefinition.Edges` | 2026 | The `Edges` of every `ContourFlangeEdgeSetItem`. A flange with `BendEdges` counts as attached, and its edges are unread. |
| `ContourFlangeDefinition`: `DefaultWidthExtent`, `DefaultWidthExtentType` | 2026 | `WidthExtent` and `WidthExtentType`, only when `WidthExtentsFromSketchPlane` is true. The pages say nothing about them otherwise, so then they are unread or the flange is refused. |
| `ContourFlangeDefinition`: `GetWidthExtent`, `GetWidthExtentType` | 2026 | `WidthExtent` and `WidthExtentType` of the edge's `FlangeEdgeSet`. Whether the width is an override is unread: a set doesn't say. |
| `DisplayName` of `Document`, `PartDocument`, and `AssemblyDocument` | 2026 | `FullDisplayName`, new in 2026.1. With neither, a general name and a warning. |

The 2025 and 2026 references don't have `BendPositionEnum` either. The code doesn't name it, so the stand-in has none.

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
