# Hem kinds

Added a HemFeature dispatch and a C# 5 compatible core reader that preserves the
feature name and raw hem type in a refusal. Double, teardrop, and rolled hems
are not approximated with SolidCraft 0.61 sheet.hem. Unknown types and unreadable
members fail closed. Synthetic tests cover type diagnostics and timeline storage.
No schema or shared emitter changes were needed.

Unverified: the supplied inv2016-members reflection dumps contain no Hem entries.
HemFeature.Definition and HemDefinition.HemType must be confirmed on the Inventor
2016 machine. Reads use the existing reflection helper, so absent members cause
explicit refusals rather than silently choosing another kind. Synthetic type
spellings are test inputs, not evidence of real enum spellings or numeric values.
The real remaining hems need a Windows replay to confirm their reported types.
There is no single-hem reader in this checkout; single hems remain refused.
C# compilation and synthetic tests are pending Windows CI (no C# compiler here).
