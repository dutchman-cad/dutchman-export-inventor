# Shared-file synchronization

The following changes must be mirrored into dutchman-export-fusion to keep shared
files byte-identical:

- crates/solidcraft-emit/src/lib.rs: place hidden leaves and report visibility loss;
  propagate hidden parent visibility to leaves.
- crates/solidcraft-emit/tests/golden.rs: hidden occurrence warning regressions.
- tests/models/assembly_hidden.json: synthetic hidden occurrence model.
- tests/golden/assembly_hidden.solidcraft.json: full geometry and placement golden.

No model-schema changes. The Fusion worktree was not modified in this lane.
