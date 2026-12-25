# Inventor flanges on several edges

Several edges that the proof below refuses are now read from their measured faces. See
[inventor-sheet-measuring.md](inventor-sheet-measuring.md). Not tried in Inventor yet.

SolidCraft 0.61.0's released `solidcraft-cli commands --id sheet.flange` accepts
`edges: [[x,y,z], ...]` with shared height, angle, radius, direction, position,
height datum, and bend relief. The existing shared emitter preserves this list
in one command; no emitter implementation change is needed.

The released sheet-metal reference (`skill solidcraft-sheetmetal reference.md`,
“Corners and relief”) says meeting bends automatically close with miters,
the rule's gap, and corner relief. This also happens across separate features.
Consequently serial single-edge commands do not avoid corner interactions.
Inventor's miter, gap, overlap, and corner relief choices are not proven equivalent.

The supported subset uses full straight edges, shared distance height, a shared
90 degree angle, and the existing supported bend settings. Each pair's endpoint
bounding boxes must be separated on at least one axis by more than twice
the conservative reach: height + twice radius + twice thickness + relief width
+ relief depth. All quantities in this proof use centimeters. This excludes
shared corners and potential wall/bend/relief interactions; it intentionally
refuses some geometrically safe arrangements too. Edge geometry and the proof
are read inside the same end-of-part rollback as the single-edge path.

Adjacent or nearby edges, other angles, curved edges, and per-edge EdgeSet
overrides remain named refusals. Corner options have no effect within the
independent subset. No claims are made that the seven Windows fixtures pass:
their corner settings and Inventor geometry require Windows replay.

The synthetic sheet_flange_multiple model/golden records two widely separated
opposite panel edges in one command. Core tests cover the clearance boundary,
an adjacent pair, and a non-right angle. The shared solidcraft-emit implementation
is unchanged, preserving byte identity with dutchman-export-fusion; cross-repository
byte comparison was not performed in this lane.
