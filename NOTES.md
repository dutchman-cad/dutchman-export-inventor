# Angle constraint changes

- Read AngleConstraint.SolutionType for named angle refusals, including directed,
  undirected, reference-vector, unknown, and unreadable solutions.
- No exact mapping exists in the current shared emitter: its supported joint
  types omit an angle mate. A tilt on mated origins does not preserve the relation.
- Synthetic mapper tests cover all three solution names, unknown values, missing
  values, and readable or unreadable operands. No private model data is used.

## Unverified

AngleConstraint.SolutionType is an Inventor API property accessed dynamically to
retain compatibility with the Inventor 2016 build. It was not present in the
available inv2016-members reflection dumps; its runtime availability and enum
rendering on Inventor 2016 remain unverified. Failure to read it keeps a named
refusal with an explicit unreadable marker. No other new API members are used.
C# 5 compilation and runtime tests require CI or a Windows build machine.
