# NOTES: Inventor shell, thicken/offset, split

## Shared changes (mirror to the Fusion repo)
Additive only. No change to `crates/solidcraft-emit` or `model-schema`: the existing `shell`, `offset_faces` and `split` kinds already carry everything below (SolidCraft 0.60.2 `solid.shell` takes `direction: both` and an empty face list).
- `tests/models/inventor_shell_both.json`, `tests/golden/inventor_shell_both.solidcraft.json` (both sides, volume 2601 on the 40x30x10 block)
- `tests/models/inventor_shell_closed.json`, `tests/golden/inventor_shell_closed.solidcraft.json` (no removed face, 3488)
- `tests/models/inventor_thicken_cut.json`, `tests/golden/inventor_thicken_cut.solidcraft.json` (negative offset, 9600)

## Shell (`ShellFeature` -> `shell`)
Done: inside / outside / both sides (ShellDirectionEnum 41217/41218/41219, from the DE-06 read-back), any number of removed faces, zero removed faces (closed void), wall bound to a parameter (value read). Every member read is named (`Definition`, `FaceSetCount`, `Direction`, `Thickness`, `InputFaces`), so a missing member refuses by name instead of a bare DISP_E_UNKNOWNNAME. Removed faces are read with the feature rolled back (same as corner round), so they are faces of the body that was shelled.
Refused by name: unique face thicknesses (`FaceSetItem 1..N`): SolidCraft 0.60.2 ignores a per-face thickness, so no exact equivalent.
Expected to flip (DE-06 / invexp rows P06a, P06b, E03a..E03c where the reason was the shell read error): SH01-SH08, SH13-SH17 style parts. SH09-SH12 stay refused (unique face thickness).

## Thicken / Offset (`ThickenFeature` -> `offset_faces`)
Done: solid faces, join + positive (adds a layer) and cut + negative (removes a layer), read from `Direction`, `Distance`, `Operation`, `InputFaces`, `AutomaticFaceChain`, `CreateVerticalSurfaces`, `AutomaticBlending` (2016 names from the DE-01 job). Assumption to check on the next Inventor run: positive is along the outward face normal.
Refused by name: symmetric (20995), surface output (20484), new body (20485), join + negative, cut + positive, AutomaticFaceChain or AutomaticBlending on, non-positive distance.
Expected to flip: TK01, TK04, TK07, TK08 style parts (join+positive, cut+negative). TK02, TK03, TK06, TK09, TK10 stay refused.

## Split (`SplitFeature` -> `split`)
Done: split part by a work plane, when the part has exactly one solid body at that point (replay name `Body1`). The tool and mode members are not evidenced for 2016 (earlier runs failed with DISP_E_UNKNOWNNAME), so each is read through a chain; a refusal lists every name tried.
- tool: `SplitTool`, `Tool`, `ToolEntity`, `SplittingTool`, `SplitToolEntity`
- mode: `SplitType`, `SplitMethod`, `SplitOperation`, `SplitBody`, `Operation`
Refused by name: trim (no shared kind keeps one side), split face (`SplitFaces`, no `solid.split_face`), non-work-plane tools, more than one solid body (source-to-replay identity).
Expected to flip: only if one of the chain names exists on 2016; otherwise the refusal now names them all.

## Checks
- All three new goldens and the existing shell/offset/split goldens evaluate with solidcraft-cli 0.60.2; volumes match the DE-06 values (SH05 4224, SH06 4001, SH07 4848, SH08 3062 on the 40x30x20 block).
- C# is not compiled here; `addin/tests/Program.cs` has `ShellThickenSplitTests` (synthetic, by inspection).
