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

`relief_remnant` asks for `BendReliefRemnant`, which the 2024 documentation doesn't
list. Its second field uses the documented
[`MinimumRemnant`](https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/BendOptions_MinimumRemnant.htm).

None of this has been tried in Inventor. A live check must confirm what a default
size returns there. Mirrored and patterned features are unchanged.

Refused sheet-metal cuts record `profile_sketch_name` and `profile_sketch` (the
model sketch ID), `extent_kind`, `distance_mm`, `direction`, and `across_bends`.
The profile comes from `Definition.Profile.Parent`; the sketch is added to the
model through the usual sketch reader. Extent kind comes from
`Definition.ExtentType`, distance from `Definition.Extent.Distance.Value`, and
direction from `Definition.Extent.Direction`. `Definition.CutAcrossBends` is
recorded only when readable as a boolean: absent means unknown, with a reason
in `unread`; false is a known value. These are observations, not verified replay
semantics. An unavailable distance for a non-distance extent stays absent.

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
face point, and the bend geometry, and also the sketch ID's timeline entry of
refused cuts.
