# Inventor hem types and SolidCraft 0.62

The local `solidcraft-cli --version` reports 0.62.0. This review used
`solidcraft-cli commands --id sheet.hem` and
`solidcraft-cli commands --id sheet.flange`. It checks the released command
schemas. The guarded single placement has rebuilt geometry checks below; a new Inventor full pass remains pending.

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
| Single Length | `length = 10 * Length.Value` after paired flange correction | Guarded upright placement |
| Single Gap | `gap = 10 * Gap.Value`, clear face-to-face gap | Existing mapping |
| Single IsOnEdgeSide | `flip = IsOnEdgeSide` | Existing mapping |
| Single attachment edges | Points on the full straight attachment edges, cm to mm | Existing mapping |
| Rolled radius and angle | No rolled hem kind; flange radius and angle do not prove equivalent section placement | Refuse rolled |
| Teardrop length, radius, and gap | No teardrop kind; the single hem's gap fixes its inner radius, with no independent section control | Refuse teardrop |
| Double length and gap | No double hem kind; flange chains do not establish equivalent fold lengths and clearances | Refuse double |

The unsupported rows describe the dimensions whose equivalence would need proof;
they do not assert COM property names or a conversion formula for those types.
Unsupported shapes remain refused. See [inventor-hem.md](inventor-hem.md)
for the existing single-hem derivation and its validation limits.

## Validation limits

Fake-object tests cover each numeric unsupported kind, its readable refusal,
and preservation in the unsupported timeline row without `sheet_hem` output.
Existing tests also cover enum spellings, unknown types, and unavailable members.
These tests do not establish live COM binding or geometric equivalence. The
later full pass must measure S04c, S04d, and S04e; this change makes no claim that
they now export or that any new hem shape has been verified.

## Single placement verification (0.62.0)

The four private corpus cases S04a, S04b, S04f, and S04g were evaluated
against their Inventor STEP bodies using released SolidCraft 0.62.0.
All scratch inputs and results remain under `.lane`; no private fixtures are committed.

Let t be thickness and G the face clearance. The outer fold radius is
R = t + G/2. Inventor's flange height includes this envelope. SolidCraft
adds it beyond the flange attachment edge. Shorten the flange by R and
move the hem attachment down by R. Also increase the previously mapped
return length by R: the target return length is the source Length in mm.
Shortening the flange alone matches the bounds but loses material.

| Case | Height correction (mm) | Maximum bbox error (mm) | Absolute volume error (mm³) |
| --- | --- | --- | --- |
| S04a | 2.5 | <0.000001 | <0.000001 |
| S04b | 2.75 | <0.000001 | <0.000001 |
| S04f | 2.5 | <0.000001 | <0.000001 |
| S04g | 2.5 | <0.000001 | <0.000001 |

Surface area and center of mass also agree within 0.000001 in their
respective units. Both hem flip settings are covered.
`SinglePlacementVerified` is true only with the new placement guards:
an adjacent active single-edge flange, inside position, outer height,
90 degrees, unflipped flange, horizontal base at thickness above Z=0,
and a hem attachment directly above the flange selection at Z=height.
Suppressed hems and other placements are named refusals. No general rotated
or multiple-edge mapping is claimed. Guards run before changing any earlier row.
Synthetic compatibility tests cover both fold sides, multiple gaps, material
preservation, and refusal without mutation. Execution of the C# suite still
requires the Windows .NET Framework toolchain.

## Optional source parameters

Accepted `sheet_hem` rows now include optional source observations. The shared
emitter is unchanged: these keys do not enable additional SolidCraft shapes.
Double, teardrop, and rolled features still take the existing refusal path.
The API-independent reader covers all four kinds for future extraction use.

| Key | Read | Units or values |
| --- | --- | --- |
| `hem_type` | `HemDefinition.HemType` | `single`, `double`, `teardrop`, or `rolled`; unknown enums omitted |
| `edge_side` | `HemDefinition.IsOnEdgeSide` | `edge` when true; `opposite` when false |
| `use_sheet_bend_radius` | Optional `HemDefinition.UseDefaultBendRadius` | Boolean |
| `bend_radius` | Optional `HemDefinition.BendRadius.Value` | cm converted to mm |
| `radius` | Optional `HemTypeDefinition.Radius.Value` (teardrop or rolled) | cm converted to mm |
| `angle` | Optional `HemTypeDefinition.Angle.Value` (teardrop or rolled) | radians converted to degrees |

Every optional property and parameter value read is guarded. Missing, throwing,
null, nonnumeric, and nonfinite dimensions are omitted independently. No radius
is inferred from gap or sheet thickness. The flag and radius are independent
observations; a radius alone does not establish an override.

The referenced assembly is
`C:\Program Files\Autodesk\Inventor 2016\Bin\Public Assemblies\Autodesk.Inventor.Interop.dll`.
It is not supplied in this worktree. The existing reader establishes `HemType`,
`HemTypeDefinition`, and `IsOnEdgeSide`; the new optional radius, angle, and
sheet-radius member names have **not** been verified against that assembly.
Fake tests establish recovery and unit conversion, not API availability.
Completion requires inspecting the HemDefinition members in that exact assembly
and inspecting its subtype members on Windows. Confirm where radius and angle reside, whether
a sheet-radius flag exists, and the meaning of both side settings. Exercise
synthetic single, double, teardrop, and rolled parts with distinct dimensions,
rule defaults, and overrides. Confirm exported values against Inventor's UI.
Supporting non-single timeline rows also needs a consumer policy that preserves
existing exact-translation refusals rather than silently emitting single hems.

The neutral schema documents these optional keys without changing validation of
existing rows. The Fusion copy can take the same additive schema change; no
emitter or model-schema implementation code was changed.
