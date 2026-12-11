# Mirror lane

Earlier mirror content: compared origin/inv-mirror (4e34648) against this
branch using the merge base and a file-only three-way reconciliation. The
feature replay implementation, helper, tests and documentation are already
present via the later squashed integration. Retained the current versions
where three-way conflicts cover subsequent work. No git merge metadata can
be written under lane permissions, so the requested ancestry merge remains
blocked; no files were downgraded to the older branch.

Private full29 audit: A20a-mirror, A20b-mirror and P04a-mirrored contain no
MirrorFeature entries or unsupported timeline entries in the supplied model
files. Status files contain document names, not mirror refusal messages.
The four actual refused mirror recipes in model JSON are S13c, S13d (holes),
S14a (flange), X14a (fillet). These retain named refusals because the supported
feature replay path covers only extrude/revolve. Earlier work already exports
feature mirrors in P09a, P09b, P29a and X14b. No private geometry or measurements
were copied into repository fixtures.

Added planar-face plane extraction and explicit body join/new-body handling;
source removal and unreadable body options are refused. Target Inventor 2016
COM property availability and geometry require a Windows rerun. The supplied
three named models cannot establish that these changes repair those recipes.

Mirror required: crates/solidcraft-emit/src/lib.rs and its golden tests,
plus tests/models/mirror_bodies_{join,new}.json and corresponding tests/golden
files changed. Mirror these shared files byte-for-byte to the Fusion repo.

Validation: git diff --check and lexical brace counts passed. Synthetic JSON
and golden structure checks passed. Rust and C# tests are pending CI/buildq;
no cargo build/test was run, as required by this brief.
