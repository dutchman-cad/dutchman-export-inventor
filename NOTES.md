Curved regions and partial revolves

The profile reader retains containment boundaries from each actual ProfileEntity occurrence, including trimmed arcs and full circles. Trimmed curved and mixed profiles use interior point selections. The emitted exact_regions flag is supplied by the existing point-profile emitter.

Containment uses parity over chord segments of the actual trimmed boundary. Circular chord sagitta bounds are retained per loop. Candidates offset from edge midpoints must clear every chord by more than four times that bound (and an absolute tolerance), so a point cannot fall across the true circular boundary. Holes participate in parity and clearance. An unresolvable narrow region fails explicitly rather than guessing a boundary pick.

Revolves enumerate f.Profile's selected ProfilePaths rather than constructing a profile from the sketch. Each selected region now receives a verified point, including straight loops; unused sketch regions remain unselected. Existing source-region counts and connectivity topology are retained.

Validation: all 33 tests/golden/*.solidcraft.json scripts passed with the released SolidCraft 0.60.1 CLI using --script-relative. Added circle-with-chord, crossed-circle arcs, annulus, and partial-sketch revolve scripts. The repeatable runner and result summary are in .lane/. Added C# containment tests for circle-with-chord, crossed arcs, and annulus. C# execution and Inventor interop compilation remain for CI: this machine has no dotnet or mcs. No private fixture evidence is included. Actual Inventor extraction of the nine deferred parts still needs verification on an Inventor host; synthetic CLI success does not establish those reader results.
