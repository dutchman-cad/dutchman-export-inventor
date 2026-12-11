# Conflict union repairs

Compared the conflict-introducing diffs in dfa481f and 534abd6 with
origin/exp7-inv-shell-thicken-split and origin/exp7-inv-derived.

- addin/inventor/Extractor.cs:1022: removed the premature ReadSplit closing
  boundary and reconciled its two bodies into one method. Retained named mode
  and tool fallback chains, trim/face refusal, checked SplitBody output, actual
  input-body selection, and WorkPlaneGeometry. Included IsSplitBody alongside
  the other mode aliases. Removed the obsolete early return and guessed Body1
  path so neither leaves unreachable code or duplicate local declarations.
  Shell, thicken, and every other method remain intact.
- addin/inventor/AssemblyExtractor.cs:15: removed the class-closing union brace
  and obsolete one-argument constructor. The optional-folder constructor serves
  both call forms and initializes snapshotFolder; assembly constraint handling
  and stored-member handling remain intact.
- addin/tests/Program.cs:588: removed the premature Main closing brace so
  StoredShapeTests and the remaining checks execute inside Main.
- addin/tests/Program.cs:595: moved ShellThickenSplitTests from SolidFeatureTests
  into Main. All 26 XxxTests methods are called exactly once directly by Main.
- CHANGELOG.md:9: added the serial comma after split trim.
- addin/inventor/Extractor.cs:1428: added the serial comma after face.
- addin/inventor/StoredShape.cs:31: added the serial comma after surface.

# Audit and validation

Audited all 11 C# files touched by the seven commits: CoilCompatibility,
LoftWallCompatibility, ModelBuilder, SolidFeatureCompatibility,
SplitCompatibility, StoredShapeCompatibility, AssemblyExtractor, ExportService,
Extractor, StoredShape, and Program. No other union brace errors found.
The reproducible structural audit is in ignored .lane/audit.py. It checks raw
brace counts against 5ca587f, duplicate method signatures, method declaration
nesting after stripping comments and strings, and the 26 Main test calls.
All checks passed. Raw balances (including strings): Extractor 0,
AssemblyExtractor 0, Program 3; all other touched C# files 0. Method-name
comparisons with both original lane versions found no missing methods.

python3 scripts/check-oxford-comma.py passed with zero missing commas.
git diff --check passed. Conflict-marker scan over addin, CHANGELOG.md, tests,
and crates found none.

Runtime checks remain pending: buildq job 1796965126.472697-70ffd933 queued
behind 14 Dutchman jobs. .lane/checks.sh runs python3 -m pytest -q tools/tests
(with its cache under .lane), then evaluates every tests/golden/*.solidcraft.json
using the requested 0.60.2 executable. Logs and the failure summary go under
.lane. No runtime pass is claimed; C# compilation and Inventor execution also
remain unverified. Changes are unstaged and uncommitted.
