# Exact sketch curves

Inventor 2016 member dumps confirm EllipseFull2d.Center, its non-unit
MajorAxisVector, and MinorMajorRatio. EllipticalArc2d uses MajorAxis,
MajorRadius, MinorRadius, StartAngle, and SweepAngle. Both become exact
rational quadratic clamped NURBS.

BSplineCurve2d.GetBSplineInfo returns order, pole count, knot count, rational,
periodic, and closed flags. GetBSplineData returns three out arrays: flat x,y
pole pairs, knots, and weights. Export keeps the curve exactly and fits nothing.
The same holds for splines through points, splines by control points, and equation
curves: each gives its own B-spline, and that is what is written. The points a spline
was drawn through and its handles aren't written, since SolidCraft would put another
curve through the same points.

A clamped curve of degree 1 through 9 keeps its poles, degree (order minus one), and
knots. A curve that isn't clamped, such as a closed one with evenly spaced knots, gets
its end knots inserted up to the degree. This changes the poles and not the curve.
Equal weights say nothing and are dropped. Unequal weights are kept at degree 2, where
SolidCraft draws them exactly. Construction splines stay construction.

These get named "not supported yet" refusals with the degree and whether weights are
present: unequal weights above degree 2 (SolidCraft refuses the whole script over one),
periodic curves whose ends don't meet, degrees outside 1 through 9, more than 500
control points, inner knots repeated more than the degree, invalid arrays, and
nonpositive weights. A rational flag that doesn't match the weight array also refuses.
Fake-object tests cover a full circle as four rational quadratic spans, a closed cubic,
and a conic clamped at one end. Inventor 2016 X09a export and downstream geometry
replay still need runtime verification.

Profile curve types 5254 through 5256 retain exact NURBS with direction from
OpposedToSketchEntity. Reversal reflects knots and reverses poles and weights.

Each sketch curve has one record in `splines`, however many features use it. The
record runs as the sketch has the curve, unless a profile runs the other way; the
first one that does turns the record, and it stays that way. A profile loop lists in
`reversed` the splines, by ID, that it runs along from the last point to the first:

```json
{"outer": true, "curves": ["s1", "l1"], "reversed": ["s1"]}
```

Without `reversed`, the loop runs along every spline as recorded. An emboss has
`reversed` beside its `parameters`, with one list for each profile. Lines and arcs are
never listed: an arc's record always runs counter-clockwise. A region given by a
`point` names no curves, so it states no direction. SolidCraft picks a profile by its
curves, not their direction, so the script doesn't use `reversed`. In files from
earlier versions the field is missing, a curve used in both directions can be there
twice, and the direction of a profile is then not certain.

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
