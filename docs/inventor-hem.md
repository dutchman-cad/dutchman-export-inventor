# Inventor single hems

Inventor 2016 single hems with `kEdgeWidthExtent` export as SolidCraft 0.61
`sheet.hem`. Double, teardrop, and rolled hems are refused by name because
SolidCraft's hem is single only. Offset, centered, from/to, and other partial
widths are also refused. Curved attachment edges are refused.

## Dimensions and direction

The release registry (`solidcraft-cli commands --id sheet.hem`) defines `length`
as the hem length to its outer face and `gap` as the distance between the return
leg and the face it folds over, equal to twice the bend's inner radius.
Inventor's single-hem Length is the overall folded length, from the return
leg's free end to the outside of the bend, rather than just the straight part
ending at the bend tangent. Its Gap is the clear face-to-face distance.

Let L be Inventor Length, G its Gap, and t the sheet thickness. In cross section,
the inner radius is r = G/2 and the outer radius is R = G/2 + t. The straight
return leg is L - R. SolidCraft asks for that straight length plus R, so its
length is (L - R) + R = L. Its gap is 2r = G. Thus neither thickness nor radius
is added to Length, and Gap is not doubled again. Convert both database lengths
from cm to mm:

- `length = 10 * Length.Value`
- `gap = 10 * Gap.Value`
- `flip = IsOnEdgeSide`

For the measured 2 mm sheet, S04a yields length 8 mm, gap 1 mm, r 0.5 mm,
R 2.5 mm, and a 5.5 mm straight return. S04b changes only the gap to 1.5 mm.
S04f keeps the S04a dimensions and flips the hem. S04g changes length to 12 mm.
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
