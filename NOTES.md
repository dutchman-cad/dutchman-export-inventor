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
Inventor unequal loft section edges

- Retain the conservative refusal: no exact cross-kernel correspondence is proven.
- Report both section numbers and counts and suggest splitting the smaller section.
- Shared add-in changes to mirror: addin/core/LoftWallCompatibility.cs and addin/tests/Program.cs.
- crates/solidcraft-emit, model-schema, tests/golden, and tests/models are unchanged.
- Review details and schema availability limits: docs/inventor-loft-mapping.md.
- Validation: Oxford comma check reports 0 missing commas; git diff --check passes.
- C# fake-input tests await Windows CI; no dotnet, mono, or mcs is installed here.
- SolidCraft 0.62 schema inspection and native P11a/P11b shape verification remain unavailable in this lane.

Inventor rational NURBS

Changed shared addin/core/SketchCurveCompatibility.cs and addin/tests/Program.cs;
mirror these reader validations and fake-object tests to the other exporter.
No changes to crates/solidcraft-emit, model-schema, tests/golden, or tests/models.
The schema supports positive weights for degrees 1-9 and the emitter copies
spline fields unchanged. Removed only the unsupported degree-two restriction.
Fake tests cover rational quadratic circles, cubics, degree nine, invalid degree,
periodic and unclamped curves, nonpositive weights, and inconsistent rational flags.
Windows add-in tests and Inventor 2016 X09a/replay verification remain for CI
and the runtime host; this machine has no .NET or Mono runner.

Inventor flange bend positions

Changed addin/core/ModelBuilder.cs, addin/inventor/Extractor.cs, and addin/tests/Program.cs.
These read an Inventor-only API, so there is nothing to mirror to the Fusion exporter.
No changes to crates/solidcraft-emit, model-schema, tests/golden, or tests/models.
C# tests await Windows CI, and a replay of the corrected script in SolidCraft is still needed.
