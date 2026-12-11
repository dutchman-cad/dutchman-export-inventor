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
| `crates/dutchman-export-inventor` | The module program (`info`, `install-addin`, `open-docs`, `emit`, `validate`). |
| `tools/` | Scripts that build and smoke-test the add-in on a machine with Inventor. |

## Install

In Dutchman: **Settings > Modules**, add the Inventor exporter, then use its install action. Or from a shell:

```
dutchman-export-inventor install-addin
```

This copies `dutchman-export-inventor.dll` and `dutchman-export-inventor.addin` (and the batch exe and
the module program) into `%APPDATA%\Autodesk\Inventor 2016\Addins`. Nothing is written to the registry.
Use `--app-dir DIR` to choose another folder; `--json` prints `{"installed":true,"path":...}` or
`{"installed":false,"reason":...}`.

The add-in is not signed, so the first time Inventor starts with it, Inventor asks
"Do you want to load this add-in?" (Add-In Manager). Choose **Allow**. Inventor remembers the choice in
`%APPDATA%\Autodesk\Inventor 2016\Addins\AddInLoadRules.xml`. Delete that file's entry to be asked again.

## Use

1. Start Inventor and open a part (`.ipt`).
2. On the **Tools** tab choose **Export to SolidCraft** (the Dutchman panel).
3. Pick where to save. Next to the chosen file the add-in writes `<part>.model.json`, then runs
   `dutchman-export-inventor emit` to write `<part>.solidcraft.json`.
4. If `solidcraft-cli` is found (`SOLIDCRAFT_CLI` or `PATH`), the add-in also runs `validate`: it builds the
   script in SolidCraft and compares volume, area, and center of mass with Inventor's mass properties
   (relative tolerance 1e-4).

The add-in finds the program through `DUTCHMAN_EXPORT_INVENTOR` (a full path), beside itself, or on `PATH`.

Without the UI (tests and batch jobs), with Inventor already running:

```
dutchman-export-inventor-batch.exe PART.ipt OUT-BASE [--emit]
```

writes `OUT-BASE.model.json` (and with `--emit` the script). It never starts or quits Inventor and never
closes a document it did not open.

## What is covered today

Read from the part, in feature order, with each sketch placed just before the first feature that uses it:

- **Sketch**: plane, lines, arcs, circles, and free points. Constraint and dimension types and dimension
  values are recorded; they are not used when emitting.
- **Extrude**: profiles by sketch loop; join, cut, new body, intersect; one side, symmetric (as a direction),
  two sides, or through all. Signed taper angles are exported per side.
- **Revolve**: profile, a sketch line as axis, a full or angle extent in the positive direction.
- **Fillet**: constant radius, edges referenced by a point on each edge.
- **Hole**: drilled, counterbore, and countersink on sketch points, to a depth or through all.
- **Parameters**: user and model parameters with expression, value, and unit.
- **Work planes, axes, and points**: recorded under `work_geometry` (outside the timeline).
- **Body**: volume, area, and center of mass from Inventor's mass properties, used to check the rebuild.

Anything else (chamfer, shell, patterns, mirror, sweep, loft, and the variants above that are not listed)
becomes `{"kind":"unsupported","fusion_type":"<Inventor type>"}` plus a warning and is left out of the script.
`fusion_type` is the schema's own field name; for this exporter it holds Inventor's type name. One feature that
cannot be read never fails the part. Suppressed features are left out too.

This is an early version: expect gaps, and please report them.

Coordinates are in millimeters, as Inventor reports them in its model space (Y up).

## Limits

- Inventor 2016 only (other releases need their own interop and a test run).
- Parts only, no assemblies.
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

## License

Apache-2.0. See `LICENSE`.

## Contour flange coverage (SolidCraft 0.61)

Inventor `ContourFlangeFeature` remains refused by feature name. SolidCraft 0.61.0
has no `sheet.contour_flange` command: its new-body equivalent is `sheet.flange`
with `type=contour`. Attached paths use the separate `sheet.path_flange` command.
See [the contour evidence](tools/contour-flange-evidence.md) for the verified
contract, synthetic measurement, and missing source data for S08a through S09b.
