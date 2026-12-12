Inventor corner verification gate

Required shared-file changes:
- addin/core/FlangeCompatibility.cs: remove the unverified round/tear mapping and provide named corner/seam refusals for the Inventor boundary.
- addin/tests/Program.cs: replace mapping assertions with fake-object refusal coverage.

The shared Rust emitter, neutral schema and synthetic fixtures are unchanged.
They describe command syntax and cannot establish Inventor geometry equivalence.

Validation: git diff --check. Add-in logic tests await Windows GitHub CI.
No Inventor or SolidCraft volume measurements were available in this lane.

Inventor mirror replay lane

Changed addin/core/ModelBuilder.cs and addin/tests/Program.cs: require exported,
unsuppressed mirror parents and test missing, refused, suppressed, and duplicate
sources. Normalize Inventor feature enum names in the reader.
No crates/solidcraft-emit, model-schema, tests/golden, or tests/models changes.
SolidCraft 0.62 hole and fillet explicit-reflection comparisons pass; flange
replay is blocked by the target command's named refusal. Windows fake-object
and Inventor 2016 integration tests remain for CI/the target machine.
