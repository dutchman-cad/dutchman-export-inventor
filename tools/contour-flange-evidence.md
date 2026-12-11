# Contour flange evidence

Checked the released 0.61.0 Linux CLI under
`/var/home/ray/builds/solidcraft-releases/0.61.0/`.
Read its `solidcraft-modeling` guide and `reference.md`; queried
`commands --id sheet.contour_flange` (unknown command) and
`commands sheet --schemas`.

The available new-body command is `sheet.flange`, `type=contour`:

| Source input | Target contract |
|---|---|
| Profile | `sketch` plus `curves`: an open chain of lines and tangent arcs |
| Distance | `distance`: positive distance from the sketch plane |
| Extent direction | `reverse`: reverse extrusion from that plane |
| Material side | `orientation`: center, side1, or side2; `flip` swaps material side |
| Bend radius | Sheet rule `bend_radius`; explicit tangent arcs have their own radius |
| Attachment | Separate `sheet.path_flange`: an existing sheet edge and an open chain of lines; arcs refused |

There is no basis for treating Inventor enum ordinals as those target options.
The target contour command does not accept edge-flange relief overrides.

Run `solidcraft-cli eval tools/contour-flange-probe.json` with the released
0.61.0 executable. This succeeds with one closed sheet body: volume
6491.327412257229 mm³ and area 6975.893782870575 mm². It proves target
construction only; it is not an Inventor recipe equivalence test.

## Full27 evidence and remaining blockers

All four `.status.json` files report extraction exit 0. Their `.log` files
report document opening and export, without contour inputs. Their extracted
models contain the same explicit refusal: attachment edges, material side,
width extent, and relief are not mapped exactly yet.

| Recipe | Source volume mm³ | Source area mm² | Extracted history |
|---|---:|---:|---|
| S08a | 6171.327412287 | 6639.893782902 | Unsupported contour only |
| S08b | 7714.159265359 | 8222.725635973 | Unsupported contour only |
| S09a | 17256.637061436 | 18001.769802665 | Base face then unsupported contour |
| S09b | 18256.637061436 | 19021.769802665 | Base face then unsupported contour |

S08a and S08b omit the contour sketch entirely. S09a and S09b export only
the base-face sketch. None records contour path coordinates, material side,
attachment selection, or width extent. The supplied `run-docs.txt` lists
X13a through X15b document paths, not construction recipes for these four parts.
Thus the synthetic volume differs from S08a by 320 mm³; neither profile lengths
nor enum mappings can be inferred from a mass match. All four remain named
refusals. Exact support requires the actual construction recipes or a typed
Inventor capture of those inputs and fresh measurements on Inventor.

The diagnostic change reports the real bend-radius value in source centimeters
and identifies both target command families. Shared schema and emitter files
remain unchanged. Add-in core tests cover the command-family diagnostic;
Inventor interop compilation and recipe re-export still need Windows CI.
