# Inventor flange corners

Interacting flange edges remain refused. Missing corner members are not default
settings, and bend-end relief is not corner relief.

The SolidCraft 0.61 `sheet.flange` schema provides `corner_relief_shape`
(`notch`, `round`, `rectangular`, `tear`) and `corner_relief` (size across).
Its `corners` array provides `butt`, `partial_overlap`, and `full_overlap` joins,
with `gap`, `overlap`, and mandatory `covering` and `covered` source rim names.
These join kinds do not establish an Inventor miter equivalence by themselves.
An exact translation needs source corner settings, their resolved style defaults,
measurement conventions, and the correspondence between source edges and rims.
Do not infer these from a feature name or an unavailable property.

Flange refusal diagnostics now retain readable scalar `CornerOptions` values,
and separately probe the `Value` members of gap and relief-size parameters.
Numbers in these diagnostics use invariant culture and remain in source database
units; they are diagnostic evidence, not normalized command parameters. COM
objects are reported as `read`, without calling their `ToString` methods.

A Windows recapture must expose the actual corner settings (using the installed
Inventor interop when late-bound members are unavailable). Until those settings
and their geometry semantics are established, there are no verified corner kinds
to add to the synthetic export goldens. Independent edges retain their existing
clearance proof and supported behavior.
