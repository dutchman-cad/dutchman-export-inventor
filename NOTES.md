# inv-r6 integration

Integrated origin/inv-asm-joints (dd34be9, followed by its notes cleanup)
into inv-r5 by file edits; git metadata was left untouched.

## Conflicts

The only textual conflict was in crates/solidcraft-emit/tests/golden.rs:
Inventor's flange/unfold/hem/nested-mate tests overlapped the hidden-occurrence
addition. Resolved using Fusion 4a2f96f's complete test file, which includes the
hidden-occurrence regression and stronger named-body tests, then retained both
Inventor-only flange tests. No expectations were loosened.

## Shared-file comparison

Compared against Fusion shared-unfold 4a2f96f1c4fe13ebf94e3dd2ddf865c9d4b1d257:
240 files match byte for byte across crates/solidcraft-emit, model-schema,
tests/golden, and tests/models. Exceptions retained from inv-r5:

- crates/solidcraft-emit/tests/golden.rs: exact Fusion contents followed by
  sheet_flange_60_datums_match_golden and sheet_flange_multiple_matches_golden.
  These preserve coverage of Inventor's measured height datums and multi-edge flanges.
- tests/models/sheet_flange_inner_60.json, sheet_flange_outer_60.json,
  sheet_flange_multiple.json: Inventor-only regression inputs absent from Fusion.
- tests/golden/sheet_flange_inner_60.solidcraft.json,
  sheet_flange_outer_60.solidcraft.json, sheet_flange_multiple.solidcraft.json:
  corresponding Inventor-only expected outputs, unchanged from inv-r5.

The emitter itself and the schema match Fusion exactly. This includes named-body
unfold/refold validation, sheet-face body_name propagation, hem handling,
hidden occurrence placement, nested-mate coverage, and the MSRV-compatible
replacement for is_none_or.

## Validation

cargo fmt --all -- --check and git diff --check passed. All shared JSON parsed.
Byte comparison and conflict-marker checks passed. Brace counts (opening/closing):
JointCompatibility.cs 14/14; AssemblyExtractor.cs 85/85; Extractor.cs 524/524;
Program.cs raw 967/964, excluding strings/comments 959/959;
lib.rs raw 681/681; golden.rs raw 258/258. All touched Rust/C# files have
balanced code braces; Extractor.cs was also checked despite being unchanged.
No build or runtime tests were run: only cargo fmt is allowed on this machine.
Rust golden tests, C# compatibility tests, and live Inventor validation remain
for CI/Windows. No buildq jobs are running for this lane.
