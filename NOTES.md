# Shared exporter synchronization

Combined the shared changes from Inventor `origin/inv-hidden-bodies` and Fusion
`origin/fusion-owner-readerr` on the `inv-r7s` base. Only `crates/solidcraft-emit`,
`model-schema`, `tests/golden`, and `tests/models` participate in synchronization.
The Inventor CLI info-printing change is exporter-specific and excluded; addin/
is untouched.

## Conflicts resolved

- `crates/solidcraft-emit/src/lib.rs`: three Inventor conflicts. Adopt the
  inherited `shown` visibility calculation, pass it through recursive placement
  flattening instead of the base's child mutation, and remove the base's obsolete
  hidden-occurrence warning in favor of named body visibility and informational
  loss reporting. Retain all unrelated base functionality. Both Fusion changes
  (assembly warning propagation and exact-body-identity refusal text) merge here.
- `crates/solidcraft-emit/tests/golden.rs`: two Inventor conflicts. Use the
  branch's hidden-occurrence geometry/visibility tests and its unnamed-body Info
  assertions, replacing the base test for the superseded warning behavior.
  One Fusion append conflict: retain every base unfold/refold, sheet, and contour
  test and append both Fusion ownership/body-identity tests. The Fusion branch's
  old hidden-occurrence refusal test is superseded by the Inventor branch's tests,
  exactly as in the Inventor diff.
- `tests/models/assembly_hidden.json`: four conflicts. Use the Inventor branch's
  named-body fixture, including body identity, volume, and placement values.
- `tests/golden/assembly_hidden.solidcraft.json`: two conflicts. Use the Inventor
  branch's matching body name and trailing visibility command. Both conflicted
  fixture files equal the Inventor branch byte for byte; no additional expectation
  changes were introduced. The new hidden_body model and golden are also exact
  copies from that branch.

## Validation and Fusion handoff

- `cargo fmt --all -- --check`: passed.
- `git diff --check`: passed.
- All model and golden JSON files parse.
- Test-name comparison preserves both branches' tests and all base tests except
  the hidden-occurrence test intentionally superseded above.
- `.lane/inv-shared-sync2.fusion.patch` is a full-index binary-capable no-index
  diff against an archive of Fusion `origin/fusion-bundle-5` shared directories.
  Applied to a fresh archive copy, it produces byte-identical contents for all
  265 shared files. Exporter-specific crates are excluded.
- Requested delivery to `/var/home/ray/builds/codex-jobs/inv-shared-sync2.fusion.patch`
  is blocked by the lane's write restriction. The complete patch is available at
  the `.lane/` path above for collection.
- Runtime tests were not run: the brief permits no cargo except fmt. CI remains
  responsible for compilation and runtime tests.
