Inventor corner verification gate

Required shared-file changes:
- addin/core/FlangeCompatibility.cs: remove the unverified round/tear mapping and provide named corner/seam refusals for the Inventor boundary.
- addin/tests/Program.cs: replace mapping assertions with fake-object refusal coverage.

The shared Rust emitter, neutral schema and synthetic fixtures are unchanged.
They describe command syntax and cannot establish Inventor geometry equivalence.

Validation: git diff --check. Add-in logic tests await Windows GitHub CI.
No Inventor or SolidCraft volume measurements were available in this lane.
