# Formulas of step sizes

Every size of a step in Inventor is a parameter (`d0`, `d1`, ...). The export keeps its number, as before, and adds its
formula under `formulas` in the same step:

```json
"extent": { "type": "distance", "distance_mm": 20, "direction": "positive" },
"formulas": { "extent.distance_mm": "width / 2" }
```

An empty text means that the size follows something in Inventor that can't be stated. Without an entry the size is a
plain number. A model without `formulas` stays valid.

## When a formula is used

1. The add-in translates Inventor's text: it states every unit, drops `ul`, and writes units that SolidCraft lacks as a
   share of one that it has.
2. It calculates the text with the values of the parameters. The result must be Inventor's own value within 1e-9 of it.
3. The emitter calculates the text again, the way SolidCraft does, and compares it with the number in the command.

If one of these fails, the number is written. One note for the part says how many sizes did that, and in which steps.

## Which sizes

| Step | Sizes |
|---|---|
| Sketch | the radius or diameter of a circle, also through an equal-radius constraint; the offset of a plane that is offset from a plane through the origin |
| Extrude | distances, tapers, both sides |
| Revolve | both angles |
| Fillet, corner round | the radius of each edge set, both ends of a variable radius, setbacks |
| Chamfer | distances, angle |
| Hole | diameter, depth, tip angle, counterbore, countersink |
| Shell, thicken | thickness, distance |
| Patterns | counts, spacing, extent, angle |
| Coil | pitch and turns, also when Inventor states the height |
| Rib, web, emboss | thickness, depth |
| Sheet-metal face, contour flange | thickness, bend radius, width |
| Edge flange | height, angle, radius |
| Hem | length, gap; the flange before it is lower by its bend |

Where the export changes a value, the text changes the same way. A negative direction gives `-(...)`, and a diameter
`(...) / 2`. The two sides of an extrude change places together with their tapers. The angle between copies becomes the
angle of the whole pattern: `(angle) * ((count) - 1)`. A full turn only follows its count when the angle is stated as
`360 deg / count`.

## What stays a number

- Every other sketch dimension: SolidCraft gets the finished sketch, so its lines don't move. These are counted.
- A sketch on a face, or on a plane that isn't offset from one through the origin, and an extrude that ends or starts at a
  plane. Inventor moves them with the part, and the export has a fixed place. One note names them.
- The relief sizes and K-factor of sheet metal.
- Formulas with a function or unit that isn't shared (`max`, `min`, `round`, `log`, `%`, a mass), and ones that use a
  dimension which only measures the part.
- The points that pick edges and faces, for a fillet or a hem. They are places at the exported sizes. Whether SolidCraft
  still finds the edge after a parameter changes is not tested.
- Parameters from a spreadsheet or another part. They become parameters with a plain number, which steps can follow.
- A parameter with a list of values comes over with its current one. Text and yes/no parameters are left out.
- A name that SolidCraft reads as a unit or function, such as `m` or `le`. That parameter is left out.

## Not confirmed in Inventor

These members and rules are assumed. When a member is missing, the size keeps its number. Each macro only reads; run it
with a part open that has the named content.

**1. Parameters by type, lists, and linked ones** (`Parameters` lists all kinds, `ParameterType`, `ExpressionList`):

```vb
Sub ReadParameterKinds()
    Dim p As Object, listed As String
    For Each p In ThisApplication.ActiveDocument.ComponentDefinition.Parameters
        listed = "-"
        On Error Resume Next
        listed = p.ExpressionList.Count
        On Error GoTo 0
        Debug.Print p.Name, p.ParameterType, TypeName(p), p.Units, p.Expression, listed
    Next
End Sub
```

It also shows how Inventor writes a number without a unit, `ul`, and the decimal sign.

**2. Sketch dimensions and equal circles** (`Entity`, `EntityOne`, `EntityTwo`), with a sketch that has a circle with a
diameter and a second one equal to it:

```vb
Sub ReadSketchDimensions()
    Dim s As Object, d As Object, c As Object
    For Each s In ThisApplication.ActiveDocument.ComponentDefinition.Sketches
        For Each d In s.DimensionConstraints
            Debug.Print s.Name, TypeName(d), d.Parameter.Name
            If TypeName(d) = "DiameterDimConstraint" Or TypeName(d) = "RadiusDimConstraint" Then Debug.Print TypeName(d.Entity)
        Next
        For Each c In s.GeometricConstraints
            If TypeName(c) = "EqualRadiusConstraint" Then Debug.Print TypeName(c.EntityOne), TypeName(c.EntityTwo)
        Next
    Next
End Sub
```

**3. The plane of a sketch** (`PlanarEntity`, and `Definition` of a work plane with `Plane` and `Offset`), with a sketch on
a plane offset from the XY plane:

```vb
Sub ReadSketchPlanes()
    Dim s As Object, d As Object
    For Each s In ThisApplication.ActiveDocument.ComponentDefinition.Sketches
        Debug.Print s.Name, TypeName(s.PlanarEntity)
        If TypeName(s.PlanarEntity) = "WorkPlane" Then
            Set d = s.PlanarEntity.Definition
            Debug.Print TypeName(d)
            If TypeName(d) = "PlaneAndOffsetWorkPlaneDef" Then Debug.Print TypeName(d.Plane), d.Offset.Name, d.Offset.Value
        End If
    Next
End Sub
```

**4. The size of a step is a named parameter**, also while the end of the part is moved up, as the export does for some
steps. Use a part with a fillet. Run it once, then drag the End of Part marker above the fillet by hand and run it again.
Close the part without saving:

```vb
Sub ReadFilletParameter()
    Dim r As Object
    Set r = ThisApplication.ActiveDocument.ComponentDefinition.Features.FilletFeatures.Item(1).FilletDefinition.EdgeSetItem(1).Radius
    Debug.Print r.Name, r.Expression, r.Value
End Sub
```
