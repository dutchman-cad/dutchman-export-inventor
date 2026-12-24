# Inventor loft section mapping

A profile point selects a region. It does not specify the seam, generated splits,
or automatic correspondence Inventor uses between loft sections. Identical
section dimensions do not guarantee identical interpolated surfaces across kernels.
MergeTangentFaces controls topology and does not repair this correspondence.

The extractor refuses sections with differing total edge counts, including
polygon-to-circle transitions, with a named automatic section mapping diagnostic.
This is conservative: equal edge counts are not proof of equivalence, and rails
or connectors do not currently waive the check. An exact translation needs a
verified representation of Inventor's generated correspondence and surface shape.

The emitter retains source model warnings in its report. Strict timeline mode
refuses unsupported active features; partial mode skips them with a named warning.
Neither result should be treated as a verified mass match.

Regression coverage uses synthetic edge counts and synthetic warning/refusal
models only. Revalidate the native export and rebuilt mass on Windows with
Inventor before claiming an exact polygon-to-circle loft translation.

The unequal-edge diagnostic names both section numbers and their edge counts.
For example, a four-edge section followed by a six-edge section is refused as
not supported yet. Split the section with fewer edges so both have the same
number of edges, then verify the rebuilt shape. This edit removes the count
mismatch; it does not establish equivalence of the two kernels' loft surfaces.

`ReadLoft` reads every section, end condition, and rail count first, and refuses what
SolidCraft can't say before it writes anything. Rails and map points don't waive the edge
count. A point section has no edges and matches any other section.

## Inventor's options and SolidCraft's loft

Read in SolidCraft's public source on 2026-12-24 (commit `1ec9d70`): the parameters in
`crates/engine/src/schema/surface.rs` (`SolidLoftParams`), the command in
`crates/engine/src/cmd/features.rs` (`loft_kind`), and what it builds in
`crates/doc/src/eval.rs`. Older releases don't have all of these parameters. None of this
has been compared with a loft from Inventor yet: the finished body's volume, area, and box
decide, as for every other step.

| Inventor | SolidCraft `solid.loft` | Same meaning? | Export |
| --- | --- | --- | --- |
| Sketch profile as a section | `sections[].sketch`, `profiles` | Yes | Yes |
| Point as the first or last section, free or sharp | `sections[].point`, pointed tip | Yes | Yes |
| Flat face as a section | `sections[].face` | Yes, but it follows whatever face is at that point | As a sketch of the face's outline |
| Tangent point (dome) | `tip: "tangent"` | No: it is also square to the other section, and has no weight | Refused |
| Edges as a section | None | | Refused |
| `Closed` | None | | Refused |
| Center line | `centerline` | Yes, when it is square to each section | Yes |
| Area graph | None | | Refused |
| Rails, free | `rails` | Yes | Yes |
| Rail conditions | None | | Refused |
| Free end | `continuity` `g0` | Yes | Yes |
| Tangent end, weight 1 | `continuity` `g1` | Only when the faces beside the end are square to its section | Then yes, with a warning |
| Tangent end, another weight or reversed | None: `g1` has no weight | No | Refused |
| Smooth end | `continuity` `g2` | Unknown: how Inventor continues the curvature isn't documented | Refused |
| Direction with angle and weight | `leave[].angle`, `strength` | No; see below | Refused |
| Tangent to a plane | None | | Refused |
| Map points | `connectors` | Yes, by the point's place | Yes, except on a spline |
| `MergeTangentFaces` | None | It doesn't change the solid | With a warning |

**Closed.** SolidCraft builds an open loft with two end faces. Listing the first section
again at the end would leave a crease there, or a seam, where Inventor's loft is smooth.

**Direction.** Inventor's angle is measured from the section's plane. SolidCraft's `angle` is
a turn away from the direction the loft would have without it, so the same number means
another shape. `strength` scales the loft against itself without the option, above 0 and
below 3. Nothing says that Inventor's weight does the same, so not even 90 degrees is exported.

**Tangent.** SolidCraft's `g1` leaves the section square to its plane, as a straight extrusion
of the section would. That is tangent to the neighboring faces only when each one is a flat
face or a cylinder square to the section. The exporter finds the face that has exactly the
section's outline just before the loft, and checks the face across every edge. Inventor's
default weight, 1, is the only one accepted. The two programs may still bulge differently,
so the export warns.

**Flat face.** The face is read just before the loft, because the loft can remove it. Its
outline becomes a sketch, `<loft> section <n>`. Lines, arcs, and circles are taken exactly;
any other edge, or a hole in the face, is refused. A suppressed loft from a face or a corner
is refused too, because the body before it isn't built.

**Point.** A free point of a sketch stays that point. A work point, a 3D sketch point, a
corner of the body, or a point another curve uses becomes the only point of a sketch of its
own, `<loft> point`.

**Center line.** It has to be one chain without corners in one flat sketch, meet each
section's plane in order, and be square to it. When it meets a plane more than once, SolidCraft takes the
place nearest the section. The export is refused when another place is close enough to be
taken for it.

**Map points.** `connectors[].at` is the fraction of the curve's own parameter in its drawn
direction: length on a line, angle on an arc or a circle. It is worked out from the point's
position. Inventor's own fraction isn't used, because its reference doesn't say from which
end it counts.

SolidCraft doesn't take these together, so they are refused by name: a point with a center
line, map points, a tangent end, or sections with holes; two points; a center line with rails,
map points, a tangent end, or holes; map points with a tangent end or holes; and rails with
holes. Rails with a tangent end, and a tangent end with holes, are refused as unverified. A
loft has at most 16 rails and 50 sections.

## Source values

Every loft carries a `source_values` object, whether it is exported as a `loft` or
refused as `unsupported`. It says what Inventor stores, so a reader can rebuild a
loft this exporter doesn't translate, such as one between unequal sections. The
emitter ignores it. The reader is `addin/core/LoftSourceValues.cs`.

**A reader must refuse a loft with anything in `unread`.** Each entry is
`field: reason`, with a path such as `sections[1]` counted from 0. All gaps are in
this one list. An entry that can't be read stays in its list as `{}`, or without
the missing value, so the others keep their place. `replayable` stays `false`, as
on every source value: the exporter itself makes no claim that the loft can be rebuilt.

| Key | Value |
| --- | --- |
| `loft_type` | `kRegularLoft`, `kLoftWithRails`, `kLoftWithCenterline`, or `kLoftWithAreaGraphSections` |
| `operation` | `kJoinOperation`, `kCutOperation`, `kIntersectOperation`, `kSurfaceOperation`, or `kNewBodyOperation` |
| `closed`, `merge_tangent_faces` | true or false |
| `sections` | In order; see the forms below |
| `rails` | In order, in the same sketch form; `[]` when there are none. A rail with conditions also has `condition` and, unless it is free, `weight` |
| `centerline` | Only for the two loft types that have one; in the rail form |
| `first_condition`, `last_condition` | `kFreeLoftCondition`, `kTangentLoftCondition`, `kSmoothLoftCondition`, `kDirectionLoftCondition`, `kSharpPointLoftCondition`, or `kTangentToPlaneLoftCondition` |
| `first_angle_deg`, `first_weight`, `first_direction_reversed` | Only for an end that isn't free; the same with `last_` |
| `first_tangent_plane`, `last_tangent_plane` | `{"point": [x, y, z], "normal": [x, y, z]}`, only for `kTangentToPlaneLoftCondition` |
| `map_curves` | `[{"points": [...]}]`, one point for each section, in section order; `[]` when Inventor lists none |
| `result` | The bodies the loft made or changed: `solid`, `volume_mm3` (solids only), and `area_mm2` |
| `result_note` | Why there is no `result` |

Sections and rails have these forms:

- `{"sketch": id}`: the whole sketch. A section has this form only when one closed
  loop uses every curve of the sketch, uncut. Construction curves don't count.
- `{"sketch": id, "profiles": [...]}`: part of a sketch. A section lists its regions,
  each as `{"point": [x, y]}` inside the region in sketch millimeters, or as
  `{"loops": [...]}`, as on any other feature. A rail lists `{"curves": [...]}` in
  connected order.
- `{"point": [x, y, z]}`: a point section in model millimeters. A corner of the body is
  given where it was just before the loft.
- `{"face": {"plane": ..., "lines": [...], "arcs": [...], "circles": [...]}}`: a flat face
  of the body, only on a refused loft. It holds every curve around the face as it was just
  before the loft, with those around its holes, in the form a sketch has. It isn't in the
  timeline. An exported loft has the sketch of the outline instead, as `{"sketch": id}`.

These aren't written, and are named in `unread`: sections from edges, curved faces, faces
with an edge that isn't a line, an arc, or a circle, or 3D sketches; faces of a suppressed
loft; rails from edges or 3D sketches; and the placed sections of an area graph loft.

A `sketch` is always one the export already has: reading these values adds, changes, and
renumbers nothing. An exported loft has the sketches of its sections and rails. A refused
loft puts the sketches of its section profiles and of the rails it can read in full in the
timeline. The center line's sketch is there only when something else put it there.
Any section, rail, or center line that needs another sketch is named in `unread`. The same
goes for a sketch that reads differently from the exported one (a reversed or trimmed
spline can do this). A section and a rail then stay as `{}`. There is no `centerline`
then, and a map point has no `sketch` and no `curve`.

A map point has `point` in model millimeters. When it lies on a sketch curve it also has
`sketch`, `curve`, and `position`, the fraction of the curve's length from 0 to 1 as
Inventor gives it. The API reference doesn't say from which end Inventor counts, and the
exported arc can run the other way, so use `point` to settle the direction, as the
exporter does for `connectors`. An
empty `map_curves` doesn't reveal the mapping Inventor chose by itself.

Inventor's enum gives `kAngleLoftCondition` and `kDirectionLoftCondition` the same value;
the second name is always written. The reference doesn't say which conditions use the
angle, the weight, or the direction. All three are read for every end that isn't free,
and one that can't be read is a gap. This can refuse a loft that doesn't need the
value; relax it only after a check in Inventor.

`result` needs the loft to be the last active feature. Later features can change the same
bodies, and measuring it would mean moving the end of part, which source values never do.
(A face or corner section is read while the loft itself is read, not for these values.) Then `result_note`
names the next feature. This isn't in `unread`, because nothing needed to rebuild the
loft is missing. After a join or cut, `result` measures the whole body, not only the loft.

### API members

Only members in the Inventor 2024 API reference are read. The pages are under
`https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/`, and the code names the
page beside each read. The main ones are `LoftDefinition.htm`,
`LoftFeatures_CreateLoftDefinition.htm`, `LoftRail.htm`, `MapPointCurve_GetPosition.htm`,
`MapPointCurve_GetPositionPoint.htm`, `LoftFeature_SurfaceBodies.htm`, and `UOM_Overview.htm`.

`FirstSectionAngle` and `FirstSectionImpact` are documented only as Variant. A parameter or a
number is taken in database units (radians for an angle); text is a gap. `Impact` is the
API's name for the weight.

### Not tried in Inventor

The tests use stand-ins for these members. Still to check in Inventor: that each member can
be read from a real loft, `GetPosition` with its two outputs, what the angle
member returns under each condition, and the same for the weight, whether a rail comes back as a `Profile` or a `Path`, and
whether `MapPointCurves` is empty for automatic mapping.

The lofts with points, faces, center lines, and tangent ends add these assumptions:

- A full round edge gives a `Circle` with `Center`, `Normal`, and `Radius`.
- `Sections` of a loft whose face was consumed still gives an object whose type can be told
  in the finished part, and the live face once the end of part stands before the loft.
- A free or sharp end at a point is a plain tip, and the default weight is 1.
- `PartComponentDefinition.Sketches` lists every flat sketch by name.
- `Edge.Faces` gives the starting face itself, so that `Equals` finds it.

This macro only reads. Select the loft in the browser of a made-up part, once with a round
face as its first section and a tangent end, and run it. Then drag the end of part to just above
the loft and run `LoftFaces` on the face that was the section:

```vb
Sub LoftFacts()
    Dim f As Object, d As Object, i As Long
    Set f = ThisApplication.ActiveDocument.SelectSet.Item(1)
    Set d = f.Definition
    Debug.Print "type"; d.LoftType; "closed"; d.Closed
    For i = 1 To d.Sections.Count
        Debug.Print "section"; i; d.Sections.Item(i).Type; TypeName(d.Sections.Item(i))
    Next
    Debug.Print "first"; d.FirstSectionCondition; TypeName(d.FirstSectionImpact)
    If IsObject(d.FirstSectionImpact) Then Debug.Print "weight"; d.FirstSectionImpact.Value Else Debug.Print "weight"; d.FirstSectionImpact
    Debug.Print "reversed"; d.FirstSectionDirectionReversed
    Debug.Print "maps"; (d.MapPointCurves Is Nothing)
    Debug.Print "sketches"; ThisApplication.ActiveDocument.ComponentDefinition.Sketches.Count
End Sub

Sub LoftFaces()
    Dim face As Object, e As Object, side As Object
    Set face = ThisApplication.ActiveDocument.SelectSet.Item(1)
    For Each e In face.Edges
        Debug.Print TypeName(e.Geometry); e.Faces.Count
        If TypeName(e.Geometry) = "Circle" Then Debug.Print e.Geometry.Radius; e.Geometry.Normal.Z; e.Geometry.Center.Z
        For Each side In e.Faces
            Debug.Print "  same face"; (side Is face)
        Next
    Next
End Sub
```

Also open: whether `MapPointCurves` can be null for a loft that has a mapping. Null counts as "none" here. It does when a loft is rebuilt, too.
