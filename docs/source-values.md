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

Refused refolds record `bends` in selection order, using each bend's Inventor
`InternalName` as `name`, and `stationary_face` as a point in millimeters from
`StationaryFace.PointOnFace`. The feature's `Bends` collection is read by index.
An unread bend name is absent with its own `unread` diagnostic; no identifier is
invented. A failure in either selection or face does not prevent the other read.
A live Inventor 2016 check must confirm these member paths, the bend identifiers,
the sketch ID's timeline entry, and the face point on the synthetic recipe part.
