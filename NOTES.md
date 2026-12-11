# Inventor chamfer reference faces

Implemented two-distance and distance-angle chamfers through the late-bound Inventor property helpers. Distance1/Distance2 use cm-to-mm conversion; Distance/Angle use cm-to-mm and radians-to-degrees conversion. Equal-distance chamfers retain their existing output.

SolidCraft 0.60.1 solid.chamfer has no face-point reference parameter. The existing PointOnFace approach used by shell and extent features therefore cannot select its reference face. Its schema instead exposes flip: false selects the adjacent face facing most upward, true selects the other. The extractor resolves Face1 against each input edge's adjacent faces by TransientKey, then compares outward planar normal Z (including IsParamReversed). The neutral model records reference_flip, which the emitter passes as flip with distance2 or angle. Tangent propagation remains disabled to preserve the selected edges.

Refusals name unsupported definitions, missing Face1 reads, nonadjacent Face1, edges without two adjacent faces, nonplanar adjacent faces, tied normal Z, and mixed ordering across edges. Curved faces are deliberately refused because a plane normal cannot establish SolidCraft's normal at the edge midpoint. Invalid sizes, missing reference ordering, and simultaneous distance2/angle are refused rather than approximated.

Added synthetic C# coverage for reference ordering, ambiguous ordering, missing references, unit conversion, and invalid sizes. Added paired neutral model/golden fixtures for two distances and distance plus angle; added Rust golden and refusal tests and documented neutral-schema fields.

Validation:
- cargo fmt --all and git diff --check passed.
- All 35 tests/golden/*.solidcraft.json scripts evaluated successfully with the released 0.60.1 CLI. base_step needs run --script-relative to locate its adjacent STEP fixture; the initial eval without that option failed only on that path, and the corrected run passed.
- Both new chamfer forms separately evaluated successfully with measurement output in .lane.
- buildq run dutchman ... cargo test -p solidcraft-emit --test golden was refused by buildq's public-code CI policy. Rust tests remain for GitHub CI.
- No dotnet, mcs, or mono is installed here. Synthetic C# tests and the Inventor add-in build remain for CI/Windows validation. Real Inventor COM extraction still needs a Windows Inventor smoke check.

Changes are intentionally uncommitted for the lane runner.
