# Inventor refusal reader pass

Implemented the brief's named-refusal alternative for all four required cases.

- MirrorFeature now attempts Definition.MirrorPlane, ParentFeatures, SurfaceBodies and RemoveOriginal independently, instead of falling through the generic unsupported switch.
- LoftFeature now attempts Definition.Sections, LoftRails, Closed and Operation independently. Sections and rails remain opaque collections; no ordering or geometry is guessed or emitted.
- FromToExtent now attempts FromEntity, ToEntity, ExtendFromFace and ExtendToFace independently. Faces and work planes are explicitly refused rather than replaced with distances.
- Tapered extrusions retain the signed angle in degrees and identify first/second side. NaN and infinite angles are refused explicitly.
- Failed COM reads and null values are distinguished; one failure does not stop the remaining field probes. No source geometry or exception text is published in these audit strings.

These are diagnostic readers, not new geometric translations. Reflection property availability still needs validation in Inventor. The synthetic C# tests cover the pure refusal contract, not COM integration. No claim is made that mirror/loft source selections or ordered section geometry are now translated.

Inspected the installed 0.60.1 command schemas (private copies under .lane). solid.mirror exposes plane/features/bodies, but source selection identity and remove-original semantics are unverified. solid.extrude exposes taper/taper2/from/to; Inventor taper sign/corner correspondence and FromTo face/plane identity remain unverified. solid.loft has no typed input schema in this release's command response. These gaps motivate the explicit refusals.

Tests and goldens:
- Added synthetic C# cases for all field attempts, missing/null/read states, private exception redaction, signed taper and non-finite taper.
- Added inventor_named_refusals model/golden and a targeted Rust test asserting only verified box geometry is emitted and all four feature names appear in warnings.
- Shared emitter implementation changes: none. Only its golden test was extended.
- git diff --check: passed.
- Targeted Rust test submitted to buildq: rejected by public-code CI policy; run in draft CI.
- Every tests/golden/*.solidcraft.json evaluation submitted through buildq job 1796948192.923454-2e1332b4, queued (7 waiting). No evaluation results available at lane finish. Script and per-golden log locations are under .lane.
- C# runner not run: no dotnet or mcs on this host; requires CI/Windows validation.

Optional trimmed curved profile and partial-sketch revolve work deferred; unchanged. No private part evidence was copied into tracked files. All changes remain uncommitted for the lane runner.
