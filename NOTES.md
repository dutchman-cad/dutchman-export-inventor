# Verification notes

SolidCraft 0.61.0 released command contracts were read directly. Neither sheet
fold command accepts selected bends, and the assembly relation list has no tangent
contact relation. These cases remain explicit refusals rather than approximations.

No new Inventor API members were introduced. Live Windows validation is still
required for the existing UnfoldFeature.Bends, RefoldFeature.Bends,
StationaryFace, SheetMetalComponentDefinition.Bends, Bend.FrontFaces and COM
Bend.Equals identity comparisons under end-of-part rollback. These existing
reads have not been verified in this lane against Inventor 2016.

The synthetic C# tests require the Windows/.NET CI runner; this machine has no
C# compiler or .NET SDK. Geometry replay remains unverified here.
