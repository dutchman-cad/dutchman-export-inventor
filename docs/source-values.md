# Source values on refused features

An `unsupported` timeline entry may include `source_values`. Its existing kind,
source type, and reason keep their meaning. `replayable` is always `false`:
these observations do not describe an operation that can be rebuilt.

When the finished shape of a part replaces its history (see
[stored shapes](inventor-stored-shape.md)), the former timeline, with these values,
is in the model's `replaced_timeline`.

Lengths are in millimeters and angles are in degrees. Enum values retain Inventor
names. Sketch references use the model's sketch and curve IDs in source order.
Edges record a point on the edge and straight edge endpoints in millimeters.
Sections and rails retain their order. Each read is independent; missing values
appear in `unread` as `field: why`. No value is guessed. Nested
collections can have their own unread fields, except in a loft.

The schema allows this extra property. The emitter and validator use the existing
unsupported entry and ignore these observations. Shared schema and emitter files
are unchanged. Source values never turn a refused feature into a supported one.

A loft has these values even when it is exported, and lists every gap in its one
top-level `unread`. See [Inventor loft section mapping](inventor-loft-mapping.md#source-values).
A refused loft keeps all of these, whatever it was refused for:

| Refused for | Kept in |
| --- | --- |
| A closed loft | `closed` |
| An end condition | `first_condition`, `first_angle_deg`, `first_weight`, `first_direction_reversed`, `first_tangent_plane`, and the same with `last_` |
| A rail condition | `condition` and `weight` of the entry in `rails` |
| A center line | `centerline`, when its sketch is in the export |
| A flat face as a section, also one with a hole | the entry in `sections`, as `face`: its plane and all curves around it, as they were just before the loft |
| A point or a corner of the body as a section | the entry in `sections`, as `point` |
| A map point | the entry in `map_curves` |

These have no form yet and are only named in `unread`: a section from edges, a curved face,
or a face with a free-form edge; a center line whose sketch the export doesn't have; and the
section sizes of an area loft.

A refused mirror records its plane, its compute type, and the mirrored features; see
[Inventor mirrors](inventor-mirrors.md#what-a-refused-mirror-keeps).

A refused loft puts its section and rail sketches in the timeline, and a refused
contour flange or cut its profile sketch, just before its own entry. The emitter builds
those sketches like any other. Beyond these, reading source values never adds, changes, or
renumbers a sketch. A value that needs a sketch the export doesn't have, or one that
reads differently from the export's, is listed in `unread` instead.

Reading these values never moves the end of part. A loft's faces and corners were already
read when the loft itself was, with the end of part just before it. A refused edge flange lists its
edges only when the flange reader had already read all of them; otherwise `unread`
says why they are missing.

A refused edge flange or contour flange can leave a relief setting to the part's
sheet-metal style. Inventor then only says `kDefaultBendReliefShape`,
`kDefaultCornerReliefShape`, or `Default`. That field stays as it is, and a second
one gives the active style's own value:

| Setting | Added when it says "default" | Read from the style |
|---|---|---|
| `bend_relief_shape` | `bend_relief_shape_resolved` | `BendReliefShape` |
| `corner_relief_shape` | `corner_relief_shape_resolved` | `CornerReliefShape` |
| `relief_width` | `relief_width_resolved` | `BendReliefWidth` |
| `relief_depth` | `relief_depth_resolved` | `BendReliefDepth` |
| `corner_relief_size` | `corner_relief_size_resolved` | `CornerReliefSize` |
| `relief_remnant` | `relief_remnant_resolved` | `MinimumRemnant` |

An explicit setting never gets a second field. A style value that is itself a
default, or can't be read, is listed in `unread` under the `_resolved` name.

The style is the part's
[`ActiveSheetMetalStyle`](https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/SheetMetalComponentDefinition_ActiveSheetMetalStyle.htm).
Its sizes are documented as
[expressions](https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/SheetMetalStyle_BendReliefWidth.htm),
so [`Parameters.GetValueFromExpression`](https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/Parameters_GetValueFromExpression.htm)
evaluates them. An expression that doesn't state its unit goes to `unread`: the
documentation doesn't say which unit the style means.

A feature's own size is documented only as a
[Variant](https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/BendOptions_BendReliefWidth.htm).
When it holds a parameter or a number, that is already the evaluated value, and no
second field is written. When it holds the text `Default`, the size itself stays in
`unread`, as before, and the second field gives the style's value.

None of this has been tried in Inventor. A live check must confirm what a default
size returns there. Mirrored and patterned features are unchanged.

Refused sheet-metal cuts record `profile_sketch_name` and `profile_sketch` (the
model sketch ID), `profiles`, `extent_kind`, `distance_mm`, `direction`,
`normal_flipped`, and `across_bends`.
The profile comes from `Definition.Profile.Parent`; the sketch is added to the
model through the usual sketch reader. Extent kind comes from
`Definition.ExtentType`, distance from `Definition.Extent.Distance.Value`, and
direction from `Definition.Extent.Direction`. `Definition.CutAcrossBends` is
recorded only when readable as a boolean: absent means unknown, with a reason
in `unread`; false is a known value. These are observations, not verified replay
semantics. An unavailable distance for a non-distance extent stays absent.

`profiles` lists the regions the cut uses, and only those, so a sketch with several
regions needs no guess. It is read and written exactly like the `profiles` of an
exported extrusion. Each region has one of these:

- `loops`: the curve IDs around it, in `profile_sketch`. `outer` is `false` for a
  loop that bounds a hole. `reversed` lists the splines the loop runs along backward;
  see [inventor-sketch-nurbs.md](inventor-sketch-nurbs.md).
- `point`: a point inside it in sketch coordinates, in millimeters. It is used when
  whole curves don't bound the region, such as half of a rectangle split by a line.

A profile that an extrusion could not export, such as an open one, is named in
`unread`. The same goes for a profile whose curves aren't those of the exported
`profile_sketch`. An exported extrusion would turn a reversed spline there and add a
trimmed one; a refused cut does neither. The other values stay.

## Which way a cut or contour flange goes

`direction` of a cut and `width_direction` of a contour flange are Inventor's own
names. Inventor's positive direction is the normal of the sketch's plane. It can
point against the normal of the exported sketch, which is `x_dir` cross `y_dir`.
`normal_flipped` is `true` when it does. Both kinds of refused feature record it:

| Inventor's name | `normal_flipped` is `false` | `normal_flipped` is `true` |
| --- | --- | --- |
| `kPositiveExtentDirection` | along `x_dir` cross `y_dir` | against it |
| `kNegativeExtentDirection` | against it | along it |
| `kSymmetricExtentDirection` | both ways | both ways |

It comes from the same check that corrects the direction of exported extrusions. The
raw names are not corrected. When `normal_flipped` is absent, the direction in the
model is unknown; `unread` says why. A file from an earlier version has neither
`profiles` nor `normal_flipped`, and gives the same script as before.

A cut made on an unfolded sheet is read in the finished part, after any refold. That
its sketch still has the same frame there, and that Inventor's direction names mean the
same for a cut as for an extrusion, has not been tried in Inventor.

## Refused unfolds and refolds

Refused unfolds and refolds record the same values: `bends` and `stationary_face`.
This covers every refusal, also "Bends selection not supported yet" and
"unfold/refold of selected bends".

`stationary_face` is a point in millimeters from `StationaryFace.PointOnFace`, read
in the finished part. Inventor returns no face when a later feature consumed it;
`unread` then says so. A failure in either selection or face does not prevent the
other read.

`bends` lists the feature's `Bends` collection by index, in Inventor's order.

- **All bends.** Inventor documents `Bends` as the bends this feature unfolded or
  refolded, and leaving out the selection as choosing all of them. So every bend is
  expected in the list when the person chose all bends. This has not been tried in
  Inventor. Nothing in the values says whether the person chose all bends or picked
  each one.
- **Empty list.** `[]` means that Inventor listed no bends. It does not mean all
  bends, and the exporter doesn't fill the list.
- **A later refold** can empty an unfold's list. Its bends are then the ones the
  unfold's own read saw while the end of part was moved.

Each bend has these values, each read on its own:

| Key | Meaning |
| --- | --- |
| `name` | Inventor's `InternalName` for the bend. The documented `Bend` page doesn't list this member, so it can be unread. Find a bend by its geometry instead. |
| `positions_from` | The state of the part that `flat`, `axis`, and the edges describe; see below. |
| `matched_by_position` | Present (`true`) only when the selected bend was not found again before the unfold, and the bend at the same place in the part's bend list was read instead. |
| `flat` | Whether the bend is flat in that state. |
| `axis` | A `point` on the bend's axis in millimeters and its `direction`. The point can be anywhere along the axis. A flat bend has no axis. |
| `front_edges`, `back_edges` | The `start` and `end`, in millimeters, of the straight edges where the bend's front or back faces meet a flat face without a kink. A cut can split a bend line into several edges. |
| `angle_deg` | The angle the sheet turns through; a sheet that isn't bent has 0. |
| `inner_radius_mm` | The smaller of the two radii of the bend's faces. |

`positions_from` is one of these:

- `before_feature`: the bends as they are when the feature runs. An unfold's bends
  are still folded there; a refold's bends are flat.
- `after_feature`: just after an unfold whose selection could not be read.
- `finished_part`: the finished part. Its bends can stand somewhere else than when
  the feature ran.

The end of part is never moved for these values. They come from before or just after
the feature only when the exporter had already moved it to read the feature itself.
A refusal before that point, such as an unreadable selection that no later refold
emptied, gives the finished part's positions.

An angle or inner radius that isn't readable in that state is read from the same
bend in the finished part. This is how a refold gets both, since a flat bend shows
neither. When a bend is flat in both, they stay in `unread`.

A `Bend` has no angle, radius, or axis of its own in Inventor's documentation. They
are measured on the cylinders of its front and back faces. The angle needs exactly
two bend lines, and the inner radius needs both sides. A cone, or a bend that runs
into another curved face, leaves the values it can't give in `unread`.

## Edge flanges and contour flanges

Both kinds of refused flange record these settings:

| Key | Value |
| --- | --- |
| `definition` | `read` when the feature's definition could be read |
| `bend_radius`, `thickness` | the bend radius and the sheet thickness in millimeters |
| `k_factor` | only for a linear unfold rule |
| `miter_gap`, `auto_miter` | the miter gap in millimeters, and whether mitering is automatic |
| `corner_relief_shape`, `corner_relief_size` | the corner relief: Inventor's name, and the size in millimeters |
| `bend_relief_shape` | Inventor's name for the bend relief |
| `relief_width`, `relief_depth`, `relief_remnant` | the bend relief's sizes in millimeters |
| `edges` | `point`, `start`, and `end` of each attachment edge in model millimeters |

An edge flange adds these:

| Key | Value |
| --- | --- |
| `height_mm`, `angle_deg` | the flange's height and angle |
| `position`, `height_from` | Inventor's names for the bend position and for where the height is measured from |
| `flip` | the side the flange goes to, as in `sheet_flange` |

## Contour flanges

A refused contour flange also records these values:

| Key | Value |
| --- | --- |
| `distance_mm`, `width_direction` | the width of the whole feature when it is a distance, and [which way it goes](#which-way-a-cut-or-contour-flange-goes) |
| `path` | the profile `sketch` ID and its `curves` in path order |
| `thickness_side` | `left`, `right`, or `centered`; [exact definition](inventor-contour-flange.md#thickness-side) |
| `width_extent` | the width of the whole feature |
| `edge_width_extents` | the width at each edge, in the order of `edges`; `override` says whether it differs from the whole feature's |
| `relief` | the bend relief that applies, with the sheet style's values where the flange says "default" |

`bend_relief_shape`, `relief_width`, `relief_depth`, and `relief_remnant` stay what
the flange itself says, so a size left at "default" is unread there.
`relief` is unread when a size it needs doesn't state its unit.

A width extent has a `type`, which is Inventor's name, and that type's values:

| `type` | Values |
| --- | --- |
| `kDistanceExtent` | `distance_mm`, `direction`; for the whole feature also `asymmetric` and, if true, `distance_two_mm` |
| `kEdgeWidthExtent` | none: the whole edge |
| `kCenteredWidthExtent` | `width_mm` |
| `kOffsetWidthExtent` | `offset_one_mm`, `offset_one_from`, `offset_two_mm`, `offset_two_from` |
| `kWidthOffsetWidthExtent` | `width_mm`, `offset_mm`, `offset_from`, `positive_direction` |
| `kFromToWidthExtent` | `from`, `to` |

The entities (`offset_from`, `from`, and so on) are a `point`, or a `plane` with a
`point` on it and its `normal`. A positive `direction` follows Inventor's sketch
normal. Inventor's reference doesn't say which side `positive_direction` means, so
it is kept as read. `asymmetric` exists since Inventor 2023; before that it is
listed in `unread`. An attachment edge that can't be read keeps its place in the
list and carries its own `unread`.

A contour flange that replays carries `source_values` too. It holds only
`thickness_side` and `unread`. It has no `replayable` key there, and the script for
SolidCraft is the same with and without it.

## A face that joins an existing sheet

Only the refusal of a face on an existing sheet has these values. A first face has
none. The status and the refusal text are the same as before.

| Key | Meaning |
| --- | --- |
| `operation` | Inventor's name for the operation: joined to the sheet, or a new body |
| `sketch` | ID of the sketch record, as in `sheet_face` |
| `sketch_record` | The sketch itself, when the timeline doesn't have it |
| `profiles`, `thickness_mm`, `flip` | As in `sheet_face` |
| `bend` | The bend Inventor made to join the face |

`sketch` is the ID of a timeline sketch when an earlier feature already exported the
very same record. Otherwise the record is in `sketch_record`, with the same ID.
It isn't added to the timeline, because SolidCraft would then show another sketch.

A face without `bend`, and without a line for it in `unread`, is a flat tab: Inventor
says it has no bend feature. `bend` has its own `unread` and these keys:

| Key | Meaning |
| --- | --- |
| `feature` | Name of the bend feature that belongs to the face |
| `radius_mm` | `BendDefinition.BendRadius` |
| `k_factor` | Only for a linear unfold rule; otherwise `unread` names the rule |
| `edge` | `start` and `end` of the edge the bend starts from, on the sheet before this face |
| `relief_shape`, `relief_width_mm`, `relief_depth_mm` | Bend relief; the shape has Inventor's name |
| `from_active_style` | The relief keys that the bend leaves to the style, read from the active sheet-metal style |

**`edge` is always in `unread` for now.** `BendDefinition.Edges` doesn't say which
state of the sheet its edges belong to. The sheet as it was before the face can only
be seen by moving the end of part, and reading these values never does that. No other
edge is recorded in its place.

A radius or relief size that Inventor gives as an expression without a unit goes to
`unread`: the documentation doesn't say which unit it means.

The API pages are named next to the code, in `JoinedFaceValues`. None of this has been
tried in Inventor. A live check must answer three questions: does a flat tab have no `BendFeature`, can
the bend settings be read, and what does `BendDefinition.Edges` hold?

## What a live check must confirm

For cuts, unfolds, and refolds, a live Inventor check must confirm the member paths,
the bend identifiers, the face point, the bend geometry, the sketch ID's timeline
entry, and the chosen regions. It must also confirm the direction of refused cuts and
of refused contour flanges. The other sections name their own open points.
