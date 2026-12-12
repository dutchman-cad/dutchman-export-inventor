# Inventor ToEntity termination

The reported value 67118592 is exactly `0x04002600`. The exporter now
resolves late-bound integer Type values through the installed Inventor
`ObjectTypeEnum`, so the refusal reports the interop enum name. Unknown
values are explicitly marked with their hexadecimal value.

Inventor `Faces` and `FaceCollection` are separate interfaces. Either can
supply an exact target when it contains one face. Multiple faces remain
refused: selecting the first enumerated face does not prove that the whole
profile reaches that face first.

SolidCraft 0.61.0's `solid.extrude` schema accepts a face selection point
or a plane as `to`. Its `to_next` option stops at the first solid material
(or exits material when starting inside). It does not identify a particular
termination body, so substituting it for an arbitrary Inventor body target
has not been justified. The modeling reference documents the face/plane
termination too.

The synthetic `extrude_to`, `extrude_to_body_face`, and `extent_to_face`
goldens exercise the existing exact face translation. No model-schema
change is needed for singleton collections.

The P19a, X11a, and X11b recipes and the Inventor 2016 interop enum list are
absent from this worktree. Their actual termination geometry and the enum
name for the reported value still need confirmation on Windows. This change
does not claim to resolve those three refusals without that evidence.
