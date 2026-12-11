P20b silent multibody cut
========================

Cause and evidence
------------------
The Inventor 2016 full4 P20b.model.json records two disjoint 10 x 20 x
10 mm blocks. Extrusion3 is a negative through-all cut from Sketch3 at
z=10, spanning x=-15..15 and y=15..25. Its rectangular tool intersects
both blocks geometrically, but the source result preserves Solid1 at
2000 mm3 and cuts only Solid2 to 1750 mm3 (areas 1000 and 950 mm2).
P20b.eval.json instead reports both replay blocks at 1750 mm3 and
950 mm2. The model's cut has no affected-body target and warnings is
empty; P20b.log contains only the model path. This is lost feature body
scope, not a units, extent, or sketch-plane error.

Fix
---
The exporter now refuses boolean operations without a verified unique
solid target using the named BooleanBodyScope reason. Operation dispatch
covers extrude, revolve, sweep, coil, and loft; holes have the same guard.
The existing feature exception handler emits both a named unsupported
item and an export warning. New-body operations remain supported.
No guessed target or shared emitter/schema change is introduced.

The guard uses the final solid-body count and conservatively remembers
new-body operations encountered in the timeline. Thus a later merge does
not hide earlier multiple targets. Suppressed or failed producers can
cause additional conservative refusals. This is deliberately broader
than just partially selected cuts: even an all-body selection needs a
verified source-to-replay body mapping before it can be claimed exact.
This is a body-scope check, not a general proof of geometric equivalence.

Expected rows
-------------
Both P20b rows identified in summary.txt should change from silent=true
with an empty export_warning to a named Extrusion3 / ExtrudeFeature
BooleanBodyScope warning and unsupported cut. The uncut partial result
is not claimed to match source mass properties. Other ambiguous
multibody booleans may also change to explicit warnings.

Validation and limits
---------------------
Added BooleanBodyScopeTests to the existing C# runner: single-solid
booleans pass; zero, two, and three solids refuse cut/join/intersect by
name; new-body creation in a two-solid document remains allowed.
git diff --check passed. No cargo was run. This host has neither dotnet
nor mcs, so C# execution remains for the draft's existing Windows CI
logic-test job. Inventor 2016 re-export of P20b and mass comparison remain
pending on the Windows machine. The SurfaceBodies / IsSolid reads reuse
APIs already present in this extractor; they could not be compile-checked
against the real Inventor 2016 interop here (only XPS has that interop).
Shared crates/solidcraft-emit, model-schema, tests/golden, and tests/models
are unchanged.
