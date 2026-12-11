# Mirror plane export: round 2

Cause: ReadMirror requested MirrorPlane, which is not an Inventor 2016
MirrorFeature member. The full4 evidence records DISP_E_UNKNOWNNAME for this
read in P09a, P09b, P29a, X14a, and X14b.

The updated private interop listing confirms MirrorFeature.MirrorPlaneEntity
(Object, get/set), get_MirrorPlaneEntity(), and ParentFeatures
(ObjectCollection, get/set). It lists no MirrorFeature.Definition; the existing
FeatureInput helper falls back from Definition to the feature per member.
ReadMirror now requests MirrorPlaneEntity, so that fallback reads the actual
Inventor 2016 member. No guessed MirrorFeatureDefinition is needed.

Geometry handling remains exact: require a WorkPlane, resolve its Plane
(existing Geometry fallback), then export the plane's RootPoint in millimetres
and normalized Normal through ModelBuilder.MirrorPlane. Offset and oblique
planes are retained rather than reduced to a principal-plane label. Other
entity types remain explicitly unsupported; no approximation was added.

Regression coverage added to the add-in logic runner: a legacy mirror with
only MirrorPlaneEntity (no Definition or MirrorPlane), entity identity,
missing/null entity refusal with the actual member named, and offset oblique
plane serialization with centimetre conversion and normal normalization.

Expected rows to flip past the MirrorPlane read failure: P09a, P09b, P29a,
X14a, X14b. A real Inventor rerun must establish final mass-property results:
feature parents still fail explicitly because joined feature-mirror replay is
not exact in the current consumer. Body-parent mirrors can reach plane export.

Checks: git diff --check passed. No cargo, build, or executable tests ran;
dotnet is unavailable on this machine. Add-in logic tests await Windows CI;
XPS compilation and the five real Inventor fixture reruns remain to be done.
Shared crates/solidcraft-emit, model-schema, tests/golden, and tests/models
are unchanged. The private interop listing was not copied into the repository.
