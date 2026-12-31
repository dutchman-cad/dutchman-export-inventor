# dutchman-export-inventor

Exports an Inventor part's feature history to a SolidCraft command script, from inside
Inventor. It is a Dutchman `cad-exporter` module and mirrors
[dutchman-export-fusion](https://github.com/dutchman-cad/dutchman-export-fusion).

The add-in reads the part's history (sketches, extrudes, revolves, fillets, holes, parameters),
writes it as a small neutral JSON model, and the module program turns the model into a SolidCraft
script (`{"commands":[...]}`). The result is a parametric rebuild in SolidCraft, not a mesh.

Target: **Inventor 2016** (API version 20), Windows. The add-in is C# for .NET Framework 4.5 using the
typed interop that ships with Inventor.

## Parts

| Path | What it is |
|---|---|
| `addin/core/` | Pure logic: units (cm to mm, radians to degrees), JSON, the model builders. Compiles without Inventor. |
| `addin/inventor/` | The add-in itself: ribbon button, reading the part through Inventor's API. Builds only where Inventor 2016 is installed. |
| `addin/batch/` | `dutchman-export-inventor-batch.exe`: attaches to a running Inventor, opens one part, exports, closes only that part. |
| `addin/tests/` | Unit tests for `addin/core` (a small runner, no test framework). |
| `model-schema/model.schema.json` | The neutral model (`dutchman-export.model/1`), shared with the Fusion exporter. |
| `crates/solidcraft-emit` | Model JSON to SolidCraft script. Shared with the Fusion exporter, unchanged. |
| `tests/models`, `tests/golden` | Hand-written models and the scripts they must emit. Shared with the other exporter, unchanged. |
| `crates/dutchman-export-inventor` | The module program (`info`, `install-addin`, `open-docs`, `emit`, `validate`). |
| `tools/` | Scripts that build and smoke-test the add-in on a machine with Inventor. |

The shared emitter gives a new body a numbered name when another body still has its
requested name, then restores that name when it becomes free. When the requested
name stays in use, the report explains why the numbered name stays. A later step
that cannot choose between bodies with the same requested name is refused.

The shared schema accepts optional `mesh_center_mm` and `mesh_area_mm2` body fields:
the center of mass and area of the same fine mesh as `mesh_volume_mm3`.
An `offset_faces` step may also carry `other_ways`, alternative steps to try only
while the rebuilt bodies match. These fields keep the shared model's meaning;
the reader and validator here do not use them yet.

## Install

Made for **Inventor 2016**. The installer needs Windows PowerShell 4.0 or newer. It should also install on Inventor 2017 to 2024; a failed install changes nothing and says why. The SolidCraft app needs Windows 10 or newer. No SDK or extra package installation is needed.

Download `dutchman-export-inventor-<version>-windows-setup.exe` from Releases and open it.
Close Inventor when asked, then choose **Retry**. Setup installs for your account without
administrator rights. It replaces an earlier add-in and its manifest and keeps your settings,
logs, and exports. Start Inventor, then choose **Tools > Dutchman > Export to SolidCraft**.

Remove **Dutchman Export for Inventor** through **Settings > Apps > Installed apps**.
The uninstaller removes the add-in, its export log, and its switch for new versions, and leaves your exports.

The source zip remains available: extract it, close Inventor, and double-click **Install.bat**.
Both installers compile the C# add-in against your own Inventor interop; no Autodesk files are
included. See [installation](docs/install.md) for version selection and manual removal, and
[Windows setup](docs/installers.md) for package details.
Close Inventor first. If Inventor asks on the first start, allow the add-in in its Add-In Manager.

## Use

1. Start Inventor and open a part (`.ipt`) or an assembly (`.iam`).
2. On the **Tools** tab choose **Export to SolidCraft** (the Dutchman panel).
3. Choose a name for the `.sc` design. Beside it the add-in writes `<part>.model.json`, then runs
   `dutchman-export-inventor emit` to write `<part>.solidcraft.json`.
4. If SolidCraft is installed, the add-in builds the script in it and saves `<part>.sc` beside the script:
   open that file in SolidCraft. No existing file is ever replaced; the new files get the next free name,
   such as `<part> (2).sc`. The add-in also runs `validate`, which compares volume, area, and center of mass with Inventor's mass properties
   (relative tolerance 1e-4).
   The add-in uses the newest SolidCraft it finds on `PATH` or where the SolidCraft installer puts it, and says which
   version it used. It needs SolidCraft 0.61 or newer. Set `SOLIDCRAFT_CLI` to the full path of a `solidcraft-cli.exe`
   to choose one yourself. Without SolidCraft, build the script later with
   `solidcraft-cli run part.solidcraft.json --save part.sc`.

Beside the export button, **About Dutchman Export...** shows the installed version,
Apache-2.0 license, credits, and the daily new-version switch. The switch is on by
default and is remembered for your Windows account. Your designs never leave this
computer. When enabled, the add-in asks GitHub for the newest release at most once
a day using one request bearing the add-in's fixed name; GitHub receives the
connection's IP address but no design data, file, user, or computer names.

The question runs in the background with a three-second time limit. It starts only
with an interactive export or when About opens. An unavailable connection stays
silent. A newer version appears as one line in About and in the export result,
with **Open release page** beside it. Opening that page is your choice; the add-in
does not download or install an update. A release install offers only releases;
a preview install can also offer previews. If Dutchman installed the add-in,
update it there; otherwise download the Windows zip from the release page.

Both buttons use Dutchman's sail and hull. The export icon has an arrow; About has
an information badge. Each has 16 and 32 pixel variants for light and dark themes. Where Inventor exposes its active UI
theme, icons follow changes within two seconds, without restarting. On older
releases that do not expose a theme change, restart Inventor after changing the
theme; releases without a UI theme API use the light icons. The model's background
color scheme does not select the icons.

The add-in finds the program through `DUTCHMAN_EXPORT_INVENTOR` (a full path), beside itself, or on `PATH`.

Without the UI (tests and batch jobs), with Inventor already running:

```
dutchman-export-inventor-batch.exe PART.ipt OUT-BASE [--emit]
```

writes `OUT-BASE.model.json` (and with `--emit` the script). It never starts or quits Inventor and never
closes a document it did not open. Batch and automation exports do not open About
or a result window and do not ask GitHub for releases.

Refused edge flanges, contour flanges, lofts, sheet-metal cuts, unfolds, and refolds retain readable [source values](docs/source-values.md) for inspection. These values do not enable replay.

## What is covered today

Read from the part, in feature order, with each sketch placed just before the first feature that uses it:

- **Sketch**: plane, lines, arcs, circles, and free points. Constraint and dimension types and dimension
  values are recorded. The shared emitter retains supported constraints and dimensions where it can
  hold them without moving a curve.
- **Extrude**: profiles by sketch loop; join, cut, new body, intersect; one side, symmetric (as a direction),
  two sides, or through all. Signed taper angles are exported per side.
- **Revolve**: profile, a sketch line as axis, a full or angle extent in the positive direction.
- **Fillet**: constant radius, edges referenced by a point on each edge.
- **Hole**: drilled, counterbore, and countersink on sketch points, to a depth or through all.
- **Parameters**: user and model parameters with expression, value, and unit.
- **Work planes, axes, and points**: recorded under `work_geometry` (outside the timeline).
- **Mirror**: of whole bodies, or of selected extrude and revolve features (replayed across the work plane with identical compute); other mirrored feature kinds are refused by name.
- **Loft**: regular and rail lofts of sketch-profile sections with free end conditions, map-point connectors, and any operation. `MergeTangentFaces=false` only keeps tangent faces split and does not change the solid, so it is recorded as a warning, not a refusal. Closed lofts, centerline, and area lofts, point, face, and edge sections, section, or rail conditions (tangent, smooth, direction, weights), and non-endpoint map points are refused by name.
- **Body**: volume, area, and center of mass from Inventor's mass properties, used to check the rebuild.

Shells, Thicken/Offset, rectangular patterns, sweeps, coils, splits, sheet-metal flanges, full-edge single hems, and assemblies also export; see CHANGELOG.md for their exact limits. Anything else (for example chamfer and loft, and variants that are not listed)
becomes `{"kind":"unsupported","fusion_type":"<Inventor type>"}` plus a warning and is left out of the script.
`fusion_type` is the schema's own field name; for this exporter it holds Inventor's type name. One feature that
cannot be read never fails the part. Suppressed features are left out too.

This is an early version: expect gaps, and please report them.

Coordinates are in millimeters, as Inventor reports them in its model space (Y up).

## Limits

- Made for Inventor 2016, and should also install on 2017 to 2024; the installer compiles the add-in against the Inventor on your machine. Inventor 2025 and newer run add-ins on .NET 8 and aren't supported yet: the installer says so and installs nothing.
- The add-in is unsigned (see Install).

## Build and test

Pure logic (any machine with the .NET SDK, and in CI on `windows-latest`):

```
dotnet build addin/core/DutchmanExport.Core.csproj
dotnet run --project addin/tests/DutchmanExport.Tests.csproj
```

The add-in (only where Inventor 2016 is installed; needs only the .NET Framework 4 compiler):

```
powershell -ExecutionPolicy Bypass -File addin/build.ps1        # writes addin/out
powershell -ExecutionPolicy Bypass -File addin/build.ps1 -Test  # unit tests with the box's own csc.exe
```

The module program:

```
cargo fmt --all -- --check
cargo clippy --workspace --all-targets -- -D warnings
cargo test --workspace
```

Set `SOLIDCRAFT_CLI` to a `solidcraft-cli` binary to also check that each emitted script builds to the
model's mass properties.

Assembly relationship coverage for SolidCraft 0.61: slider and cylindrical joints
use separate Inventor start/end limit switches. Distances convert from cm to mm;
angles convert from radians to degrees. Disabled endpoints produce an unbounded channel; unreadable limits
and one-sided limits are refused by joint name. Angle constraints remain refused
because the target tilt relation cannot preserve Inventor's angle solution and
reference-vector semantics. Tangent constraints have no exact target relation.
Hidden occurrences retain their stored placement and geometry and are hidden in the
browser after the build when SolidCraft supports occurrence paths; older targets
use body-level hiding, and the few that cannot be hidden are named. See [visibility](docs/visibility.md).
See [assembly capability evidence](docs/assembly-relation-capabilities.md).

## License

Apache-2.0. See `LICENSE`.

Inventor hem coverage and dimension conversion: [single hems](docs/inventor-hem.md). Double, teardrop, rolled, and partial-width hems are refused.
