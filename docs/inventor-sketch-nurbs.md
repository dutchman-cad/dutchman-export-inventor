# Exact sketch curves

Inventor 2016 member dumps confirm EllipseFull2d.Center, its non-unit
MajorAxisVector, and MinorMajorRatio. EllipticalArc2d uses MajorAxis,
MajorRadius, MinorRadius, StartAngle, and SweepAngle. Both become exact
rational quadratic clamped NURBS.

BSplineCurve2d.GetBSplineInfo returns order, pole count, knot count, rational,
periodic, and closed flags. GetBSplineData returns three out arrays: flat x,y
pole pairs, knots, and weights. Export preserves these without fitting.
Clamped rational and non-rational curves of degrees 1 through 9 retain the
API's poles, degree (order minus one), knots, and positive weights exactly.
The shared schema permits weights for every supported degree; the emitter
copies these fields to `sketch.spline.control_knots` without conversion.
The former degree-two-only rational guard incorrectly refused rational cubics.
No weights are dropped and no curve is fitted.

Periodic curves, unclamped curves, degrees outside 1 through 9, invalid arrays,
and nonpositive weights receive named “not supported yet” refusals including
the degree and whether weights are present. A rational flag inconsistent with
the weight array also refuses. Construction NURBS remain unsupported.
Fake-object tests cover rational degrees 2, 3, and 9, including a full circle
as four rational quadratic spans with alternating unit and sqrt(1/2) weights.
Inventor 2016 X09a export and downstream geometry replay still need runtime
verification.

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
