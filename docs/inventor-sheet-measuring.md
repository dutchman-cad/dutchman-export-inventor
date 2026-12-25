# Inventor sheet metal measured from its faces

**Nothing on this page has been compiled or run yet, neither in Inventor nor in SolidCraft.** The rules below are
worked out from geometry; `addin/tests/SheetMetalTests.cs` has each one as a test with round numbers.

Inventor's names for a bend's position, a flange's height, or a hem's length don't say what they are measured
from, and SolidCraft can mean something else by the same word. The faces a feature leaves are the same for both.
So the exporter first tries the few settings that were checked against bodies built by Inventor, and compares
them with the faces. For everything else it reads the faces alone. A feature whose faces don't fit is refused
with the measured numbers, and the part then keeps its finished shape.

## What is read

Lengths are in millimeters: `T` is the sheet's thickness, `R` a bend's inner radius, `a` its angle, `K` the K factor.

| Value | How it is found |
| --- | --- |
| Bend | two cylinders on one axis, `T` apart in radius, covering the same angle and length |
| Attachment edge | the picked edge before the feature; the narrower of its two faces is exactly `T` deep |
| Where the bend starts | the bend's first line, measured outward from the edge |
| Wall | the two flat skins after the bend, plain rectangles of equal length |
| Height (`outer`) | wall length + `(R + T) tan(a/2)` |
| Setbacks | the bend's two ends along the edge |
| Relief | the slot beside the bend: its width, and its bottom's distance behind the bend's first line; a round bottom is `obround` |
| Miter gap `g` | at a 90 degree corner each wall runs `R - g/sqrt(2)` past its bend |

The bend's start gives the position: 0 is `outside`, `-(R + T) tan(a/2)` is `inside`, half of that is `middle`,
`-R tan(a/2)` is `material_outside`. Any other start is `outside` with an `offset`.

Example with `T` = 2, `R` = 1, 90 degrees, and a wall of 17: the height is 17 + 3 = 20, and `inside` starts 3
before the edge.

SolidCraft tells a flange's start from its end by the sheet's surface side: the side the first face was thickened
toward. The exporter follows that side from the first face through every bend. Equal setbacks don't need it.

## Feature by feature

| Inventor feature | Export | Refused |
| --- | --- | --- |
| Face in the plane of a panel | `sheet_tab`, all its profiles | a face on top of the sheet or beside no known panel |
| Face joined at a bend | a flange with its own radius and relief; the edge is found from the bend | a face that isn't a rectangle as wide as the bend |
| Flange | any position, height, and width, one step for edges with equal values | curved edges, walls that aren't rectangles, extensions past the edge |
| Flanges meeting at a corner | the trimmed corner between two 90 degree bends inside the edge | other angles, positions, and reliefs |
| Contour flange on edges | one flange per bend and edge | meeting corners, walls that aren't rectangles |
| Contour roll of one line | a contour flange along the arc | rolls of several lines, rolls that join a sheet |
| Hem | every half turn as a hem, a smaller turn as a flange | turns past 180 degrees (teardrop, rolled), a part of an edge |
| Fold | `sheet_fold`, whatever the bend line's location | a fold in several pieces, or one that uses up another flat length than `a (R + K T)` |
| Cut | an ordinary cut when its sides are straight; around bends as unfold, cut, refold | a flat shape that doesn't fit the sketch, cuts that reach past the first bend |
| Punch | the holes it leaves, as one cut with the punch's name | formed punches, a punch over the sheet's border |
| Rip | the strip between its two sides | rips that leave more than two flat sides |
| Corner chamfer | the triangle at each old corner | |
| Corner round | a fillet, as before | |
| Cosmetic bend line | nothing: it changes no body | |
| Corner seam, lofted flange, bend between two sheets | | always; the finished shape is kept |

A hem that starts inside its edge, as Inventor makes it, needs the sheet shortened first. On an exported flange
that flange becomes shorter; on another panel a strip is cut off the edge.

A step that became several has the feature's name on its first or main step. A pattern of such a feature is
refused, because it would repeat only one of them.

## The rule

The first face carries the style's name, thickness, bend radius, K factor, and bend relief. A bend table has no
single K factor and is refused by name. The style's corner relief is kept in `source_values` only: SolidCraft
measures a corner relief differently.

## Assumed, not confirmed

These members had no use in this project before. All are read late-bound, except `SurfaceBody.Edges`. A wrong
name refuses the feature; a wrong `SurfaceBody.Edges` would stop the add-in from compiling.

- The object types `FoldFeature`, `PunchToolFeature`, `RipFeature`, `CornerChamferFeature`, `CornerFeature`,
  `ContourRollFeature`, `LoftedFlangeFeature`, `BendFeature`, and `CosmeticBendFeature`.
- `Faces` of these features and of a face feature's `BendFeature`: that it lists the faces the feature made, and
  a relief's own faces too, while the end of part is just after it.
- `Edge.GeometryType` and `Circle.Center` for the rims of a round punch.
- `UnfoldMethod.Name`, the style's `Name`, `CornerReliefShape`, and `CornerReliefSize`, and `SurfaceBodies` of a face.
- That the part's rule K factor is the one a fold and a cut across bends use.

This macro only reads. Open a sheet-metal part, run it, and keep the Immediate window's text. Move the end of part to just
after one feature first to see that feature's faces unchanged.

```vb
Sub SheetMetalFacts()
    Dim d As Object, f As Object, x As Object, e As Object
    Set d = ThisApplication.ActiveDocument.ComponentDefinition
    Debug.Print "style", d.ActiveSheetMetalStyle.Name, d.UnfoldMethod.Name, d.UnfoldMethod.UnfoldMethodType
    On Error Resume Next
    Debug.Print "corner", d.ActiveSheetMetalStyle.CornerReliefShape, d.ActiveSheetMetalStyle.CornerReliefSize
    Debug.Print "edges", d.SurfaceBodies.Item(1).Edges.Count
    For Each f In d.Features
        Err.Clear
        Debug.Print f.Name, f.Type, TypeName(f), "faces " & f.Faces.Count, "bodies " & f.SurfaceBodies.Count
        If Err.Number <> 0 Then Debug.Print "  unread: " & Err.Description: Err.Clear
        For Each x In f.Faces
            Debug.Print "  " & TypeName(x.Geometry), "vertices " & x.Vertices.Count, "edges " & x.Edges.Count
            If TypeName(x.Geometry) = "Cylinder" Then
                Debug.Print "    radius " & x.Geometry.Radius
                For Each e In x.Edges: Debug.Print "    edge " & e.GeometryType, TypeName(e.Geometry): Next
            End If
        Next
        If Not f.BendFeature Is Nothing Then Debug.Print "  bend " & f.BendFeature.Name, "faces " & f.BendFeature.Faces.Count
        Err.Clear
    Next
End Sub
```
