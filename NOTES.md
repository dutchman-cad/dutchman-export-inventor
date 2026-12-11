# Shared hem model extension

The following files are shared with dutchman-export-fusion and must be copied
byte-for-byte there when synchronizing this self-contained `sheet_hem` addition:

- crates/solidcraft-emit/src/lib.rs
- crates/solidcraft-emit/tests/golden.rs
- model-schema/model.schema.json
- tests/models/sheet_hem.json
- tests/golden/sheet_hem.solidcraft.json

No Fusion checkout was modified by this lane. The extension adds a separate
feature kind and does not change existing feature behavior.
