# Exact sketch curves

The exporter reads analytic ellipses and elliptical arcs as rational quadratic
clamped NURBS. Fit splines, control point splines, and equation curves require
exact B-spline data from Inventor. It preserves poles and knots without fitting.
Periodic curves, unclamped curves, and rational degrees other than two receive
named refusals. Construction NURBS are refused because the shared schema does
not carry their construction flag.

The 2D API bindings still need live Inventor 2016 verification. Ellipse and
spline profile selection remains unsupported and produces a named refusal.
See NOTES.md for the unverified API members.
