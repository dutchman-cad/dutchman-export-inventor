# Exact sketch curves

The 2D API members below are unverified against live Inventor 2016. No
*inventor*dump* files are present in the supplied dump directory. The available
inv2016-members dumps cover SketchSpline3D.Geometry but not these 2D types.

Unverified: PlanarSketch.SketchEllipticalArcs, SketchControlPointSplines,
SketchEquationCurves; each entity's Construction and Geometry; Ellipse2d and
EllipticalArc2d Center, MajorAxisVector, MajorRadius, MinorRadius, StartAngle and
SweepAngle; BSplineCurve2d.GetBSplineInfo and GetBSplineData signatures and order
semantics. Missing members produce named refusals.

ProfileEntity curves still require line, circle or circular arc topology.
Ellipse and spline profiles therefore receive a named CurveType refusal rather
than a sampled boundary. Exact sketch geometry is exported where available.
Supporting selected NURBS profile topology needs further work in the Inventor
profile reader; no shared schema or emitter files were changed.

Live Inventor validation and C# CI remain required. Equation geometry that does
not expose exact BSplineCurve2d data is refused without fitting.
