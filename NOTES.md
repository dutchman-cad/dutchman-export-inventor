# P11 loft mass investigation

Done: Compared both private model/script/evaluation triples. Both have a
polygon section and a circular section. The section sizes, placements, and
operation survive emission. Rebuilt shape properties differ despite successful
timeline evaluation. The evidence points to cross-kernel loft surface or automatic
correspondence differences; it does not establish an omitted numeric parameter.
The existing MergeTangentFaces note is about topology, not this shape difference.
No private fixture values or files are included here.

Done: Added a conservative extractor refusal for differing section edge counts,
with synthetic C# cases for both transition directions and a later mismatching
section. Same-count sections remain eligible. Added emitter diagnostics for
legacy Inventor lofts and preserved source warnings, which previously disappeared
from the emitter report. Added synthetic refusal golden and legacy warning tests.

Blocked: An exact shape-preserving translation is not established. Inventor is
unavailable in this lane and the recorded model has no generated correspondence
or surface definition from which to recover the native interpolation. This patch
prevents silent success rather than claiming to reproduce that surface.

Mirror required: crates/solidcraft-emit (implementation and tests),
tests/models/inventor_loft_mapping_refusal.json, and
 tests/golden/inventor_loft_mapping_refusal.solidcraft.json changed. Keep these
shared files byte-identical in the Fusion repository.

Validation: cargo fmt --all passed. git diff --check passed. Synthetic JSON
parses and golden command shape checked. Cargo tests and C# tests were not run
on fleet under the lane's no-cargo/buildq constraints. Pending CI: emitter unit
and golden tests, C# core runner, Inventor 2016 add-in build, and native P11
re-export/rebuild comparison. No buildq job was started.
