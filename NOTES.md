# Inventor coil slice

## Construct status

- Done: feature-first CoilFeature reads, with Definition fallback and explicit lists of every attempted property name on dispatch failure. DE-13 evidences ExtentType, Profile, AxisEntity, Extent, ClockwiseRotation, AxisDirectionReversed, FlatStartType, FlatEndType, TaperAngle and Operation. Extent member names Pitch, Revolutions (fallback Revolution/RevolutionCount), Height are provisional pending the property-dump probe; missing members refuse rather than infer defaults.
- Done: pitch/revolution (20744), revolution/height (20745), pitch/height (20746) modes derive the two native helix dimensions. Only relevant extent parameters are read. AxisDirectionReversed is preserved directly, without the previous inversion of an assumed AxisDirection property.
- Done: complete single circular sections emit the existing shared coil_native kind. Work axes and straight sketch axes are read in model coordinates. Diameter, section diameter, pitch and base convert cm to mm. Supported start frame is +Z axis, +X radial section center, profile plane parallel to XZ; translated bases are supported. Rotation, reversal and operation are preserved.
- Refused by name: spiral/unknown ExtentType; nonzero/nonfinite TaperAngle; FlatStartType/FlatEndType transitions; noncircular or multiple/holed Profile; nonstraight AxisEntity; other start frames. No default ends, axis, operation, taper or dimensions are fabricated. Supporting further sections/frames needs exact native section and phase mappings.

## Fixtures

- X10a, X10b, X10c, X10d, X10e, X10f, X10g: all previously failed at the obsolete Definition reader. Each now reaches feature-level coil decoding. No individual flip is asserted until Inventor re-export identifies its section/frame/options and confirms the provisional Extent members. Circular natural-end variants in the supported frame are candidates; taper, flat ends, spirals and other sections retain explicit refusals.
- DE-13 controls: C01/C02/C03/C05/C08 are supported geometry candidates; C04 spiral, C06 taper and C07 flat ends remain refused. C08's isolated coil dimensions evaluated through the released native command give volume 5921.762640653616 mm3, faces 3, matching the recorded Inventor coil 5921.7626 mm3, faces 3. This validates geometry for those dimensions, not COM dispatch or the entire X10 set. Private input files were not copied into tracked files.

## Validation

- Released SolidCraft 0.60.2 CLI: new coil_native_inventor golden evaluates successfully (two closed bodies; coil 4145.233848457533 mm3, 3 faces), including clockwise and reversed flags and a translated base.
- Released CLI: scratch DE-13 C08 dimensional comparison passes at the precision of recorded source measurements (see above).
- Synthetic C# tests added for feature-level and alternate dispatch, all attempted-name diagnostics, three extent modes, units, base, handedness/reversal, spiral/unknown mode, flat ends, taper, and invalid dimensions. Not executed: no .NET compiler on this host. Windows CI must compile the interop reader and run the test runner.
- Rust golden test added; not executed here under the no-cargo lane rule. CI must check emitted golden equality and compile Rust. No buildq job submitted.
- Still required: Windows Inventor export and scorer mass/face comparisons for X10a-g, plus the pending extent property dump. No full suite run locally.

## Shared changes

Additive shared files for the lead to mirror byte-for-byte into Fusion:

- tests/models/coil_native_inventor.json
- tests/golden/coil_native_inventor.solidcraft.json
- crates/solidcraft-emit/tests/golden.rs

No new shared kind or schema change is needed: coil_native already defines this contract.
