# Inventor hem kinds

Double hems are now exported from their measured faces, one step per bend. Teardrop and rolled hems that turn past 180 degrees stay refused. See
[inventor-sheet-measuring.md](inventor-sheet-measuring.md). Not tried in Inventor yet.

Double, teardrop, and rolled hems are refused with the feature name and the source
`HemDefinition.HemType` value. SolidCraft 0.62 `sheet.hem` accepts edges, length,
gap, and flip; these inputs do not establish an exact representation of additional
folds, a teardrop section, or a rolled section. No approximate single fold is emitted.
Unknown types are also refused with their original value. Missing definitions or
unreadable types produce an explicit diagnostic naming the failed member.

Single hems retain the existing exact translation, with leg length computed as
outer length minus thickness minus half the gap.

See [inventor-hems.md](inventor-hems.md) for the 0.62 hem and flange schema
review, numeric enum diagnostics, and validation limits.
