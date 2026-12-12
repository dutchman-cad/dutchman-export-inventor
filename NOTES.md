# Hidden bodies and occurrences

- Read SurfaceBody.Visible into neutral solid body records without filtering solids.
- Hidden occurrences are no longer refused. Hidden state of a parent now reaches
  every part below it when the assembly is flattened.
- The shared emitter (`solidcraft-emit`) writes hidden bodies and occurrences
  like visible ones, then hides them with `browser.visibility {"items":[...],
  "visible":false}`. Geometry and mass are unchanged. No Info note is printed for
  a visibility that is reproduced.
- Naming, from the 0.61 schema: `items` takes body names; `paths` takes numeric
  occurrence ids, which a script cannot know (replay gave the first copy id 2 and
  the second id 5, not predictable from the commands). So a hidden occurrence is
  hidden by hiding all its bodies by name: `Plate__component_1` for the first
  placement and `Plate__component_1 (__inv_component_1:2)` for a copy (verified
  by replay). Only bodies a command created under a known name (extrusion
  `body_name`, base STEP) have a name; a hidden body or occurrence without known
  names stays visible with a named Info note (the earlier fallback).
- Tests: the "no visibility command" assertions are changed because they asserted
  the old fallback for named bodies. Equal-geometry tests remain (hidden script
  equals visible script minus `browser.visibility`); the old fallback tests now use
  unnamed bodies. Added goldens `hidden_body` and `assembly_hidden`.

Replay with solidcraft-cli 0.61.0 (`solidcraft-cli run tests/golden/<x>.solidcraft.json`):
hidden_body exit 0, assembly_hidden exit 0, box exit 0, assembly_instances exit 0.
Totals of the hidden goldens equal their visible twins (12000 and 24000 mm3,
15.48 and 30.96 g). A follow-up query showed hidden_bodies listing the copy.

Fusion mirror: this is a change to the shared emitter. The Fusion exporter should
carry the same: `Emitted` gained `named_bodies`, `hidden_bodies`,
`all_bodies_named`; `flatten_placements` takes a `shown` flag; hide commands are
written per placement.

Checks: `cargo fmt --all` passes. cargo test and clippy were not run: this host
runs no cargo and buildq refuses this public repo (GitHub CI runs them). The
goldens were written by hand and replayed, not produced by the emitter, so CI
must confirm the emitted scripts match. C# 5 compilation and Inventor
validation still need Windows.
