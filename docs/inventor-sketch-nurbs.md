# Exact sketch curves

Inventor 2016 member dumps confirm EllipseFull2d.Center, its non-unit
MajorAxisVector, and MinorMajorRatio. EllipticalArc2d uses MajorAxis,
MajorRadius, MinorRadius, StartAngle, and SweepAngle. Both become exact
rational quadratic clamped NURBS.

BSplineCurve2d.GetBSplineInfo returns order, pole count, knot count, rational,
periodic, and closed flags. GetBSplineData returns three out arrays: flat x,y
pole pairs, knots, and weights. Export preserves these without fitting.
Periodic curves, unclamped curves, and rational degrees other than two receive
named refusals. Construction NURBS remain unsupported.

Profile curve types 5254 through 5256 retain exact NURBS with direction from
OpposedToSketchEntity. Reversal reflects knots and reverses poles and weights.
Loop selection supports line-plus-elliptical-arc, full ellipse, and spline
boundaries. Unknown curves and polylines retain named refusals.

When a profile needs an interior point, each NURBS edge joins the loop boundary
as chords with a rigorous deviation bound. The curve is split into Bezier pieces
by knot insertion, and each piece is halved with de Casteljau until its control
points lie within 1e-6 of the pole extent from its chord. A Bezier piece lies in
the convex hull of its control points (weights are positive), and distance to a
segment is convex, so the piece never strays farther than that from its chord.
The loop's BoundaryError grows by that bound, and the interior point keeps four
times it as clearance. The chords only drive the containment query; the exported
curve stays exact. More than 20000 chords refuses with `nurbs_boundary_segment_cap`;
an interior knot repeated more than the degree refuses with `nurbs_boundary_knots`.

See [NOTES.md](../NOTES.md) for remaining runtime verification.
