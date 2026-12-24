# Inventor patterns

Nothing on this page has been tried in Inventor yet. The code was checked by reading only.

## What is exported

| Inventor | SolidCraft |
|---|---|
| Rectangular, straight directions | one `solid.pattern.rectangular` |
| Rectangular, along a curve or chain | one pattern of two for each copy |
| Circular, copies turn | one `solid.pattern.circular` |
| Circular, copies keep facing the same way | one row of two for each copy |
| Sketch-driven | one row of two for each copy |

A pattern that takes several steps uses the pattern's name for the first and `Name (2)`, `Name (3)` for the rest.

- **Repeated features**: extrudes, revolves, holes, fillets, chamfers, sweeps, lofts, ribs, coils, threads, and other
  patterns or mirrors. A hole feature with several holes is one step per hole in SolidCraft, and all of them are repeated.
- **Fillets and chamfers** need the feature they round in the same pattern. Each face of the fillet must touch a
  face of a repeated feature.
- **Positions along a curve** use its true arc length. Lines and arcs are exact; other curves are measured through
  1,024 short spans.
- **Missing copies** are found by their places. SolidCraft's original is copy 1, and the second direction advances
  before the first: in a grid of 3 x 4, copy 4 is the last of the first column, and copy 10 is the second of the third.
- **Symmetric patterns** use SolidCraft's centered order: the original, one ahead, one behind, two ahead.

## How the faces decide

Some of Inventor's values have more than one reading. Does a symmetric total cover both sides or each one? Which side gets the
extra copy of an even count? Which way around does a round face turn? Do the copies turn? Where on
the path does the original sit? None of these is guessed. The exporter lists every reading the values allow, moves the end of part to just
after the pattern, and compares faces.

A reading is proven only when all of this holds:

1. Every copy has every face of the original, at the place the reading gives, within 0.0001 mm.
2. The copies have no other face.
3. As many copies are missing as Inventor calls suppressed.

A face is compared by its surface type, area, corners, circle centers and radii, and the center of gravity of its other
edges.

When nothing proves an open question, the pattern is refused as `pattern_unproven`, with the question named.
Only a straight pattern without open questions exports without this proof, and only while the original's bounds
keep its copies apart, as before. If its faces are the original's but stand somewhere else, it is refused as `pattern_faces`.

The compute type "adjust" ends each copy on its own geometry. It is one of the open questions, so it exports only when the copies are the same
anyway.

## What is refused

- A circular pattern whose copies touch each other or lose a face, because its faces prove nothing.
- A fillet or chamfer without the feature it rounds.
- A rib on one side of its sketch, across the sketch: SolidCraft up to 0.69 can build its copy on the other side.
- A mirrored thread, whose hand is unknown.
- A pattern of a pattern without its original, or of a pattern that took several steps.
- Copies that turn along a path that leaves its plane, or that turn and also move along their axis.
- Sheet-metal features, and patterns of more than 1,000 copies.

## Members not tried in Inventor

These were not used in this repository before. They are assumptions, not facts. Each is read so that a missing one
refuses the pattern or leaves the question to the faces.

| Member | Used for | If it is missing |
|---|---|---|
| `Face.CreatedByFeature` | what a fillet rounds | repeated fillets and chamfers are refused |
| `PartFeature.Faces` of a pattern or mirror | the faces of the copies | only simple straight patterns and mirrors export |
| `XDirectionStartPoint`, `YDirectionStartPoint` | where a path starts | the path's ends and the original's place are tried |
| `Sketch`, `ReferencePoint` of a sketch-driven pattern | its points | the pattern is refused |
| `ParentFeatures`, `PatternElements`, `ComputeType` of a sketch-driven pattern | what is repeated | the pattern is refused |
| `SketchPoint.HoleCenter` | which points have a copy | all points are tried |
| `Edge` of a path item | edges in a path | the path is refused |
| `Circle.Center`, `Circle.Normal`, `Circle.Radius`, `Cone.BasePoint`, `Cone.AxisVector`, `Arc3d.Radius` | axes and faces | the add-in doesn't compile |
| `Evaluator` of a curve from a sketch | curved paths | the path is refused |

This VBA macro settles them. It only reads, except that it moves the end of part and puts it back at the bottom.
Run it in a made-up part with one pattern of each kind, one of them along a spline and one with a fillet, then
read the Immediate window.

```vba
Sub ReadPatternMembers()
    Dim def As Object, f As Object
    Set def = ThisApplication.ActiveDocument.ComponentDefinition
    For Each f In def.Features
        Debug.Print "== " & f.Name & " type " & f.Type
        Dim m As Variant
        For Each m In Array("ParentFeatures", "PatternElements", "ComputeType", "OrientationMethod", _
                "MidPlanePattern", "XDirectionEntity", "XDirectionStartPoint", "YDirectionStartPoint", _
                "AxisEntity", "Sketch", "ReferencePoint")
            Show f, CStr(m)
        Next
        If InStr(TypeName(f), "Pattern") > 0 Or InStr(TypeName(f), "Mirror") > 0 _
                Or InStr(TypeName(f), "Fillet") > 0 Then Neighbors def, f
    Next
End Sub

Private Sub Show(f As Object, m As String)
    Dim source As Variant, v As Variant
    For Each source In Array("feature", "definition")
        On Error Resume Next
        Err.Clear
        Dim o As Object
        Set o = f
        If source = "definition" Then Set o = f.Definition
        If Err.Number = 0 Then
            If IsObject(CallByName(o, m, VbGet)) Then
                Debug.Print "  " & source & "." & m & ": " & TypeName(CallByName(o, m, VbGet))
            Else
                v = CallByName(o, m, VbGet)
                If Err.Number = 0 Then Debug.Print "  " & source & "." & m & " = " & v
            End If
        End If
        On Error GoTo 0
    Next
End Sub

Private Sub Neighbors(def As Object, f As Object)
    Dim face As Object, edge As Object, side As Object
    On Error GoTo Done
    f.SetEndOfPart False
    Debug.Print "  faces: " & f.Faces.Count
    For Each face In f.Faces
        For Each edge In face.Edges
            For Each side In edge.Faces
                Debug.Print "    beside a face of " & side.CreatedByFeature.Name
            Next
        Next
    Next
Done:
    If Err.Number <> 0 Then Debug.Print "  stopped: " & Err.Description
    def.SetEndOfPartToTopOrBottom False
End Sub
```

Three more questions need a look at the part itself:

1. Does `PartFeature.Faces` of a pattern list only the copies, or the original too? Either works.
2. Does a repeated fillet's `Faces` list its faces only, or also the ones it trimmed? Trimmed ones could refuse a good pattern.
3. Can a rectangular pattern without a start point begin anywhere else than at a path's end or beside the original?
