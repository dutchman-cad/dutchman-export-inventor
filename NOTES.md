# Inventor feature read errors

## Chamfer: DISP_E_UNKNOWNNAME (0x80020006)

The old reader requested `Definition.ChamferType`, then compared against
`kEqualDistanceChamfer`. Dispatch now reads `ChamferFeature.DefinitionType`
(ChamferTypeEnum). `kDistanceChamfer` uses DistanceChamferDefinition.Distance
and Edges. TwoDistancesChamferDefinition and DistanceAndAngleChamferDefinition
are refused by enum name before accessing definition-specific properties:
their reference-face semantics are not represented by the current output.
Unknown enum values are also refused by name.

## Fillet: E_FAIL (0x80004005)

The old reader accessed `FilletDefinition.EdgeSetItem` without checking for
variable-radius sets or setbacks. The reader now checks FilletType before
edge-only properties, then VariableEdgeSetCount and SetbackCount before
EdgeSetItem. Face, full-round, variable-radius and setback fillets receive
specific refusals. Constant-radius sets retain their individual radius and
edge collection; unreadable classification or constant-set access receives
a contextual refusal rather than a generic feature COM read error.

## Evidence and validation limits

The supplied invexp-r4 snapshot was searched for both HRESULTs in all .log
files (including a UTF-16 decoding check); neither was present. No fixture
stack/line could therefore be corroborated. The causes above describe the
source-level defects and the reported symptoms, not a confirmed fixture replay.
No private fixture contents are included here.

Synthetic core tests cover distance dispatch, named two-distance/distance-angle
and unknown refusals, edge versus face/full-round fillets, variable-radius and
setback guards. The Inventor-free core tests must run in GitHub CI; this lane
has no C# compiler. No add-in build was run. Inventor runtime verification is
still required for the late-bound classification properties and the affected
parts, including exact constant-radius edge-set output.
