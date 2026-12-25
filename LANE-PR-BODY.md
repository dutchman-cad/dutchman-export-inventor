## What changes for you

More Inventor parts arrive in SolidCraft with their steps, so you can edit them there. Before, one of these steps was enough to bring in only the finished shape.

| Step | Now exported |
| --- | --- |
| Sweep | along model edges too; twist, taper, and a guide rail on straight paths; a flat guide surface |
| Coil | any one closed section, with the right winding |
| Rib and web | normal to the sketch, several walls, and draft |
| Shell | thicker single flat walls, and hollows without an open face |
| Face draft | flat walls about one plane |
| Thicken and offset | one face as a surface, whole surfaces to both sides, and named solids in parts with several |
| Split, combine, move bodies | splits by a surface, chosen faces, parts with several solids, combine, and moved or turned solids |
| Face edits and direct edits | moved, tilted, resized, replaced, and deleted faces; moved or evenly scaled solids |
| Surfaces | extruded, revolved, flat patches, stitches, straight trims and extensions, and simple sculpted solids |

A fix along the way: a rib thickened to both sides was exported as one that grows to both sides, which is another shape.

## What is still refused

Coils with taper, flat ends, or as a spiral; ribs with bosses or thickened to one side; drafts with a parting line; curved patches; trims along curves; tilting several faces at once; copied objects. The notes name the step and the reason, and the part keeps its finished shape. `docs/inventor-solid-steps.md` has the full list.

## Before this is released

- Nothing here has been built or run: not the add-in, not the tests, and not in Inventor.
- The model schema and the script writer have new fields that the Fusion exporter's copy doesn't have: sweep `end_scale`, `rails`, and `rail_fit`; coil `axis` as origin and direction; rib and web `draft_deg` and `pull`; `delete_faces.body`; and the step `surface_offset`. The check that both copies agree reports this until they are carried over.
