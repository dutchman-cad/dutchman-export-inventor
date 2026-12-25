# Inventor slider and cylindrical joints

The Inventor adapter maps Slide/Slider to `slider` and Cylindrical to
`cylindrical` through the shared `joint.as_built` emitter. Origins are in assembly
coordinates in millimetres. Slider has one linear limit channel; cylindrical
has angular then linear channels. Angular bounds convert radians to degrees,
and linear bounds convert centimetres to millimetres. Disabled channels are null.

The two origin axes must be parallel where the parts stand, and for a cylindrical or rotational joint on
one line. They may point at each other, as two faces that meet do. A slider may stand beside its axis.

SolidCraft counts an as-built joint from where its parts stand. A slider with limits of 0 to 30 mm that
stands at 20 mm gets -20 to 10. Which way Inventor counts is read off the parts: the measured distance or
turn agrees with the joint's position in one direction only. When it doesn't show (at zero, for example),
the joint comes over without that limit, and a note gives it. Limits that reach equally far both ways
need no direction.

A locked joint becomes a rigid one, with a note. The gap and the flips are in the placement already.
Missing evaluated origins, invalid axes, one-sided limits, and unreadable limits keep named refusals.

Not yet run in Inventor or SolidCraft; [assembly-open-facts.md](assembly-open-facts.md) lists what to check.
