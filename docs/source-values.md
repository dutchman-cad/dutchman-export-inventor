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

## Contour flanges

A refused contour flange records these values besides the bend, corner, and
K-factor settings it shares with edge flanges:

| Key | Value |
| --- | --- |
| `path` | the profile `sketch` ID and its `curves` in path order |
| `thickness_side` | `left`, `right`, or `centered`; [exact definition](inventor-contour-flange.md#thickness-side) |
| `width_extent` | the width of the whole feature |
| `edges` | `point`, `start`, and `end` of each attachment edge in model millimeters |
| `edge_width_extents` | the width at each edge, in the order of `edges`; `override` says whether it differs from the whole feature's |
| `relief` | the bend relief that applies, with the sheet style's values where the flange says "default" |
| `miter_gap`, `auto_miter` | the miter gap in millimeters, and whether mitering is automatic |

`bend_relief_shape`, `relief_width`, `relief_depth`, and `relief_remnant` stay what
the flange itself says, so a size left at "default" is unread there.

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
`thickness_side` and `unread`. It has no `replayable` key there, and the script for SolidCraft
is the same with and without it.
