# Inventor solid features A

## Evidence and extrusion groups

Round 12 results grouped before implementation (12 extrusion failures):
- X01a/b, X02c, X03b/c: disconnected profiles retained as one Inventor body with multiple lumps; refused because the target splits bodies.
- X09a: ellipse/spline profile; refused because exact curves are unavailable.
- X11a/b, E01d: To entity is not a target body face; refused.
- E01e: From/To entity topology unavailable; refused.
- E01f: taper sign/corner equivalence unverified; refused.
- E01c: two-sided directions are not opposite. Now converted to a named unsupported feature instead of escaping as an emit failure. Geometry remains refused.
- E03e (additional surface extrusion): open profile; remains refused.

## Construct status

- Extrusion: named two-sided direction refusal fixed. Other groups above remain refused; no approximation added. No mass-match flips claimed.
- Revolution: profile line/arc endpoints now come from the actual trimmed ProfileEntity.Curve geometry, avoiding nullable StartSketchPoint/EndSketchPoint wrappers. Null selected profiles receive an explicit refusal. Expected candidate flips: P02a/b, X13a/b if the recorded null dereference came from endpoint wrappers; requires Inventor re-export to confirm. Other revolve extent/axis limitations remain unchanged.
- Shell: corrected Inventor 2016 dispatch to ShellDefinition.FaceSetCount and InputFaces, verified against the private DE-06 probe's ReadShell and FaceSets functions. Nonuniform thickness remains refused. Synthetic dispatch tests cover zero and nonzero sets, input face identity, and missing faces. Added outside-shell model/golden. Expected candidate flips: P06a/b, subject to source mass/face scoring.
- Sweep: independent source-field audit added when reading fails, preserving feature name and option availability. Existing guarded planar path mapping remains. P10a/b, P14a/b remain blocked on verified 2016 property definitions and orientation/path equivalence; no claimed flips.
- Coil: independent audit reads the 2016 feature-level ExtentType, Profile, AxisEntity, Extent, ClockwiseRotation, AxisDirectionReversed, FlatStartType, FlatEndType, TaperAngle and Operation even if the existing Definition reader fails. Feature-level names are evidenced by private DE-13 probe. X10a-g remain blocked on extent object definitions and exact start/end/rotation mapping; no claimed flips.
- Loft: P11a/b remain refused by feature name with sections/rails/closed/operation read audit. End conditions and section correspondence have no verified exact mapping; no claimed flips.

The complete slice acceptance is not achieved: sweep, coil, loft and the refused extrusion groups still need exact mappings. No 2016 interop/type-definition source was available in this worktree; private probe code supplies only partial API evidence. No source fixture geometry or private recipe was copied into the repository.

## Checks

- git diff --check passed.
- solidcraft-cli 0.60.2 eval of inventor_shell_outside.solidcraft.json passed: 11 faces, volume 2784 mm3, area 5716 mm2, no timeline errors.
- C# synthetic tests added; execution/compilation pending Windows or CI (.NET unavailable here).
- Rust compilation and model-to-golden comparison pending CI; no cargo run.
- All expected flips require Inventor re-export and source mass properties/faces comparison.

## Shared changes

Additive files to mirror byte-for-byte to the Fusion repository:
- tests/models/inventor_shell_outside.json
- tests/golden/inventor_shell_outside.solidcraft.json

No schema or Rust emitter changes.
