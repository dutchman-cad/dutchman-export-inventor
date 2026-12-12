Inventor corner verification gate

Required shared-file changes:
- addin/core/FlangeCompatibility.cs: remove the unverified round/tear mapping and provide named corner/seam refusals for the Inventor boundary.
- addin/tests/Program.cs: replace mapping assertions with fake-object refusal coverage.

The shared Rust emitter, neutral schema and synthetic fixtures are unchanged.
They describe command syntax and cannot establish Inventor geometry equivalence.

Validation: git diff --check. Add-in logic tests await Windows GitHub CI.
No Inventor or SolidCraft volume measurements were available in this lane.

Inventor unequal loft section edges

- Retain the conservative refusal: no exact cross-kernel correspondence is proven.
- Report both section numbers and counts and suggest splitting the smaller section.
- Shared add-in changes to mirror: addin/core/LoftWallCompatibility.cs and addin/tests/Program.cs.
- crates/solidcraft-emit, model-schema, tests/golden, and tests/models are unchanged.
- Review details and schema availability limits: docs/inventor-loft-mapping.md.
- Validation: Oxford comma check reports 0 missing commas; git diff --check passes.
- C# fake-input tests await Windows CI; no dotnet, mono, or mcs is installed here.
- SolidCraft 0.62 schema inspection and native P11a/P11b shape verification remain unavailable in this lane.
