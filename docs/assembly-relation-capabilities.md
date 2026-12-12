# Assembly relationships in SolidCraft 0.61

The bundled `solidcraft-cli skill solidcraft-modeling` and `reference.md` describe
command scripts. `solidcraft-cli commands` gives the assembly command contracts.
The 0.61.0 release exposes `joint.create` and `joint.as_built` with slider and
cylindrical types. Limits are finite `[min, max]` pairs or null channels.
A slider has one distance channel; cylindrical channels are rotation then distance.
The adapter reads separate start/end enable switches and refuses unreadable or
one-sided limits rather than silently discarding them. Windows Inventor replay
is still needed to validate the live COM limit reads against full27 A16/A17.

Angle is a tilt from mated joint origins. Its schema has no Inventor directed or
undirected solution selector or reference vector, so Angle constraints are refused
by name. Tangent is an assembly surface contact constraint. It differs from sketch
tangency and loft continuity. Its inside/outside tangency has no joint relation in
the 0.61.0 command catalog, so it is refused by constraint name even when both
operands can be read. Neither is replaced
by a rigid joint.

No component or occurrence visibility command is exposed. Hidden occurrences
are placed with their geometry intact, preserving their contribution to assembly
mass, and produce a named visibility-loss warning. A hidden parent propagates
that warning to its leaves. Suppressed occurrences remain excluded.

Synthetic proofs use the released 0.61.0 Linux binary directly: a pair of components
joined with `joint.as_built`, slider limits `[-20,30]`, or cylindrical limits
`[[-90,180],[-20,30]]`, followed by `joint.list`. The hidden-occurrence golden
uses the same placed solids as the visible assembly and executes successfully.
Both joint runs exited 0 with empty errors and conflicts; `joint.list` returned
the exact requested limit pairs. The hidden golden run also exited 0.
Lane-local command contracts, inputs, and results are under `.lane/`.
