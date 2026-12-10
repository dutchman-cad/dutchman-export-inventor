# Remaining Inventor first refusals

Reproduce with `python3 scripts/group-inventor-refusals.py <private invexp-r6 directory>`.
The directory has 135 part models. The script reads their first active refusal,
which is the persisted result of the corresponding export log. Assembly logs are
excluded. It does not advance past a handled first refusal to count later failures.
66 first refusals belong to previously handled categories and are excluded.

| Remaining first refusal | Count |
| --- | ---: |
| Fillet COM read failure | 6 |
| Fillet variable radius | 2 |
| Chamfer COM read failure | 7 |
| Trimmed curved extrusion profile | 5 |
| Revolve partial sketch read | 4 |
| Mirror | 2 |
| Loft | 2 |
| From-to extrusion | 1 |
| Tapered extrusion | 1 |
| Open extrusion profile | 1 |
| Sheet face joining existing body | 1 |
| Ellipse/spline sketch | 1 |

The two largest feature groups are fillets (8) and chamfers (7).

## Implemented

Both readers now refuse failed or null COM reads by feature and property path
(`Chamfer_read` or `Fillet_read`), retaining the original cause. Definitions,
edge collections, counts, pick points, and radii/distances are covered. Unsupported
chamfer definitions are refused before equal-distance-only properties are read;
variable-radius fillets remain explicitly refused by name. No COM failure is
interpreted as permission to emit approximate geometry.

Moved equal-distance chamfer construction into the tested core builder. Chamfer
distances, fillet radii, and edge points must be finite and valid. Supported
values retain the existing mm conversion and exact neutral shapes.

Synthetic C# tests cover successful reads, failed reads, null reads, conversion,
unsupported chamfer definitions, and invalid distances/radii. Two Inventor-source
model/golden pairs reuse the established supported chamfer and fillet command
sequences, with a Rust equality test. These are synthetic, not fixture re-exports.

Inspected the released 0.60.1 `commands chamfer --schemas` and
`commands fillet --schemas` contracts. No shared Rust emitter changes were needed.
Fusion mirror list: none for the emitter; the core builder validation and named
reader diagnostics can be mirrored independently if Fusion wants those checks.

## Validation

- All 28 `tests/golden/*.solidcraft.json` evaluated successfully with the supplied
  SolidCraft 0.60.1 executable. Logs and exit results are in `.lane/`.
- `cargo fmt --all -- --check`, `git diff --check`, and prose lint passed.
- Targeted Rust test submitted through buildq; refused by its public-code CI
  policy. Run `cargo test -p solidcraft-emit inventor_edge_readers_match_goldens`
  in GitHub CI.
- C# execution remains for Windows CI: this machine has no dotnet, mono, or mcs.
- Inventor COM readers require Windows add-in compilation and a fixture re-export.
  This change provides named refusals for unreadable definitions; it does not
  claim that the 15 affected private parts now export exact geometry.
