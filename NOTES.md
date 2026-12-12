# Lane notes

The brief's missing-schema fallback applies: docs/drawings.md records the drawing
contract requirements. No `.idw` extraction or fake drawing tests were added.
README.md and CHANGELOG.md explain the current limitation.

Shared paths were compared byte for byte with ../fusion-b7-sync:

- crates/solidcraft-emit: 3 files, identical.
- model-schema: 1 file, identical.
- tests/golden: 137 files, identical.
- tests/models: 130 files, identical.

Shared changes: none. No synchronized Fusion changes are required.

Validation: parsed the schema and inspected both exporters and the emitter.
Documentation whitespace and Oxford comma checks are run before handoff.
No build or test job was started for this documentation-only fallback.
Future implementation needs fake drawing tests and Windows recipe replay as
specified in docs/drawings.md.
