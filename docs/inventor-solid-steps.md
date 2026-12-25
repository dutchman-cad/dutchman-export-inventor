# Inventor's solid and surface steps in SolidCraft

For each option: whether SolidCraft's command means the same. "Measured" means that the exporter compares the
finished faces before and after the step, and exports it only when they show the expected change. A step that is
refused doesn't cost the part its shape: the finished shape is kept instead of the steps.

None of this has been tried in Inventor yet. The facts that are still open are listed at the end of each part.

## Sweep (`solid.sweep`)

| Inventor | SolidCraft | Same meaning? |
| --- | --- | --- |
| Path of sketch lines, arcs, and circles | `path` | Yes |
| Path of 3D sketch lines and arcs, or of straight and round model edges | `path`, each curve in a flat sketch of its own | Yes; the edge isn't followed when it changes |
| Path of splines or other edges | - | No, refused |
| Follow path | `orientation: perpendicular` | Yes |
| Fixed (parallel to the original profile) | `orientation: parallel` | Yes |
| Twist angle | `twist`, right-handed along the path | Measured, along one straight line and square to the profile. Refused when the finished end looks the same turned either way |
| Taper angle | none; `scale` sets the size at the end | Only for one circle around a straight line, where both give the same cone; measured |
| Guide rail, scaling in X and Y | `rails` with `rail_fit: scale` | Measured, for one straight rail in a plane with a straight path |
| Guide rail, scaling in X | `rails` with `rail_fit: stretch` | Measured, as above |
| Guide rail without scaling | - | No, refused |
| Guide surface | none | Only a flat face with the whole path at one height over it: that is a plain sweep |
| New body, join, cut, intersect | `operation` | Yes; join, cut, and intersect only in a part with one solid |
| Surface | - | Refused |

Open: whether `PathEntity.SketchEntity` gives the model edge, or is empty with the curve in `PathEntity.Curve`; the
names of the guide sweep types; whether `TwistAngle` and `TaperAngle` can be read on a sweep with a guide surface.

## Coil (`solid.coil`)

| Inventor | SolidCraft | Same meaning? |
| --- | --- | --- |
| Pitch and revolution | `pitch`, `revolutions` | Yes |
| Revolution and height | `pitch` = height / revolutions | Yes |
| Pitch and height | `revolutions` = height / pitch | Yes |
| Spiral (no height) | - | No, refused: SolidCraft's coil always climbs |
| Profile: one closed section of any shape without holes | `sketch`, `profiles` | Yes, when its plane contains the axis; refused otherwise |
| Axis, axis direction, rotation | `axis`, `reversed`, `clockwise` | Yes |
| Taper | - | No, refused |
| Flat start or end, with its transition and flat angle | - | No, refused |

The winding is measured on the finished faces, because a left-handed coil has the volume, area, and center of a
right-handed one. Only where they don't tell it is `ClockwiseRotation` passed on as it reads.

Open: the sense of `ClockwiseRotation` for a coil whose faces don't tell its winding.

## Rib and web (`solid.rib`, `solid.web`)

| Inventor | SolidCraft | Same meaning? |
| --- | --- | --- |
| Parallel to the sketch plane | `direction: in_plane` | Yes |
| Normal to the sketch plane | `direction: normal` | Yes |
| One path of connected lines and arcs | `solid.rib` | Yes |
| Several separate curves | `solid.web`, a wall for each | Yes; several paths of more than one curve are refused |
| Thickness, both sides | `thickness` | Yes, always centered; measured |
| Thickness, one side | - | No, refused. `symmetric` and `flip` mean the growth, not the thickness |
| To next, finite | no `depth`, `depth` | Yes |
| Extend profile, parallel to the sketch | `extend` | Yes |
| Extend profile, normal to the sketch | - | No, refused: SolidCraft ignores `extend` there |
| Draft, held at the top or at the root | `draft`, `pull`, and the thickness at the sketch's plane | Measured on walls along lines. Refused along arcs, and when the rib's ends lean too |
| Bosses | - | No, refused; seen by their round faces |

Before this, a thickness on both sides was exported as growth to both sides, which is another rib.

Open: which way SolidCraft grows a rib is found from the bodies around it, not stated; the volume check after the
export shows a rib on the wrong side.

## Shell (`solid.shell`)

| Inventor | SolidCraft | Same meaning? |
| --- | --- | --- |
| Inside, outside, both sides | `direction: inside`, `outside`, `both` | Yes |
| Removed faces | `faces`, each as picked (`tangent_chain: false`) | Yes |
| No removed face | `faces: []`, a closed hollow | Yes |
| Unique thickness of flat faces, thicker than the shell | none; the shell, then `solid.offset_face` on each such wall | Yes for inside and outside; measured |
| Unique thickness that is thinner, on round faces, or with both sides | - | No, refused |

Open: `ShellDefinition.FaceSetItem(i)` gives a set with `Thickness` and with `Faces` or `InputFaces`.

## Face draft (`solid.draft`)

Nothing of Inventor's own inputs is needed: the walls before and after the draft give the neutral plane, the pull
direction, and the angle. Exactly one draft has to explain all changed walls.

| Inventor | SolidCraft | Same meaning? |
| --- | --- | --- |
| Fixed plane, with pull direction and angle | `neutral`, `pull`, `angle` | Measured, for flat walls square to the plane |
| Fixed edge, all edges in one plane | the same; the plane is the one through the edges | Measured, as above |
| Fixed edge, edges at several heights | - | No, refused |
| Parting line, symmetric, or two angles | `solid.parting_draft` takes all walls only | No, refused: seen by the split walls |
| Round walls, walls that already leaned | - | No, refused |

## Thicken and offset (`solid.offset_face`, `surface.offset`, `surface.thicken`)

| Inventor | SolidCraft | Same meaning? |
| --- | --- | --- |
| Join outward, or cut inward, from faces of a solid | `solid.offset_face`, positive or negative | Yes |
| Join inward, cut outward, or intersect | - | No, refused |
| New body from one face of a solid | a surface copy, then `surface.thicken` | Yes; the solid needs a name that an exported step gave it, or is the only step's result |
| New body from several faces | - | Refused: the corners between them aren't established |
| One face of a solid as an offset surface | `surface.offset`, with `chain: false` | Yes; the side is measured for flat faces |
| Several faces as an offset surface | - | Refused: how they meet at their edges isn't established |
| A whole surface body, to both sides | `surface.thicken` with `symmetric` | Yes |
| A surface body to one side, or only some of its faces | - | Refused: which side is the surface's normal in the rebuilt one isn't established |
| Automatic face chain, automatic blending | - | No, refused; a chain is harmless when every face is chosen already |

Open: which side `Direction` positive is on for a surface body; whether `PartFeature.SurfaceBodies` lists the new
surface of a thicken, which gives it the name that later steps use.

## Split, combine, and move bodies

| Inventor | SolidCraft | Same meaning? |
| --- | --- | --- |
| Split a solid by a work plane | `solid.split_body` with `plane` | Yes. With known body names, a point tells which piece keeps the name |
| Split a solid by a whole surface body | `tool` with `tool_sheet: body` | Yes, when an exported step named the surface; the surface isn't extended |
| Trim: split and remove one side | `solid.split_body`, then `solid.remove` | Yes; the kept side is measured |
| Split all faces, by a work plane or a sketch | `solid.split_face` | Yes, in a part with one solid |
| Split chosen faces | the same | Measured: the faces that come apart |
| Split by a face or a sketch of a solid | - | Refused |
| Combine: join, cut, intersect, with or without keeping the tools | `solid.combine` | Yes, when exported steps named all the solids; the kept tools are checked |
| Move bodies: free, along a ray, about a line, or several of these | `solid.move` with one `matrix` | Measured from the corners and faces |
| Copy object | - | Refused: it isn't established which exported body it follows |

A body has a known name when the step that made it is exported and Inventor lists one new body for it.

Open: `CombineFeature` gives `BaseBody`, `ToolBodies`, and `KeepToolBodies`; the splitting tool comes back as a
`WorkSurface` or a `SurfaceBody`; Inventor extends a tool surface that ends inside the solid or refuses it (SolidCraft
refuses it, so it can't give a wrong shape).

## Moved, replaced, and deleted faces, and direct edits

The features' own inputs aren't used. The exporter compares the faces of the solids before and after the step, so a
move by distance, by a point pair, or freely comes out the same.

| Inventor | SolidCraft | Same meaning? |
| --- | --- | --- |
| Move flat faces so that they stay parallel | `solid.offset_face`, one step for each distance | Measured. Moving a face along itself changes nothing |
| Tilt one flat face by less than 90 degrees | `solid.transform_face` with `axis`, `origin`, `angle` | Measured |
| Tilt several faces | - | No, refused |
| Change the size of one hole or pin | `solid.offset_face`; the sign from whether material is added | Measured |
| Shift one hole or pin sideways | `solid.transform_face` with `translate` | Measured, when its wall is one face |
| Move round and flat faces together, cones, spheres, and others | - | No, refused |
| Move faces past others that look the same way | - | Refused: which went where isn't established |
| Replace flat faces by one plane | `solid.offset_face`, or `solid.transform_face` for one tilted face | Measured; refused when they end in a plane the part already has |
| Delete faces with heal | `face.delete` with `heal: true` | Measured: no new surface, and nothing left of the deleted ones |
| Delete faces without heal, or a part of a surface | - | No, refused |
| Direct edit: move or rotate a whole solid | `solid.move` | Measured |
| Direct edit: scale a solid evenly | `solid.scale` | Measured; needs a known body name |
| Direct edit: scale by different factors | - | Only where it comes out as moved flat faces; refused otherwise |
| Several different edits in one direct edit | - | Refused, unless they are moves of flat faces |

Open: the type name `DirectEditFeature`.

## Surfaces

Patch, stitch, trim, extend, and sculpt are worked out from the bodies before and after the step, not from the
features' own inputs. Each needs the names of the surfaces it works on, which exported steps give.

| Inventor | SolidCraft | Same meaning? |
| --- | --- | --- |
| Extrude as a surface, by one or two distances | `surface.extrude` | Yes, for one chain of whole lines, arcs, or circles; taper and other extents are refused |
| Revolve as a surface, full or by angles | `surface.revolve` | Yes, as above; the axis is a line of the same sketch |
| Boundary patch, flat | `surface.patch` | Measured: its outline is found on a named body's edges or in one flat sketch |
| Boundary patch, curved, or with tangency | - | Refused: the shape between the edges differs |
| Stitch | `surface.stitch` | Measured. Every edge that is closed has to lie exactly on another; a gap closed by the tolerance is refused |
| Trim, by any tool that makes a straight cut | `surface.trim` with `plane` | Measured from the new edges |
| Trim, along a curve or around a corner | - | No, refused |
| Extend by a distance or to something, straight out | `surface.extend`, natural | Measured: edges go out square to themselves, and the ones beside them only get longer |
| Extend at a slant or around corners | - | Refused: how the neighbors are turned differs |
| Sculpt: new solid from surfaces that end at each other | `surface.stitch` | Measured |
| Sculpt: surfaces that cross, or a change to a solid | - | Refused: SolidCraft's boundary fill takes only closed solids |

Open: the type names `TrimFeature` and `ExtendFeature`; `PartFeature.SurfaceBodies` on patches and revolutions;
which side a revolved surface turns to, which is taken to be the same as for a solid.
