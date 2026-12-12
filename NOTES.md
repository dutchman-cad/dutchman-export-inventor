# Flange corner mapping

Implemented definition-level ApplyAutoMitering and MiterGap reads with actual
CornerOptions.CornerReliefShape and CornerReliefSize members. Round and tear map
to feature overrides; square remains a named refusal because rectangular relief
has no established exact equivalence. Attachment rollback is preserved.

Shared changes to mirror to Fusion: solidcraft-emit accepts validated round/tear
corner overrides with an explicit nonnegative gap in relief_rule. Added the
synthetic sheet_flange_corner model, golden, and golden test. The schema uses
existing open parameters and relief_rule objects.

Validation: SolidCraft 0.61 replay of the new golden exited 0. C# fake-object
assertions cover gap/size units, supported shapes, unsupported shapes, disabled
auto-mitering, and endpoint clearance. Rust and C# test execution remains for CI;
no cargo build or test was run on fleet.
