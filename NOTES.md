# Loft mapping

Cause: ReadLoft preferred the feature's generic Type over LoftType, expected
section.Profile instead of direct Profile entries in Sections, and looked for
conditions on section objects instead of the definition's first/last conditions.
Optional probing could silently discard endpoint constraints.

Implemented: definition-based regular loft extraction, ordered direct Profile
sections, exact free endpoint validation, explicit refusals for closed lofts,
non-regular topology, non-null custom mapping/centerline, and unmerged tangent
faces. Existing profile extraction and operation mapping remain in use.

Verified Inventor 2016 members used: LoftFeature.Definition;
LoftDefinition.LoftType, Sections, FirstSectionCondition, LastSectionCondition,
Closed, MapPointCurves, Centerline, MergeTangentFaces, Operation;
kRegularLoft and kFreeLoftCondition. No private member-list content was copied.

Blocked: LoftRails and MapPointCurves collection types have no member blocks in
the supplied list. Their Count/Item access and empty/default semantics cannot be
verified. Rail/centerline/area-graph lofts and non-null MapPointCurves therefore
remain refused; collection traversal was not guessed. Further mapping stops at
this evidence boundary. A non-null default MapPointCurves may conservatively
refuse even a regular loft until its collection API is supplied.

Rows targeted: P11a, P11b, P32a, P32b. Each is expected to lose the generic refusal
only if it is an open regular loft with direct sketch profiles, free endpoints,
null mapping/centerline and merged tangent faces. No individual row flip or mass
match is claimed without an Inventor rerun; the supplied summary does not expose
these option values. Other cases now name the precise unmapped option.

Tests added to LoftWallTests: valid regular/free options; unknown and constrained
conditions; rails, centerline, area graph and unknown types; last condition;
custom mapping; closed loft; centerline; unmerged tangent faces.
Validation: git diff --check passed. No cargo was run. C# tests and the XPS
Inventor build were not run on this machine. Still required: C# regression run,
XPS compilation, and export/mass comparison for all four fixture rows.

Shared crates/solidcraft-emit, model-schema, tests/golden and tests/models were
not changed.
