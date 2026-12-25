# What a sketch brings over

A sketch comes over as it is drawn. Its constraints and dimensions are added only where they
change nothing: SolidCraft has one with the same meaning, it holds where the curves are drawn
(within 1e-6 mm or radians), and it holds something that the ones before it don't. So the
sketch solves in place. This code hasn't run in Inventor or SolidCraft yet.

## Curves

| Inventor | SolidCraft |
| --- | --- |
| Line, arc, circle, point | the same |
| Slot, polygon, rectangle | their lines and arcs, with the constraints they have |
| Ellipse, elliptical arc | an exact spline of degree 2 |
| Spline, control point spline, equation curve | the same curve as an exact spline |
| Construction curve | construction |
| Center line that is construction | center line |
| Other center line | a plain line, with a note, since a center line there never bounds a profile |
| Projected or included curve, cut edge, silhouette | a fixed curve, with a note |
| Text, geometry text | not drawn; `texts` has the words, font, height, place, and rotation |

SolidCraft can link projected geometry, but it names those curves itself, and the profiles need
names that are known before.

## Constraints

They are written in this order, and one that repeats those before it is left out: fix, coincident,
concentric, midpoint, collinear, horizontal, vertical, horizontal and vertical points, parallel,
perpendicular, tangent, equal length, equal radius, symmetry.

- Coincident ends and concentric curves need nothing when the curves already share the point. Their
  record has `drawn`.
- Tangent, perpendicular, and similar constraints on a spline or ellipse are left out: SolidCraft has
  the exact curve without them.
- Smooth, offset, pattern, text, and other kinds are left out. They have no counterpart with the same meaning.

## Dimensions

| Inventor | SolidCraft |
| --- | --- |
| Two points, aligned, horizontal, or vertical | the same |
| Line to point or parallel line | distance, or diameter when it is a linear diameter |
| Radius, diameter, arc length | the same |
| Angle between two lines | angle |
| Line to a circle or arc, three-point angle, ellipse radius, and others | left out |

A driven dimension stays driven. One that repeats the constraints becomes driven, with a note. The value
is written, not the formula.

## In the model file

Every constraint and dimension keeps a record with its `type` and `entities`. `solve` is what the script
gets. `left_out` says why there is none.

## Sketches and work geometry that no feature uses

They follow the features with `standalone`. A step that fails is only noted.

- A 3D sketch brings its lines, arcs, bends, and circles, and splines up to degree 3 as exact Bezier pieces.
  Helixes, ellipses, intersection curves, silhouettes, and curves on a face are named in a note.
- A work plane parallel to an origin plane, or to a written plane that it is made from, becomes an offset of it.
  Any other stands on three fixed points.
- An axis made from two planes and a point made from three follow those planes. Any other keeps its place.
- An assembly leaves all of these out, with a note.
