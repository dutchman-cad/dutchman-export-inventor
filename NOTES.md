# Silent mass-property mismatches (17 rows)

Evidence: full8 summary (exporter d118c85) and per-file logs; full6 for comparison. The 9 rows new since
full6 are P23a, P23b, P23c, X10a, X10b, X10c, X10d, X10e, X10g (all coil). "Silent" means the row exports
with no warning and the mass properties differ.

| Rows | Cause | Change | Expected after |
|---|---|---|---|
| E03b, E03c, P30c | `SplitTypeEnum` has `kTrimSolid` and `kSplitPart` at the same value (32769). The mode was read by enum name, which printed `kSplitPart`, so a trim (one side kept) was exported as `solid.split_body` (both sides kept). | `SplitMode` decides on the number: 32769 is a trim, 32770 split faces, 32771 split body. A trim is refused by name. | warning (skipped) |
| E03a, P30a | The split kept both sides correctly, but the script named the body by Inventor's own name (`Solid2`), which is not a replay body id. | Replay id is `Body1`, only when exactly one solid precedes the split, and the add-in checks the split's own effect: solids 1 -> 2 (`CheckSplitBodies`), else refused. | may flip to match; if SolidCraft still differs it is no longer unexplained |
| X01a, X01b | One new-body extrude of two disjoint regions. Inventor keeps one multi-lump body (2000 mm3); SolidCraft makes one body per region (2 x 1000 mm3). Totals agree, bodies do not. | `MultiRegionNewBody` refusal for a new-body extrude of more than one region. | warning |
| P23a-c, X10a-e, X10g | Coil. Source volume 789.57 mm3 is section area x centre circumference x turns (profile in an axial plane). A section normal to the helix is longer by sqrt(1 + (pitch/circumference)^2) = +0.316% here. No coil row has ever matched. The native coil command's section orientation is unverified. | `CoilSectionVolume` check compares the two volumes and refuses when they differ by more than 1e-6, with the gap in the message. | warning |
| P17e | Cosmetic thread replay changed mass. | Already refused at 42173cf (after full8); no change here. | warning |

The SolidCraft-side cause for the coil rows is inferred from the volumes (no coil row has an eval in full8);
the guard stays correct either way, because it only exports a coil whose two volumes agree.

## Check that keeps the class from being silent

Each guard compares the feature's own effect, not the final mass: solid count before and after a split,
the number of bodies a new-body extrude must produce, and the analytic coil volume against the volume
implied by the replay command. A disagreement is a named unsupported warning.

## Members used (Inventor 2016 interop list)

`SplitFeature.SplitType` (`SplitTypeEnum` values 32769/32770/32771), `SplitFeature.SplitTool`,
`PartComponentDefinition.SurfaceBodies`, `SurfaceBody.IsSolid`, `PartFeature.SetEndOfPart`,
`PartComponentDefinition.SetEndOfPartToTopOrBottom`. No missing type.

## Not done

Tests need the .NET runner (CI); this host has no dotnet. Not run here. Rows E03a and P30a are the only ones that may flip to match.
Revolve with several regions in a new-body feature is not guarded (no failing row).
