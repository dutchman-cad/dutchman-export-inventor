# Source values on refused features

An `unsupported` timeline entry may include `source_values`. Its existing kind,
source type, and reason keep their meaning. `replayable` is always `false`:
these observations do not describe an operation that can be rebuilt.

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
