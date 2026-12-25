# What still has to be checked in Inventor

These members of Inventor's interface are used for assemblies and haven't been confirmed. The names come
from memory, not from a run. If a name is wrong, the exporter gets no value. The last column says what happens then.

| Assumed | Used for | If it is wrong |
|---|---|---|
| `MateConstraint.Offset`, `FlushConstraint.Offset`, `TangentConstraint.Offset`, `InsertConstraint.Distance`, `AngleConstraint.Angle` | comparing the number with the parts | the measured value is used without the comparison |
| `ConstraintLimits` with `Minimum`, `MinimumEnabled`, `Maximum`, `MaximumEnabled`, `RestingPosition`, `RestingPositionEnabled` | limits and rest position | one note says that limits couldn't be read |
| `InsertConstraint.LockRotation` | a locked insert | it comes over as a hinge |
| `AssemblyJointDefinition.AngularPosition`, `LinearPosition`, `Gap`, `AlignmentOne`, `AlignmentTwo` | moving a joint's limits | the joint has no limits, with a note |
| `AssemblyJoint.Locked` | locked joints | it comes over unlocked |
| `RotateRotateConstraint.Ratio`, `RotateTranslateConstraint.Distance`, and their type names | rotation constraints | named without the ratio |
| which way `Forward` and `Reverse` turn, and where they are read | rotation constraints | named, not exported |
| `ComponentOccurrence.ParentOccurrence` | parts inside subassemblies | a name that isn't unique is refused |
| the space of `ComponentOccurrence.Transformation` for a proxy read in a subassembly's own document | flexible subassemblies | the constraint doesn't fit its parts and is refused |
| `Cone`, `Torus`, `Sphere`, and `Arc3d` members (`BasePoint`, `CenterPoint`, `AxisVector`, `Radius`, `Center`, `Normal`), `kConeSurface`, `kTorusSurface`, `kSphereSurface`, `kCircularArcCurve` | operands on such geometry | the constraint is refused |
| `OccurrencePatternElement.Independent`, and the first element being the original | holding copies | a copy is held to another copy, or though it is independent |
| `AssemblyComponentDefinition.RepresentationsManager` and its three collections | naming representations | no note |
| `PartFeature.Participants` on an assembly feature | naming what it cuts | the feature is named without it |
| `BOMStructureEnum.kPhantomBOMStructure` | phantom components | **the add-in doesn't compile** |

## Read-only macros

Paste one into a new module in Inventor's VBA editor, open a made-up assembly that has the kind in question,
run it, and copy the Immediate window. They change nothing.

Constraints, their numbers, limits, and lock:

```vb
Sub Constraints()
  Dim c As Object, n As Variant
  For Each c In ThisApplication.ActiveDocument.ComponentDefinition.Constraints
    Debug.Print c.Name; " type "; c.Type; " "; TypeName(c)
    For Each n In Array("Offset", "Distance", "Angle", "Ratio", "SolutionType", "LockRotation", "Direction", "ForwardDirection", "Reversed")
      Show c, CStr(n)
    Next
    On Error Resume Next
    Dim l As Object: Set l = Nothing: Set l = c.ConstraintLimits
    On Error GoTo 0
    If Not l Is Nothing Then
      For Each n In Array("MinimumEnabled", "Minimum", "MaximumEnabled", "Maximum", "RestingPositionEnabled", "RestingPosition")
        Show l, CStr(n)
      Next
    End If
  Next
End Sub

Sub Show(o As Object, member As String)
  Dim v As Variant
  On Error Resume Next
  v = CallByName(o, member, VbGet).Value
  If Err.Number <> 0 Then Err.Clear: v = CallByName(o, member, VbGet)
  If Err.Number = 0 Then Debug.Print "  "; member; " = "; v Else Debug.Print "  "; member; ": "; Err.Description
End Sub
```

For the direction of a rotation constraint, run it once with Forward and once with Reverse. Then turn the
first part a little by hand, and write down which way the second one goes.

Joints (needs `Show` from above). Stand the joint away from zero first:

```vb
Sub Joints()
  Dim j As Object, n As Variant
  For Each j In ThisApplication.ActiveDocument.ComponentDefinition.Joints
    Debug.Print j.Name
    Show j, "Locked"
    For Each n In Array("JointType", "Gap", "AngularPosition", "LinearPosition", "HasAngularPositionLimits")
      Show j.Definition, CStr(n)
    Next
    On Error Resume Next
    Debug.Print "  AlignmentOne "; TypeName(j.Definition.AlignmentOne); ", AlignmentTwo "; TypeName(j.Definition.AlignmentTwo)
    On Error GoTo 0
  Next
End Sub
```

Occurrences, patterns, representations, and assembly features:

```vb
Sub Components()
  Dim d As Object: Set d = ThisApplication.ActiveDocument.ComponentDefinition
  Dim o As Object, s As Object, p As Object, e As Object, r As Object, f As Object
  On Error Resume Next
  Debug.Print "phantom enum "; kPhantomBOMStructure
  For Each o In d.Occurrences
    Debug.Print o.Name; " top parent is nothing: "; (o.ParentOccurrence Is Nothing)
    For Each s In o.SubOccurrences
      Debug.Print "  "; s.Name; " parent "; s.ParentOccurrence.Name; " x "; s.Transformation.Cell(1, 4)
    Next
  Next
  For Each p In d.OccurrencePatterns
    For Each e In p.OccurrencePatternElements
      Debug.Print p.Name; " element "; e.Name; " independent "; e.Independent; " first "; e.Occurrences.Item(1).Name
    Next
  Next
  Debug.Print "view "; d.RepresentationsManager.ActiveDesignViewRepresentation.Name
  Debug.Print "position "; d.RepresentationsManager.ActivePositionalRepresentation.Name
  Debug.Print "detail "; d.RepresentationsManager.ActiveLevelOfDetailRepresentation.Name
  For Each f In d.Features
    Debug.Print f.Name; " cuts "; f.Participants.Count; " "; f.Participants.Item(1).Name
  Next
End Sub
```

Constraint operands, with the space their geometry is in (run it in the subassembly's own document):

```vb
Sub Operands()
  Dim c As Object, e As Variant, n As Variant
  On Error Resume Next
  For Each c In ThisApplication.ActiveDocument.ComponentDefinition.Constraints
    For Each e In Array(c.EntityOne, c.EntityTwo)
      Err.Clear
      Debug.Print c.Name; " "; TypeName(e); " surface "; e.SurfaceType; " curve "; e.GeometryType; " "; TypeName(e.Geometry)
      Debug.Print "  on "; e.ContainingOccurrence.Name; " which stands at x "; e.ContainingOccurrence.Transformation.Cell(1, 4)
      For Each n In Array("RootPoint", "BasePoint", "CenterPoint", "Center")
        Err.Clear
        Dim q As Object: Set q = Nothing: Set q = CallByName(e.Geometry, CStr(n), VbGet)
        If Not q Is Nothing Then Debug.Print "  "; n; " "; q.X; q.Y; q.Z
      Next
      Debug.Print "  radius "; e.Geometry.Radius
    Next
  Next
End Sub
```
