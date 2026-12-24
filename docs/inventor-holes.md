# Holes and threads

Nothing on this page has been built or measured yet. The volumes in `tests/models/hole_*.json` are worked out
by hand.

## What a hole is read from

Inventor's options say what was asked for. The round faces that the hole left in the finished part show what
was cut: `addin/core/HoleShape.cs` measures them along the axis of each hole.

| Hole | Exported as | What the faces have to show |
|---|---|---|
| To a distance | that depth, and the drill point or flat bottom | nothing; if they show another start, depths are counted from the stated point (`measure_from: position`) |
| Spotface, to a distance | a counterbore | its end: Inventor's depth can start at the face or at the spotface's floor |
| To a face, plane, or point | the distance to it | its end, and whether the drill point starts or ends there |
| Between two faces | a start on the first and the distance to the second | the same |
| Through all, two directions | one hole from outside the part to outside the part | nothing |
| A distance, two directions | half on each side | that it doesn't go farther |
| Placed by two edges, a round edge, or a work point | the stated point | the side it goes to |
| Tapped | the diameter of its cylinder | that diameter |

A hole that starts inside the body, without an extended start, is refused: SolidCraft would also cut the
material before it. A hole whose mouth a later step closed looks the same, so it is refused too.

## Threads

- A tapped hole keeps its standard, size, pitch, class, hand, and length. A length under a counterbore or
  countersink isn't carried over, because it isn't known where it starts. A note says so.
- SolidCraft drills to the diameter it is given and lists the thread. It refuses a diameter outside the
  thread's limits. `emit` tries the script and leaves such a thread out, with a note.
- A thread feature becomes a cosmetic `solid.thread`. In SolidCraft's source only a modeled thread sets the
  cylinder to the thread's size (`crates/doc/src/eval_thread.rs`), so the cylinder stays as Inventor has it.
- Only ISO metric and Unified sizes are written. Tapered threads and modeled threads are refused by name.
- A thread's hand is the one Inventor states for the part. A component placed as a mirror image is refused
  (`addin/core/AssemblyPlacement.cs`), so no placement turns a right-handed thread into a left-handed one.
- A clearance hole has the diameter Inventor states. A note names its screw.

## Not known yet

These members of Inventor's interface are assumed. If one is missing or named otherwise, the hole is refused
by that name, or the thread is left out with a note. Run each macro on a part you made for this, with the
feature selected. They only read.

**1. Faces, edges, and the start of a hole**: `Faces`, `Edges`, `Center`, `HalfAngle`, and `IsPointInside`.
Is a drill point a cone with one edge, and does a cylinder have two edges and no seam?

```vb
Sub HoleFacesProbe()
  Dim f: Set f = ThisApplication.ActiveDocument.SelectSet(1)
  Dim fc, e
  For Each fc In f.Faces
    Debug.Print "face", fc.SurfaceType, fc.Edges.Count
    If fc.SurfaceType = kConeSurface Then Debug.Print "  half angle", fc.Geometry.HalfAngle
    For Each e In fc.Edges
      Debug.Print "  edge", e.GeometryType
      If e.GeometryType = kCircleCurve Then Debug.Print "  ", e.Geometry.Center.X, e.Geometry.Center.Y, e.Geometry.Center.Z, e.Geometry.Radius
    Next
  Next
  Dim b: Set b = f.Parent.SurfaceBodies(1)
  Debug.Print "origin", b.IsPointInside(ThisApplication.TransientGeometry.CreatePoint(0, 0, 0), True)
  Debug.Print kInsideContainment, kOnContainment, kOutsideContainment
End Sub
```

**2. Ends**: `FromFace`, `ToFace`, and the extent types of a hole; what a symmetric distance means.
Use one hole to a face, one between two faces, one in two directions, and one with an extended start.

```vb
Sub HoleExtentProbe()
  Dim f: Set f = ThisApplication.ActiveDocument.SelectSet(1)
  On Error Resume Next
  Debug.Print "type", f.HoleType, "extent", f.ExtentType, TypeName(f.Extent)
  Debug.Print "distance", f.Extent.Distance.Value
  Debug.Print "direction", f.Extent.Direction
  Debug.Print "to", TypeName(f.Extent.ToEntity), TypeName(f.Extent.ToFace)
  Debug.Print "from", TypeName(f.Extent.FromFace)
  Debug.Print "flat", f.FlatBottom, "tip", f.BottomTipAngle.Value
  Debug.Print "spotface", f.SpotFaceDiameter.Value, f.SpotFaceDepth.Value
End Sub
```

**3. Placement**: `PlacementDefinition` with `Plane`, `ReferenceEdgeOne`, `ReferenceEdgeTwo`, `DistanceOne`,
`DistanceTwo`, `ConcentricReference`, `Point`, and `Direction`, and the names of the placement types.

```vb
Sub HolePlacementProbe()
  Dim f: Set f = ThisApplication.ActiveDocument.SelectSet(1)
  Dim d: Set d = f.PlacementDefinition
  On Error Resume Next
  Debug.Print f.PlacementType, kLinearPlacementType, kConcentricPlacementType, kPointPlacementType
  Debug.Print TypeName(d), "plane", TypeName(d.Plane)
  Debug.Print "edges", TypeName(d.ReferenceEdgeOne), d.DistanceOne.Value, TypeName(d.ReferenceEdgeTwo), d.DistanceTwo.Value
  Debug.Print "round", TypeName(d.ConcentricReference)
  Debug.Print "point", TypeName(d.Point), "direction", TypeName(d.Direction)
End Sub
```

**4. Tapped and clearance holes**: `TapInfo` and `ClearanceInfo`. Use a full thread, a shorter one, a
left-handed one, one under a counterbore, a tapered one, and a clearance hole. Compare the cylinder's radius
from macro 1 with `HoleDiameter`.

```vb
Sub HoleThreadProbe()
  Dim f: Set f = ThisApplication.ActiveDocument.SelectSet(1)
  On Error Resume Next
  Debug.Print "tapped", f.Tapped, "diameter", f.HoleDiameter.Value, TypeName(f.TapInfo)
  Debug.Print f.TapInfo.ThreadType, f.TapInfo.ThreadDesignation, f.TapInfo.Class, f.TapInfo.RightHanded
  Debug.Print "full", f.TapInfo.FullTapDepth, f.TapInfo.FullThreadDepth
  Debug.Print "length", f.TapInfo.ThreadDepth, f.ThreadDepth.Value
  Debug.Print "screw", f.ClearanceInfo.FastenerStandard, f.ClearanceInfo.FastenerType, f.ClearanceInfo.FastenerSize, f.ClearanceInfo.FastenerFitType
End Sub
```

**5. Thread features**: `FullDepth`, `ThreadDepth`, `ThreadOffset`, `StartEdge`, and `DirectionReversed`. Use a
thread with a length and an offset, then the same one reversed.

```vb
Sub ThreadProbe()
  Dim f: Set f = ThisApplication.ActiveDocument.SelectSet(1)
  On Error Resume Next
  Debug.Print TypeName(f.ThreadInfo), f.ThreadInfo.ThreadType, f.ThreadInfo.ThreadDesignation, f.ThreadInfo.Class, f.ThreadInfo.RightHanded
  Debug.Print "full", f.FullDepth, f.FullThreadDepth, "length", f.ThreadDepth.Value, "offset", f.ThreadOffset.Value
  Debug.Print "reversed", f.DirectionReversed, "start z", f.StartEdge.Geometry.Center.Z
  Debug.Print "radius", f.ThreadedFace(1).Geometry.Radius, f.ThreadedFace.Geometry.Radius
End Sub
```
