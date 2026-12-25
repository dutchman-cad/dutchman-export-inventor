# Inventor fillets and chamfers

Nothing on this page has run in Inventor yet. The decisions are in `addin/core/RoundPlan.cs`, the reading is in
`addin/inventor/RoundReader.cs` and `Extractor.cs`, and the tests are in `addin/tests/RoundTests.cs`.

## What comes over

| Inventor | In SolidCraft |
|---|---|
| Fillet with one or more constant radii | One `solid.fillet`, with `edge_radii` for several radii |
| Variable radius on a straight edge between two flat faces, with radii between the ends | `type: variable` with `mid`, and `smooth` when the finished round shows it |
| Several edge sets, one of them variable | One step for each set, named `Fillet1_s1`, `Fillet1_s2`, and so on |
| Setback corners with one distance for each corner, where three or more edges of one constant radius meet | `setbacks` |
| Automatic edge chain | All edges it took |
| All rounds and all fillets | The edges Inventor lists, if the faces of the finished step account for all of them |
| Face fillet between faces that meet at an edge | A fillet of the edges between them |
| Chamfer by distance, by two distances, or by distance and angle | `solid.chamfer` |

## What the finished step proves

The add-in moves the end-of-part marker just behind the step and reads the step's own faces there. It puts the marker
back at the bottom, even when reading fails.

- **Edges taken.** Every rounded edge makes one face, and a corner of three or more can make one more. If Inventor
  doesn't say whether it followed the tangent chain, the number of faces decides. If that doesn't fit either, the
  step is refused.
- **Variable radius.** Inventor's interface has no known property for how the radius changes, or for the end it starts
  from. The add-in works out where the middle of the round has to be for a straight and for a smooth change, from
  either end, and takes the one that lies on the finished face. A radius that eases in and out is refused.
- **First distance of a chamfer.** The flat has to pass through both distances on the two faces beside the edge. If it
  does so the other way around, the finished flat counts, not the named face, and the notes say so.
- **Partial chamfer.** A chamfer with less area than its whole edge needs is refused.

## One step or several

SolidCraft makes several constant radii in one step, corners included. A variable radius needs a step of its own, and so
does a chamfer whose first face looks up most at one edge and not at another. Such steps are only written when no two
of them share a corner, and when neither reaches an edge of the other. That is only proven for straight edges between flat faces.

Where a convex and a concave edge share a wall that is too low for both rounds, the edge listed first is rounded
first. This is the Fusion exporter's rule. That Inventor does the same isn't proven, so the notes say it.

A pattern or mirror of a feature that became several steps repeats all of them.

## Still refused

- **Full round fillets.** SolidCraft has them (`type: full_round` with three faces), but the model shared with the
  Fusion exporter has no field for the faces. It needs `fillet_type: full_round` and a list of three face points. That
  change goes to the Fusion exporter first.
- **Variable radius** along a curved edge, a chain of edges, or beside a curved face; one that eases in and out; and one that is suppressed.
- **Face fillets** across a gap.
- **Setbacks** with different distances at one corner, or together with several radii.
- **Smooth (G2) fillets.**
- **Chamfers with two sizes** where both faces look up equally, such as on a vertical edge: SolidCraft tells the faces
  apart only by which one looks up more. The same goes for curved faces beside the edge.
- **Partial chamfers.**

A chamfer corner where three or more edges meet comes over pointed. If Inventor cut a small flat there, the notes say
so. SolidCraft can cut that flat (`corner: chamfer`), but the shared model has no field for it either.

## Open facts

These members and meanings are assumed. The code reads each member by name, so a release without it still compiles, and
the step is refused or a note says what couldn't be read. Each macro only reads. Select the step in the browser first.

| Assumed | Without it |
|---|---|
| `Edge.StopVertex` | No corners are found at curved edges |
| `Edge.TangentiallyConnectedEdges` lists the whole chain | The number of finished faces decides |
| `AutomaticEdgeChain` on the fillet and chamfer definitions | The number of finished faces decides |
| `FilletDefinition.AllRounds`, `AllFillets` | The step counts as picked edges |
| `FilletDefinition.RollingBallWherePossible` | A note where three edges meet |
| `FilletConstantRadiusEdgeSet.ContinuityType` | A note |
| `FilletVariableRadiusEdgeSet.GetIntermediateRadius(index, position, radius)`, with the position as a share from 0 to 1 | Radii between the ends are refused |
| `MeasureTools.GetMinimumDistance(point, face)` and `TransientGeometry.CreatePoint` | Every variable radius is refused |
| `FaceSetOne`, `FaceSetTwo`, and `Radius` of a face fillet's definition | Face fillets are refused |
| `Setback` on a chamfer's definition, true for the flat corner | The number of finished faces decides |
| `IsPartial` on a chamfer's definition | The area of the flat decides |

Also open: whether "roll along sharp edges" changes a round that is larger than the face beside it. It isn't read.

### Fillet macro

Use a 40 x 30 x 20 mm block. Try a constant 3 mm fillet on three edges of one corner, a variable one from 2 mm to 5 mm
with 4 mm at a quarter of the edge, one with "all rounds", and a face fillet.

```vb
Sub ReadFillet()
    Dim f As Object, d As Object, s As Object, e As Object, i, k, p, r
    Set f = ThisApplication.ActiveDocument.SelectSet.Item(1)
    Set d = f.FilletDefinition
    On Error Resume Next
    Debug.Print "type "; d.FilletType; " faces "; f.Faces.Count
    Show d, "AutomaticEdgeChain": Show d, "AllRounds": Show d, "AllFillets"
    Show d, "RollingBallWherePossible": Show d, "RollAlongSharpEdges"
    Show d, "FaceSetOne": Show d, "FaceSetTwo": Show d, "Radius"
    f.SetEndOfPart True
    For i = 1 To d.EdgeSetCount
        Set s = d.EdgeSetItem(i)
        Debug.Print "set "; i; TypeName(s); " edges "; s.Edges.Count
        Show s, "ContinuityType"
        For Each e In s.Edges
            Show e, "StopVertex": Show e, "TangentiallyConnectedEdges"
        Next
        For k = 1 To s.IntermediateRadiusCount
            s.GetIntermediateRadius k, p, r
            Debug.Print "  between: "; TypeName(p); p; TypeName(r); r.Value
        Next
    Next
    ThisApplication.ActiveDocument.ComponentDefinition.SetEndOfPartToTopOrBottom False
    Dim at As Object
    Set at = ThisApplication.TransientGeometry.CreatePoint(0, 0, 0)
    Err.Clear
    Debug.Print "distance "; ThisApplication.MeasureTools.GetMinimumDistance(at, f.Faces(1)); Err.Description
End Sub

Sub Show(o As Object, member As String)
    Dim v
    On Error Resume Next
    Err.Clear
    Set v = CallByName(o, member, VbGet)
    If Err.Number <> 0 Then Err.Clear: v = CallByName(o, member, VbGet)
    If Err.Number <> 0 Then Debug.Print member; ": "; Err.Description: Exit Sub
    If IsObject(v) Then Debug.Print member; ": "; TypeName(v); v.Count Else Debug.Print member; ": "; v
End Sub
```

To learn the order of two rounds on a low wall, compare the volumes of two parts with a step of 18 mm and 10 mm rounds,
one with the upper edge picked first and one with the lower edge picked first.

### Chamfer macro

Try 2 mm on three edges of one corner, once with each corner setting, and a chamfer over half of an edge (newer
releases). `Show` is the one above.

```vb
Sub ReadChamfer()
    Dim f As Object, d As Object, face As Object, area
    Set f = ThisApplication.ActiveDocument.SelectSet.Item(1)
    Set d = f.Definition
    Show d, "Setback": Show d, "AutomaticEdgeChain": Show d, "EdgeChain"
    Show d, "IsPartial": Show d, "PartialChamfer"
    For Each face In f.Faces
        area = area + face.Evaluator.Area
    Next
    Debug.Print "faces "; f.Faces.Count; " area "; area; " cm2"
End Sub
```

For two distances on a 40 x 30 x 20 mm block, 2 mm on the top and 4 mm on the front leave 23840 mm3 either way around, so
look at the flat itself: `f.Faces(1).Geometry.Normal` has a larger part along the front's normal when the 4 mm are on the top.
