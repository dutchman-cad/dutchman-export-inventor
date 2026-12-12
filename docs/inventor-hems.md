# Inventor hem types and SolidCraft 0.62

The local `solidcraft-cli --version` reports 0.62.0. This review used
`solidcraft-cli commands --id sheet.hem` and
`solidcraft-cli commands --id sheet.flange`. It checks the released command
schemas. Rebuilt geometry and a new Inventor full pass remain untested.

## Source kinds and decisions

The exporter uses the following Inventor enum names and values. These retain
its existing numeric mapping; the Inventor 2016 interop assembly was unavailable
in this lane, so independent confirmation against that assembly remains pending.
The mapping identifies 75267 as rolled and 75268 as double,
rather than the ordering in the brief.

| HemType value | Enum name | Decision |
| --- | --- | --- |
| 75265 | kSingleHem | Retain existing single mapping |
| 75266 | kTeardropHem | Teardrop hem not supported yet |
| 75267 | kRolledHem | Rolled hem not supported yet |
| 75268 | kDoubleHem | Double hem not supported yet |

Numeric COM values and enum spellings produce diagnostics containing the feature
name, readable kind, enum name, and numeric value. Unknown values retain their
source text. Missing definitions and unreadable types remain explicit refusals.
No new geometry mapping is enabled.

## Target capabilities and parameter equivalence

`sheet.hem` requires `edges` and `length`, and optionally accepts `gap` and
`flip`. It has no kind selector, radius input, angle input, or additional-fold
input. Its other inputs select bodies or name results. Its gap is explicitly
the clearance between the return leg and original face, twice the inner bend
radius. This describes the existing single return.

`sheet.flange` exposes `angle`, `height`, `radius`, `height_from`, `position`,
and `then` for further bends. The schema describes height along the flange to
its far edge, with outer-sharp, inner-sharp, or tangent measurement origins.
Further bends accept angle, height, and flip; they do not provide independent
radius or gap parameters. There is no rolled, teardrop, or double hem selector.
The schema alone does not establish that composing flanges reproduces those
Inventor sections or their measurement origins.

| Source type and parameters | Target equivalence established | Result |
| --- | --- | --- |
| Single Length | `length = 10 * (Length.Value - Thickness.Value - Gap.Value / 2)` | Existing mapping |
| Single Gap | `gap = 10 * Gap.Value`, clear face-to-face gap | Existing mapping |
| Single IsOnEdgeSide | `flip = IsOnEdgeSide` | Existing mapping |
| Single attachment edges | Points on the full straight attachment edges, cm to mm | Existing mapping |
| Rolled radius and angle | No rolled hem kind; flange radius and angle do not prove equivalent section placement | Refuse rolled |
| Teardrop length, radius, and gap | No teardrop kind; the single hem's gap fixes its inner radius, with no independent section control | Refuse teardrop |
| Double length and gap | No double hem kind; flange chains do not establish equivalent fold lengths and clearances | Refuse double |

The unsupported rows describe the dimensions whose equivalence would need proof;
they do not assert COM property names or a conversion formula for those types.
No unsupported parameter is read or converted. See [inventor-hem.md](inventor-hem.md)
for the existing single-hem derivation and its validation limits.

## Validation limits

Fake-object tests cover each numeric unsupported kind, its readable refusal,
and preservation in the unsupported timeline row without `sheet_hem` output.
Existing tests also cover enum spellings, unknown types, and unavailable members.
These tests do not establish live COM binding or geometric equivalence. The
later full pass must measure S04c, S04d, and S04e; this change makes no claim that
they now export or that any new hem shape has been verified.

## Single placement investigation (0.62.0)

`SinglePlacementVerified` remains false. Single hems report the feature name
and “single placement not supported yet”. The candidate dimension conversion
above has not established placement equivalence and must not enable export.

The private model and emitted command structures for both requested samples
contain one base sheet, one edge flange, and one hem. Their saved flange commands
still use the earlier position mapping rather than `inside`. The hem attachment
points differ from the flange attachment points only along the vertical axis.
The relative flange and hem flip settings differ between the samples. Thus a
single global flip change cannot be inferred from the two bbox discrepancies.
Both STEP files contain planar and cylindrical surfaces with no toroidal
surfaces; that surface structure alone does not identify the attachment datum.
No private input contents are reproduced here or in the synthetic checks.

Run `python3 scripts/check-synthetic-hem-placement.py /path/to/solidcraft-cli`
with the 0.62.0 executable. All four cases passed in this lane. The script uses
the existing public synthetic rectangle, writes only beneath `.lane`, and checks
both flip settings with gaps of 1 and 4 mm. It changes no shared fixture.
For a 40 by 30 mm sheet of thickness t = 2 mm, an 8 mm target hem on its
negative-Y edge has outer radius R = t + G/2. Its bbox is:

| Flip | Minimum | Maximum |
| --- | --- | --- |
| false | (0, -R, -(t+G)) | (40, 30, t) |
| true | (0, -R, 0) | (40, 30, 2t+G) |

This verifies the target's outward bend envelope and side switch. It does not
prove the Inventor length datum or the placement of a hem on an upright flange.
Changing flip leaves the outward bend extension unchanged. Matching volume and
area therefore cannot validate either the selected edge or the attachment datum.

Still required before enabling single hems: isolate the corrected flange's
bounds from the hem; identify the corresponding straight attachment edge in
Inventor's pre-hem body; establish whether the source length includes material
removed from that body; and relate `IsOnEdgeSide` to the selected face normal.
Then check synthetic upright-flange cases against the Inventor definition's
closed form for both sides and multiple gaps. No mapping correction is claimed
without that evidence. The model dumps and final STEP geometry inspected here
do not establish that pre-feature correspondence. The fake-object compatibility
suite also requires execution on a machine with the .NET Framework toolchain.
