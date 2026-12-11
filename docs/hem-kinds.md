# Inventor hem kinds

Double, teardrop, and rolled hems are refused with the feature name and the source
`HemDefinition.HemType` value. SolidCraft 0.61 `sheet.hem` accepts edges, length,
gap, and flip; these inputs do not establish an exact representation of additional
folds, a teardrop section, or a rolled section. No approximate single fold is emitted.
Unknown types are also refused with their original value. Missing definitions or
unreadable types produce an explicit diagnostic naming the failed member.

This checkout has no existing single-hem translation. Single hems remain refused;
this change does not claim to establish their geometric equivalence.
