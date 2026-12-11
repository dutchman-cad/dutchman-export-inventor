# Corner round input sets

Cause: the reader guessed a CornerRoundEdgeSets collection and feature-level
Radius/Edges. Inventor 2016 exposes neither. CornerRoundDefinition indexes the
sets directly, so all five fixtures refused before exporting their rounds.

Verified members used: CornerRoundFeature.Definition;
CornerRoundDefinition.EdgeSetCount and EdgeSetItem[Int32] (get_EdgeSetItem);
CornerRoundEdgeSet.Radius (Object) and Edges (EdgeCollection);
EdgeCollection.Count and Item[Int32] (Object, cast to Edge).
The private interop listing has not been copied into the repository.

The reader now walks all sets using one-based indices, pairs each radius with
its own selected input edges, and emits the existing constant-radius fillet
representation. Radius accepts the existing ParameterValue handling for scalar
or parameter objects. Input points are read with the feature rolled back;
the existing finally-based restoration remains in place. Conversion from cm
to mm remains in ModelBuilder.Fillet. Empty sets, nonpositive/nonfinite radii,
and sets without edges refuse the entire feature rather than emitting a subset.

Rows expected to lose the CornerRound refusal and flip to matches: S07a, S07b,
S07c, S15a, S15b. This expectation still needs the real Inventor fixture rerun
and mass comparison; no measured match claim is made here.

Tests added to the C# core runner: one-based multiple-set enumeration, distinct
radii and edge points through mm serialization, empty definitions, invalid
radii, empty edge selections, and failure in a later set. Updated refusal audit
to name the actual definition/count members. Existing rollback tests cover
restoration on failure.

Validation: git diff --check passed. No cargo was run. This machine has no
C# compiler/runtime (dotnet, mcs, mono), so executable tests remain for GitHub
CI's C# unit-test job. The add-in must also be compiled against the Inventor
2016 interop on Windows and the five fixtures rerun there.

Shared crates/solidcraft-emit, model-schema, tests/golden and tests/models are
unchanged; no shared schema or emitter change is required.
