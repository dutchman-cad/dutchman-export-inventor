# Inventor shared kinds

## Status

Partial; the requested exact reader slice is blocked. No fixture flips are claimed.
No private source geometry or recipes were copied into this repository.

- Combine: added definition/feature fallback reads for BaseBody, ToolBodies,
  Operation and KeepToolBodies. These are candidate probes, not claims of 2016
  availability. Missing fields refuse by name. Shared-kind serialization validates
  operations and distinct nonempty body identities. Reader still refuses because
  Inventor body names have no established correspondence to replay body names;
  passing them through could select the wrong body.
- Thread: refused by name; independently audits thread information, selected face,
  depth and modeled state. Missing modeled state must never imply cosmetic.
- Face draft: refused by name; audits selected faces, pull, angle, neutral plane
  and direction. Neutral geometry and sign mapping remain unverified.
- Rib/web: refused by name; audits profile, thickness, side, extent, direction and
  web distinction. No default rib/web choice or thickness side is inferred.
- Emboss: refused by name; audits profile, depth, mode, selected face and wrap.
  Exact wrapping and mode translation remain unverified.
- Loft: existing named refusal retained. R12 P11a/P11b evidence confirms Sections,
  LoftRails, Closed and Operation reads, but not endpoint conditions or section
  correspondence. No expected flip for P11a/P11b.
- Coil: existing reader/refusal retained. DE-13 private fixture bundle and earlier
  feat-a notes do not establish an exact native section/axis/end mapping.
  X10a through X10g remain blocked; no expected flips.
- Variable/setback fillet: existing named refusal retained. P04d/P04e remain
  blocked on interpolation/orientation and source input edge recovery.
- Extrusion options: existing taper/from-to refusals retained. Shared command
  availability does not prove taper sign, two-side behavior or source face mapping.

Earlier lane evidence consulted via git show for exp-inv-feat-a, exp-inv-feat-b
and exp-inv-sheetmetal. Private R12 results were summarized by feature. Additional
field names above are explicitly fallback probes; unavailable fields do not
license emission. The owner goal of all fixtures matching is not achieved.

## Validation

- git diff --check passed.
- Synthetic C# tests added for each newly audited feature, combine operations,
  serialization, invalid identities and missing required modeled state.
- C# compilation/execution pending Windows/CI: no .NET compiler here.
- No cargo or buildq jobs run. No new successful geometry construct is claimed,
  so no new model/golden pair was added. Existing geometry goldens not rerun.
- Still needed: verified Inventor option/geometry reads, reader implementation,
  synthetic reader success tests, model/golden coverage, Inventor re-export and
  source mass/face scoring for every blocked construct above.

## Shared changes

None. Schema, emitter, golden files and model fixtures remain byte-identical.
