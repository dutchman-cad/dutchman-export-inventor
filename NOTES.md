# Crossed profile regression

The region-to-loop optimization gated exact picks on a difference between
ProfileEntity.Curve and its parent sketch curve. That is insufficient: a profile
occurrence can expose its underlying curve, and a closed outer boundary can
contain several cells of the sketch arrangement. Selecting that boundary then
selects more area than the source region selection.

Line occurrences now use their profile endpoint geometry. Every all-line profile
is checked against the line arrangement, including when the whole-curve comparison
reports no trimming. Split boundaries, trimmed pieces, and additional cells use
exact interior picks; ordinary rectangles retain loops. Closed curved loops and
hole loops retain their topology. Trimmed curved boundaries explicitly refuse
with profile_region_selection_mismatch rather than adding replacement curves.
Exact point selection for trimmed curved boundaries remains unimplemented.

The neutral model carries source_region_count for profile features. Model
serialization refuses a reduction in source regions, and the emitter refuses a
count reduction or mixed point/loop picks (which otherwise lose point selections).
The count guard cannot detect area inflation in older models without source
metadata; the extractor's arrangement check handles the crossed-line case.

Validation:
- cargo fmt --all and git diff --check passed.
- Existing crossed_rectangle Rust golden evaluated directly with SolidCraft
  0.60.1: two sketch profiles, one body, 12000 mm3 volume, no feature errors.
  Log: .lane/crossed-eval.log (private, ignored).
- Added C# checks for crossed cells, a plain rectangle, retained inner-circle
  hole topology, and named refusal on collapsed regions; added Rust refusal tests
  and source count metadata to the crossed golden input.
- buildq refused the targeted Rust test because public-code tests must run in
  draft GitHub CI. C# compiler/runtime is unavailable on this machine.
- CI still needs to compile the Inventor adapter against its SDK and run both
  test runners. Private X03/X07 fixture regeneration still requires Inventor.
