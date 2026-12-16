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
just before its own entry. That way, every sketch or curve ID in the values resolves. The emitter builds
those sketches like any other.

Reading these values never moves the end of part. A refused edge flange lists its
edges only when the flange reader had already read all of them; otherwise `unread`
says why they are missing.
