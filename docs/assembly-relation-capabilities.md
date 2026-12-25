# Inventor's assembly relationships in SolidCraft

Every constraint and joint kind of Inventor against SolidCraft's joints and relations. The SolidCraft
side is read from its source: `crates/doc/src/joints.rs` (`JointKind`, `motion`, `flip_of`, `tail`) and
`crates/engine/src/schema/joints.rs`. All kinds below are in 0.61.0 already.

"Freedom" counts what the second part can still do. "Sign" says whether the number shown in
SolidCraft counts the same way as the one in Inventor.

## Constraints

| Inventor | On | SolidCraft | Freedom | Sign |
|---|---|---|---|---|
| Mate, Flush | face, face | `planar` with the gap as `offset` | same (3) | measured, see below |
| Mate, Flush with limits | face, face | `parallel`, the gap as its third value, with limits | same (4) | Inventor's, when the parts show it |
| Mate | axis, axis | `cylindrical` | same (2) | no number |
| Mate | point, point | `ball` | same (3) | no number |
| Mate | face, point | `point_on_plane` with the gap as `offset` | same (5) | measured |
| Mate | face, line or axis | `line_on_plane` with the gap as `offset` | same (4) | measured |
| Mate | line or axis, point | `point_on_line` | same (4) | no number |
| Mate with an offset | two axes, two points, or an axis and a point | none | | named |
| Insert | two round edges | `revolute` with the gap as `offset` | same (1) | measured |
| Insert with limits | two round edges | `cylindrical` with limits on its travel | same (2) | Inventor's, when the parts show it |
| Insert with its rotation locked | two round edges | `rigid` with the gap as `offset` | same (0) | measured |
| Angle, directed or undirected | two directions | `angle` | same (5) | 0 to 180 degrees |
| Angle with a reference vector | two directions | `angle` | same (5) | the reference vector is not kept |
| Angle of 0 or 180 degrees | two directions | `parallel` | same (4) | no number |
| Angle with limits | square to a hinge between the same parts | the hinge's own limits | same | Inventor's, when the parts show it |
| Angle with limits | anything else | none: `angle` holds one angle and has no limits | | named |
| Tangent | plane and cylinder | `line_on_plane` with the radius as `offset` | same (4) | measured |
| Tangent | plane and sphere | `point_on_plane` with the radius as `offset` | same (5) | measured |
| Tangent | any other two surfaces | none | | named |
| Symmetry | two entities and a plane | none: SolidCraft's `center` puts one part midway between two faces of another | | named |
| Transitional | face and a chain of faces | none: `joint.cam` ties the values of two joints by an outline, and does not hold a contact | | named |
| Rotation | two axes | `joint.motion_link` between two hinges | same | not known yet, so named with its ratio and the two joints |
| Rotation-Translation | axis and direction | `joint.motion_link` between a hinge and a slider | same | not known yet, so named with its ratio and the two joints |

A coaxial mate and a face mate square to it on the same two parts are one hinge (`revolute`), as an
Insert is. Any other constraints between two parts come over one by one; SolidCraft adds them up.

## Joints

| Inventor | SolidCraft | Freedom | Sign |
|---|---|---|---|
| Rigid | `rigid` | same (0) | |
| Rotational | `revolute` | same (1) | limits count from where the part stands |
| Slider | `slider` | same (1) | limits count from where the part stands |
| Cylindrical | `cylindrical` | same (2) | limits count from where the part stands |
| Planar | `planar` | same (3) | |
| Ball | `ball` | same (3) | |
| any of them, locked | `rigid` | same (0) | a note names the kind |

Inventor's joints are written with `joint.as_built`: the gap and the flip are already in the placement
of the two parts, so neither can be applied twice.

## Where the numbers come from

A relationship is never written from Inventor's number alone. The exporter measures the gap or the
angle between the two entities as the parts stand, compares it with Inventor's number, and writes
the measured one. Both sides of the joint get frames that already meet, so SolidCraft moves nothing
when it solves the joint. A relationship whose parts don't stand where it says is left out by name.

Limits need a direction as well. When a gap of 5 mm stands at 5 mm, or limits of 0 to 20 mm fit only
one way, the direction is known. At a gap of zero, with limits that aren't symmetric, it isn't: then
the relationship comes over without its limits, and a note gives them.

## Not in SolidCraft

- **Rest position:** SolidCraft has a current value and limits, no position to spring back to. A note
  gives the rest position when the part stands elsewhere.
- **One-sided limits:** SolidCraft's limits have two ends. The relationship is left out by name.
- **Driving:** a driven constraint comes over at its current value; the drive settings don't.
