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
boundaries. Unknown curves and polylines retain named refusals. NURBS profiles
requiring interior point selection are refused rather than sampled.

See [NOTES.md](../NOTES.md) for remaining runtime verification.
