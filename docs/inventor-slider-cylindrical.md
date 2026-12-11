# Inventor slider and cylindrical joints

The Inventor adapter maps Slide/Slider to `slider` and Cylindrical to
`cylindrical` through the shared `joint.as_built` emitter. Origins are in assembly
coordinates in millimetres. Slider has one linear limit channel; cylindrical
has angular then linear channels. Angular bounds convert radians to degrees,
and linear bounds convert centimetres to millimetres. Disabled channels are null.

Both origins must describe the same oriented axis before emission: the as-built
command retains the first frame. Axial separation is allowed. Opposed directions
and lateral separation are refused with the joint name rather than silently
losing the second axis. Missing evaluated origins, invalid axes, unreadable
limits, and nested joints also retain named refusals.

Real Inventor 2016 replay and SolidCraft 0.61 limit semantics still require
validation; synthetic coverage does not prove the private assembly cases export.
