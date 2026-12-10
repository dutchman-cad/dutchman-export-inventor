Inventor miscellaneous feature coverage

Added reader paths for CornerRound selected edges/radius, work-plane body Split,
uniform inside/outside Shell and one-direction kToExtent targeting a body face.
Lengths and pick points convert Inventor cm to mm. Other split tools, face splits,
shell thickness overrides and two-direction To extents are explicitly refused.
Variable-radius fillets now name the missing exact interpolation/orientation mapping;
variable fillet translation remains blocked pending an exact Inventor law mapping.

Shared changes: solidcraft-emit adds shell and To Object extrusion dispatch only;
model-schema adds shell kind and To extent. Existing split/fillet emission is reused.
Synthetic models and matching command goldens cover shell, split and To Object.
All 20 tests/golden/*.solidcraft.json evaluated with SolidCraft CLI 0.60.1.
cargo fmt and git diff --check passed. buildq refused the targeted golden test:
public code must use draft GitHub CI. Rust tests remain to run in CI.

Windows/ROG follow-up required: compile the add-in against Inventor interop and
verify Definition/selected-edge, shell thickness-set and split input API access on
real source documents. These new reader paths have not been exercised against
Inventor here. Synthetic success establishes command validity only; it does not
establish real-part parity. No saved refused fixtures were treated as API evidence.
