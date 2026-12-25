# Inventor corner relief verification

The names in the table stay refused. One corner is exported without them: the trimmed one between two 90 degree flanges inside their edges, when its faces show the miter gap. See
[inventor-sheet-measuring.md](inventor-sheet-measuring.md). Not tried in Inventor yet.

No meeting-edge Inventor corner mapping has recorded geometry verification.
The previous round and tear mappings are disabled. A successful synthetic
SolidCraft replay establishes command syntax only. The Inventor 2016 pass found
silent mass differences in S03a, S03c, S03d, S03e, S03f, and S05a.

| Source corner case | Export decision | Required measurement |
| --- | --- | --- |
| Round (28417 / kRoundCornerReliefShape) | Refuse: not verified yet | Compare round relief geometry and trimmed meeting bends |
| Square (28418 / kSquareCornerReliefShape) | Refuse: not verified yet | Compare square relief with candidate rectangular geometry |
| Tear (28419 / kTearCornerReliefShape) | Refuse: not verified yet | Compare tear cut and remaining bend material |
| Default, unknown, or unreadable relief | Refuse: not verified yet | Resolve the effective source shape before measuring it |
| ApplyAutoMitering true or false on meeting edges | Refuse with relief shape and miter mode: not verified yet | Compare the gap, bend trimming, and wall intersection in each mode |
| CornerSeamFeature, any SeamType | Refuse with source SeamType when readable: not verified yet | Compare butt and both overlap directions, including remaining overlap material |
| Independent flange edges | Existing clearance proof applies | No corner mapping is used |

## Recorded verification

| Mapping enabled | Inventor volume | SolidCraft volume | Relative difference |
| --- | --- | --- | --- |
| None | Not measured | Not measured | No qualifying evidence |

To enable a mapping, record a table with one row per measured variant: source
recipe and Inventor version, effective relief shape, or seam kind, miter mode,
thickness, bend radius, gap, flange height, angle, relief size, Inventor volume,
and SolidCraft volume in mm3. Record the candidate commands and SolidCraft
version so each row is reproducible. Require abs(Vsc - Vinv) / abs(Vinv) <= 1e-4
for every row. Compare geometry as well as volume to detect compensating errors.

For each refused case vary thickness, bend radius, gap, flange height, and angle
independently from a baseline. Include zero and positive gaps, multiple relief
sizes, and acute, right, and (where Inventor permits them) obtuse angles.
Repeat the six failing recipes and exercise each seam direction. Use Inventor's
native solid volume as the reference and SolidCraft's evaluated solid volume as
the candidate. Fusion's trim-to-bend, round, and tear variant measurements are the
method to follow; they do not verify Inventor's semantics.

Fake-object tests cover every formerly mapped relief, square, default, and unknown
values, both miter modes, missing options, and named seam kinds. These tests prove
refusal behavior, not geometry equivalence. CornerRoundFeature is an edge fillet
operation and is outside this sheet-metal relief gate.
