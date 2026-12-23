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

The API pages are named next to the code, in `JoinedFaceValues`. None of this has been
tried in Inventor. A live check must answer three questions: does a flat tab have no `BendFeature`, can
the bend settings be read, and what does `BendDefinition.Edges` hold?

## Refolds

Refused refolds record `bends` in selection order, using each bend's Inventor
`InternalName` as `name`, and `stationary_face` as a point in millimeters from
`StationaryFace.PointOnFace`. The feature's `Bends` collection is read by index.
An unread bend name is absent with its own `unread` diagnostic; no identifier is
invented. A failure in either selection or face does not prevent the other read.
A live Inventor 2016 check must confirm these member paths, the bend identifiers,
the sketch ID's timeline entry, and the face point on the synthetic recipe part.
