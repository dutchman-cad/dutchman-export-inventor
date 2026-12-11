# Feature mirror continuation

Completed: read the four requested private model JSON files for structure only.
They contain named unsupported mirror records: two hole sources, one flange
source, and one fillet source. The refused records do not contain mirror parent
selections or planes. No private dimensions were copied.

Shared synthetic files for the Fusion mirror:

- tests/models/mirror_hole.json
- tests/golden/mirror_hole.solidcraft.json
- tests/models/mirror_fillet.json
- tests/golden/mirror_fillet.solidcraft.json
- tests/models/mirror_edge_flange.json
- tests/golden/mirror_edge_flange.solidcraft.json
- crates/solidcraft-emit/tests/golden.rs (selected_feature_mirror_command_goldens)

These are expected command serialization goldens derived from public synthetic
fixtures, not measured geometry goldens. The fillet uses just one edge, leaving
its opposite available as the mirrored counterpart. See docs/inventor-mirrors.md.

Blocked: geometry replay and exact mirrored edge/face mapping live in the
SolidCraft solid.mirror executor, absent from this repository. This workspace
contains only an exporter and neutral-model-to-command serializer, with serde_json
as the serializer's sole dependency. There is no existing mirrored-extrude face
mapper here to extend. The Inventor feature-type guard remains intact so the
exporter does not claim unsupported downstream replay. Widen that guard only
with the corresponding executor implementation and geometric validation.

Checks: JSON parsing, public-fixture derivation comparison, and git diff --check.
No cargo commands were run. CI still needs to run the new serialization test;
downstream geometric replay, missing-counterpart refusal tests, and Windows
Inventor extraction remain untested and unimplemented here.
