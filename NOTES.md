# Inventor sketch curves

Verified against the supplied Inventor 2016 interop member dump: ellipse and
elliptical arc property names, B-spline info and data signatures, flat x,y
poles and profile curve discriminators. No guessed Ellipse2d binding remains.
The appended live spline confirms order 5 with 20 poles, 25 knots, no weights,
closed and nonperiodic. A synthetic fake exercises this structure without
copying part names or measured pole coordinates.

The shared emitter already writes sketch.spline.control_knots and selects
loops by curve IDs. No shared-file changes are required.

Still unverified: live end-to-end ellipse and elliptical arc profile export,
COM reflection invocation in the installed add-in and downstream NURBS loop
selection. Interior-point selection for NURBS is explicitly refused because
there is no exact interior-point implementation for these curves here.
