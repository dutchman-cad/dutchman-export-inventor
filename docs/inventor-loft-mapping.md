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

Implementation review: `ReadLoft` counts all `ProfilePath` entities and calls
`RequireMatchingSectionEdges` before reading rails or `MapPointCurves`.
`ReadLoftConnectors` uses `MapPointCurve.PointCount` and `GetPositionPoint` but
only translates exported line endpoints to curve parameters zero or one.
Interior points and arc parameters have no verified translation. Splitting
curves at those positions would also require proving the resulting loft's
correspondence and interpolation match Inventor, not just its boundary curves.
The shared emitter's `emit_loft_wall` resolves section sketches and forwards
rails and connectors; it does not implement or verify that correspondence.
Its connector passthrough test proves serialization only.

The SolidCraft 0.62 loft schema and executable are not available in this
worktree. The neutral model schema describes section profile selection, not
Inventor's generated splitting. Consequently, acceptance of unequal sections
by SolidCraft 0.62 has not been established here and cannot justify removing
the refusal. No exact unequal-section path is claimed from this code review.
The fake section-count cases cover both count orders and a later mismatch.
Native P11a and P11b replay and shape validation remain required on Inventor.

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
  loop uses every curve of the sketch, uncut. Construction curves don't count. The
  sketch then has no curve that a profile added; see [below](#splines-that-another-profile-turned).
- `{"sketch": id, "profiles": [...]}`: part of a sketch. A section lists its regions,
  each as `{"point": [x, y]}` inside the region in sketch millimeters, or as
  `{"loops": [...]}`, as on any other feature. A rail lists `{"curves": [...]}` in
  connected order, with `reversed` for some splines; see [below](#splines-that-another-profile-turned).
- `{"point": [x, y, z]}`: a point section in model millimeters.

These aren't written, and are named in `unread`: sections from edges, faces, or 3D
sketches; rails from edges or 3D sketches; and the placed sections of an area graph loft.

A `sketch` is always one the export already has: reading these values adds, changes, and
renumbers nothing. An exported loft has the sketches of its sections and rails. A refused
loft puts the sketches of its section profiles and of the rails it can read in full in the
timeline. The center line's sketch is there only when something else put it there.
Any section, rail, or center line that needs another sketch is named in `unread`. The same
goes for a value whose own curves read differently from the exported ones, or aren't
there. The reason names the curve. A section and a rail then stay as `{}`. There is no
`centerline` then, and a map point has no `sketch` and no `curve`.

A map point has `point` in model millimeters. When it lies on a sketch curve it also has
`sketch`, `curve`, and `position`, the fraction of the curve's length from 0 to 1 as
Inventor gives it, or 1 minus that on a turned spline; see
[below](#splines-that-another-profile-turned). The API reference doesn't say from which end
Inventor counts, and the
exported arc can run the other way, so use `point` to settle the direction. An
empty `map_curves` doesn't reveal the mapping Inventor chose by itself.

Inventor's enum gives `kAngleLoftCondition` and `kDirectionLoftCondition` the same value;
the second name is always written. The reference doesn't say which conditions use the
angle, the weight, or the direction. All three are read for every end that isn't free,
and one that can't be read is a gap. This can refuse a loft that doesn't need the
value; relax it only after a check in Inventor.

`result` needs the loft to be the last active feature. Later features can change the same
bodies, and reading source values never moves the end of part. Then `result_note`
names the next feature. This isn't in `unread`, because nothing needed to rebuild the
loft is missing. After a join or cut, `result` measures the whole body, not only the loft.

### Splines that another profile turned

A profile that runs along a spline backward turns the exported record of that spline, and a
profile that uses only a piece of a spline adds the piece to the sketch; see
[inventor-sketch-nurbs.md](inventor-sketch-nurbs.md). The loft's own section can do both.
The loft's values are read from the sketch as Inventor has it. They are compared with the
export curve by curve, not as whole sketches:

- The sketch must lie in the same plane.
- A map point, a rail, a center line, and a section written as `loops` or as a whole sketch
  need only the curves they name. Lines, arcs, and circles must have the same ID and record.
  A spline must have the same points, knots, and weights, whichever way its record runs.
- A section written as a `point` needs every curve that can bound a region, because any of
  them could cut the region. Pieces that a profile added lie on a curve of the sketch and
  don't count.

A value on a turned spline fits the record as it is exported, also when a feature after the
loft turned it:

- `position` of a map point is 1 minus the fraction Inventor gives. The turned record is
  exactly the same curve from its other end.
- `reversed` on a rail or center line lists the turned splines that it runs along from the
  record's last point to its first. The end that meets the curve beside it settles this. A
  rail of one curve has no order, so it counts as running the way the sketch has the curve.
  A spline that no profile turned is never listed: its direction follows from the connected
  order, as before. When the ends don't settle it, as in a loop of two curves, the rail is in
  `unread` with the name of the spline.
- `reversed` in the `loops` of a section works as on any other feature.
- A whole sketch and a `point` state no direction.

A piece that a profile added is an entry in `splines` like any other, so a reader that takes
the whole sketch would take the piece too. When a feature after the loft adds the first
piece, a section, rail, or center line written as the whole sketch gets `profiles`, as if
the piece had been there before. If the direction of a rail can't be told then, the rail is
in `unread` with the name of the spline.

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
member returns under each condition, and the same for the weight, whether a rail comes back as a `Profile` or a `Path`,
whether `MapPointCurves` is empty for automatic mapping, and that a map point on a turned spline
stands at its `position` on the exported record.

Also open: whether `MapPointCurves` can be null for a loft that has a mapping. Null counts as "none" here. It does when a loft is rebuilt, too.
