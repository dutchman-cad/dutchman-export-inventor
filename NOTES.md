# Flange follow-up

This is a conservative diagnostic change, not completed flange support.

The extractor now audits attachment edge/face candidates, extent distance and
 direction, bend radius, per-edge width extent/offset candidates, and corner
miter/gap/relief candidates before the existing reader can stop at its first
refusal. Missing API properties are explicitly unavailable, distinct from null.
The candidate property paths are probes, not verified Inventor 2016 API contracts.
An audit's `read` marker proves only property access, not semantic translation.
No CAD values are inferred from saved unsupported fixtures.

Emission is deliberately refused even if the old edge reader would succeed:
its corner and per-edge defaults have not been verified against the source.
This reduces coverage to prevent silently replacing source settings with target
sheet-rule defaults. Attached contours remain refused. The target contour mode
creates a body and is not an attachment operation; path_flange is line-only.

Blocked: complete typed Inventor attachment, per-edge extent/offset and corner
mapping needs the Inventor API contract/runtime, including resolved style and
enum semantics. No Inventor interop reference, runtime or C# toolchain is present
in this worktree/environment. Windows fixture validation remains required.
The requested complete reader and exact emission are not claimed as done.

Validation:
- Added synthetic C# assertions for continued reads after a missing attachment,
  null versus unavailable, and coverage of extent, radius, width/offset and corner
  probes. Not executed: no dotnet or mcs installed.
- Inspected installed SolidCraft 0.60.1 flange command schemas.
- Direct CLI evaluation: all 17 tests/golden/*.solidcraft.json passed. Logs under
  .lane/golden-eval/. These exercise existing command forms; no new form emitted.
- git diff --check passed.

Shared emitter/model schema: unchanged. ModelBuilder adds diagnostic probing only.
