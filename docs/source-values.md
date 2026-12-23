# Source values on refused features

An `unsupported` timeline entry may include `source_values`. Its existing kind,
source type, and reason keep their meaning. `replayable` is always `false`:
these observations do not describe an operation that can be rebuilt.

Lengths are in millimeters and angles are in degrees. Enum values retain Inventor
names. Sketch references use the model's sketch and curve IDs in source order.
Edges record a point on the edge and straight edge endpoints in millimeters.
Sections and rails retain their order. Each read is independent; missing values
appear in `unread` as `field: why`. No value is guessed. Nested
collections can have their own unread fields.

The schema allows this extra property. The emitter and validator use the existing
unsupported entry and ignore these observations. Shared schema and emitter files
are unchanged. Source values never turn a refused feature into a supported one.

A refused loft or contour flange also puts the sketches it uses in the timeline,
just before its own entry. The IDs in its values then point to something. The
emitter builds those sketches like any other.

Reading these values never moves the end of part. A refused edge flange lists its
edges only when the flange reader had already read all of them; otherwise `unread`
says why they are missing.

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
  loop that bounds a hole.
- `point`: a point inside it in sketch coordinates, in millimeters. It is used when
  whole curves don't bound the region, such as half of a rectangle split by a line.

A profile that an extrusion could not export, such as an open one, is named in
`unread`. The other values stay.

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

A live Inventor check must confirm these member paths, the bend identifiers, the
face point, and the bend geometry, and also the sketch ID's timeline entry, the
chosen regions, and the direction of refused cuts, and the direction of refused
contour flanges.
