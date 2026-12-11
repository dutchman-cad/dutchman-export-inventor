# Flange corner lane

Done: inspected the requested private model/log records and the released
SolidCraft 0.61 sheet.flange command schema. No private fixture files or numeric
fixture data were copied into the repository. Added diagnostic capture of scalar
corner choices and nested gap/size parameter values, synthetic unit assertions,
and capability documentation.

Blocked: exact corner mappings and mapped-kind synthetic goldens. All requested
model records report CornerOptions.MiterType, GapSize, ReliefShape, and ReliefSize
as unavailable. The logs contain export progress, not additional corner options.
Inventor cannot run here. SolidCraft overlap joins additionally require source rim
identities. The available evidence does not establish any exact miter, gap,
overlap, or relief equivalence. The named interacting-corner refusal is retained;
no recipe is claimed fixed. Windows recapture through the installed interop is
required before implementing those mappings.

Shared mirror: no changes to solidcraft-emit, model-schema, tests/models, or
tests/golden; no Fusion mirror needed.

Validation: git diff --check passed. C# assertions added but not executed locally;
the draft's Windows CI must compile and run the add-in core test harness. No cargo,
Inventor run, or buildq job was started.
