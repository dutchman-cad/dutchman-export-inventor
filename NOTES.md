# Inventor solid features B

## Exact R12 reasons grouped by feature

### Fillet

- P04a, P04b, P04c, X14a, X14b, X15b: `mass properties differ; export_warning="unsupported Fillet1: Fillet1: FilletFeature: Fillet_read: GetEndOfPartPosition (capture): Exception has been thrown by the target of an invocation.; Fillet_read: FilletFeature.Edges (input fallback): Unknown name. (Exception from HRESULT: 0x80020006 (DISP_E_UNKNOWNNAME)); FilletFeature.Faces fallback refused: generated face boundaries do not identify consumed input edges exactly; skipped"; silent=false`
- P04d, P04e: `mass properties differ; export_warning="unsupported Fillet1: Fillet1: FilletFeature: Fillet_read: GetEndOfPartPosition (capture): Exception has been thrown by the target of an invocation.; Fillet EdgeSetItem[1]: variable radius input fallback unsupported; FilletFeature.Faces fallback refused: generated face boundaries do not identify consumed input edges exactly; skipped"; silent=false`
### Chamfer

- P05a, P05b, X15a: `mass properties differ; export_warning="unsupported Chamfer1: Chamfer1: ChamferFeature: Chamfer_read: Definition.Edges: Unknown name. (Exception from HRESULT: 0x80020006 (DISP_E_UNKNOWNNAME)); skipped"; silent=false`
- P05c, P05d: `mass properties differ; export_warning="unsupported Chamfer1: Chamfer1: ChamferFeature: Chamfer_read: type fallback chain: Chamfer_read: Definition.ChamferType (new API): Edge_read: Definition.ChamferType (new API): Unknown name. (Exception from HRESULT: 0x80020006 (DISP_E_UNKNOWNNAME)); ChamferFeature.DefinitionType (feature fallback): Edge_read: ChamferFeature.DefinitionType (feature fallback): Could not load type 'Inventor.ChamferTypeEnum' from assembly 'Autodesk.Inventor.Interop, Version=20.0.0.0, Culture=neutral, PublicKeyToken=d84147f8b4276564'.; ChamferFeature.ChamferType (feature fallback): Edge_read: ChamferFeature.ChamferType (feature fallback): Unknown name. (Exception from HRESULT: 0x80020006 (DISP_E_UNKNOWNNAME)); Definition.Angle (distance-angle probe): Edge_read: Definition.Angle (distance-angle probe): Unknown name. (Exception from HRESULT: 0x80020006 (DISP_E_UNKNOWNNAME)); Definition.Distance1 (two-distance probe): Edge_read: Definition.Distance1 (two-distance probe): Unknown name. (Exception from HRESULT: 0x80020006 (DISP_E_UNKNOWNNAME)); Definition.Distance2 (two-distance probe): Edge_read: Definition.Distance2 (two-distance probe): Unknown name. (Exception from HRESULT: 0x80020006 (DISP_E_UNKNOWNNAME)); Definition.Distance (equal-distance probe): Edge_read: Definition.Distance (equal-distance probe): Unknown name. (Exception from HRESULT: 0x80020006 (DISP_E_UNKNOWNNAME)); skipped"; silent=false`
- P05e, P05f: `mass properties differ; export_warning="unsupported Chamfer1: Chamfer1: ChamferFeature: Chamfer_definition: kDistanceAndAngleChamfer: reference face is not mapped exactly; skipped"; silent=false`
### Rectangular Pattern

- P07a, P07b, X12a, X12b, X12c, S13b, S13c, S13d: `mass properties differ; export_warning="unsupported Rectangular Pattern1: Rectangular Pattern1: RectangularPatternFeature: could not be read: Unknown name. (Exception from HRESULT: 0x80020006 (DISP_E_UNKNOWNNAME)) (at InvokeDispMethod line 0); skipped"; silent=false`
### Circular Pattern

- P08a, P08b: `mass properties differ; export_warning="unsupported Circular Pattern1: Circular Pattern1: CircularPatternFeature: could not be read: Unknown name. (Exception from HRESULT: 0x80020006 (DISP_E_UNKNOWNNAME)) (at InvokeDispMethod line 0); skipped"; silent=false`
### Mirror

- P09a, P09b: `mass properties differ; export_warning="unsupported Mirror1: Mirror1: MirrorFeature: MirrorFeature: source topology and options have no verified exact mapping; Definition.MirrorPlane=unavailable, Definition.ParentFeatures=unavailable, Definition.SurfaceBodies=unavailable, Definition.RemoveOriginal=unavailable; skipped"; silent=false`

## Construct status

- Rectangular pattern: done, compatibility fix reads each input from Definition then the feature, retaining both failures if neither works. WorkAxis.Line and SketchLine.Geometry3d are read explicitly; straight edge geometry remains supported. Existing count, spacing versus fit, feature/body selection and compute guards remain. Suppressed occurrences are refused by `pattern_skipped_instances`; curved directions by `pattern_curved_path`. Expected candidates to flip: P07a, P07b, X12a, X12b, X12c, S13b, S13c, S13d; not verified on Inventor.
- Circular pattern: done, same per-member compatibility and work-axis fix. Existing angular fit/spacing conversion and count validation remain. Suppressed occurrences are refused by name. Expected candidates: P08a, P08b; not verified on Inventor.
- Mirror: added body parent selection for principal origin work planes, preserving suppression. Feature mirrors refuse by `Mirror_features`: the released kernel produces a separate body instead of joined feature replay. Offset and oblique planes refuse by `Mirror_plane`; mixed and unreadable parents refuse by name. Candidates: P09a/P09b only if their planes and parent collections meet these guards; not verified on Inventor.
- Chamfer: distance-angle and two-distance mapping, reference-face ordering, 2016 edge/type fallbacks and goldens were already present on this branch. No additional mapping introduced. P05a-f and X15a need an Inventor rerun; unavailable reference face or non-planar adjacency still refuses by name.
- Fillet: constant-radius input rollback fix already present. Variable-radius interpolation/orientation, face/full-round fillets and setback remain BLOCKED: no verified exact input-to-kernel mapping is available here. No approximation added. P04d/e remain refused; P04a-c, X14a/b, X15b require rerun of the existing rollback fix. All-round/all-fillet edge-set expansion is not implemented and needs Inventor input-edge evidence.

## Validation

Synthetic C# tests cover direct feature inputs, modern definition priority, partial definitions, retained failures, principal-plane conversion and explicit offset/oblique refusal. Both mirror goldens evaluated successfully with SolidCraft 0.60.2 (two closed bodies, 12000 mm³ each, reflected X bounds). This exposed the feature-join difference and feature export now refuses explicitly. `git diff --check` passed. C# tests cannot run here: no .NET SDK or Inventor. Rust emitter CI must check the new paired mirror fixtures. No cargo was run.

## Shared changes

Only additive model/golden fixtures (lead must mirror these byte-for-byte to Fusion):

- tests/models/mirror_features.json
- tests/models/mirror_bodies.json
- tests/golden/mirror_features.solidcraft.json
- tests/golden/mirror_bodies.solidcraft.json

No schema or emitter changes.
