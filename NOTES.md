# Inventor 2016 compatibility (r13)

- Fillet edge reads no longer call GetEndOfPartPosition. Roll back with
  FilletFeature.SetEndOfPart(true), read the constant-radius edge sets, and
  restore to the bottom with SetEndOfPartToTopOrBottom(false) in finally.
  Restoration failures escape rather than continuing with modified history.
  The existing single-set feature-input fallback and named refusals remain.
  Restoring to the bottom is deliberate for this complete-history exporter.
- Chamfer edges probe Edges, ChamferedEdges, and EdgeCollection on the
  definition, then the feature. Runtime subtype names obtained through
  TypeDescriptor (including COM type information) supplement enum reads before
  parameter-signature probes. Failed probes retain their property names in
  warnings or the final refusal.
- New-body extrusion disconnection is checked only with loop evidence for all
  regions. Point-picked crossed cells lack those loops and no longer trigger
  a false refusal. Disjoint regions with complete loops remain refused.

## Validation

- All 37 checked-in golden scripts evaluated successfully using the released
  SolidCraft CLI 0.60.1. Logs and exit codes are in .lane/.
- git diff --check passed.
- Synthetic C# cases added for each definition/feature edge property, lookup
  priority, exhausted-chain refusal, three runtime subtypes, and point-picked
  connectivity. Existing rollback tests cover success, read failure, and a
  partially failed marker move, each with restoration.
- C# compilation and synthetic test execution await GitHub's Windows addin-logic
  job; neither dotnet nor Mono is installed on this machine.
- Live Inventor 2016 re-export of P04/P05, X03b/c, X14a/b, and X15 remains to
  confirm COM dispatch against real documents. No private geometry is included.
