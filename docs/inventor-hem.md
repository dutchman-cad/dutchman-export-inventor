# Inventor single hems

A hem outside the single mapping below is now exported from its measured faces, as long as no bend turns past 180 degrees. See
[inventor-sheet-measuring.md](inventor-sheet-measuring.md). Not tried in Inventor yet.

Inventor 2016 single hems are currently refused because their placement is
unverified. The candidate mapping below targets SolidCraft `sheet.hem`; it is
not enabled. See [inventor-hems.md](inventor-hems.md) for placement evidence. Double, teardrop, and rolled hems are refused by name because
SolidCraft's hem is single only. Offset, centered, from/to, and other partial
widths are also refused. Curved attachment edges are refused.

## Dimensions and direction

The release registry (`solidcraft-cli commands --id sheet.hem`) defines `length`
as the hem length to its outer face and `gap` as the distance between the return
leg and the face it folds over, equal to twice the bend's inner radius.
Inventor's single-hem Length runs past SolidCraft's length by the outer bend
radius. Its Gap is the clear face-to-face distance, the same as SolidCraft's.

Let L be Inventor Length, G its Gap, and t the sheet thickness. The inner bend
radius is r = G/2 and the outer radius is R = G/2 + t. SolidCraft's length is
L - R = L - t - G/2, and its gap is G. Convert from cm to mm:

- `length = 10 * (Length.Value - Thickness.Value - Gap.Value / 2)`
- `gap = 10 * Gap.Value`
- `flip = IsOnEdgeSide`

A hem whose Length is not longer than its outer bend radius is refused by name.
A 2 mm sheet with an 8 mm hem and a 1 mm gap gives SolidCraft a 5.5 mm length
with a 1 mm gap; the rebuilt part's volume matches Inventor's.
The definition dump establishes parameter values and side flags; it is not a
geometric comparison of the two kernels. Live Inventor versus SolidCraft shape
comparison remains a follow-up validation.

## API boundary and checks

Branch on `HemDefinition.HemType`; the Object-valued `HemTypeDefinition.Type`
is unavailable in Inventor 2016. Read its Length and Gap properties with
`InvokeMember(GetProperty)`, then read the returned Parameters' values. Read
`WidthExtentType` directly, rather than `WidthExtent.Type`. Use the typed
`EdgeCollection.Count` and indexer while the end of part is rolled back before
the feature; always restore the end of part. Edge points are emitted in mm.

The pure compatibility tests cover conversion, direction, named type refusals,
and named width refusals. The synthetic `sheet_hem` model and golden cover the
shared emitter. This maps folded geometry; feature-specific unfold overrides
are not transferred by `sheet.hem`.
