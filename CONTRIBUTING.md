# Contributing

Contributions are welcome. The neutral model is shared with the other Dutchman exporters, so if you
have a better reader for some feature, or want to emit to a different target, open an issue first and
we will work out how it fits.

## The merge gate: a recorded smoke run

GitHub runners have no Inventor. CI builds and tests the pure logic and the Rust program, but the
part that talks to Inventor can only be run on a machine with Inventor. So a pull request that
touches `addin/inventor/`, `addin/batch/`, or the `.addin` manifest is merged only with a **recorded smoke
run** in the pull request: what was run, on which part files, and the result.

The smoke run is: build with `addin/build.ps1`, start Inventor (your own instance, with nothing else open
that you care about), let it load the add-in, run `dutchman-export-inventor-batch.exe` on a few parts, and
paste the printed lines (`model ...`, notes) and the part names. Where the parts cannot be shared, give counts
and the warnings that were printed. For a change that adds a feature kind, include a part that uses it and the
mass-property comparison from `validate`.

`tools/windows-*.sh` and `tools/windows/` are the scripts the maintainers use on their Windows Inventor test machine (described by environment variables, see `tools/WINDOWS-RUN.md`); they
follow its rules (only our own Inventor instance, never close a document we did not open).

## Setup

- Rust (see `rust-version` in `Cargo.toml`) for the program and `solidcraft-emit`.
- The .NET SDK for the logic project and its tests. The code is C# 5 (the Inventor machine's compiler),
  so no `?.`, string interpolation, or expression-bodied members.
- Optional: `solidcraft-cli` from a SolidCraft release, and `SOLIDCRAFT_CLI` pointing at it.
- To build the add-in: Inventor 2016 (the add-in compiles against its `Autodesk.Inventor.Interop.dll`).

SolidCraft's command ids and parameters come from `solidcraft-cli commands --id <id>` and
`solidcraft-cli skill solidcraft-modeling reference.md`. Use those, not guesses.

## Adding a feature kind

1. **Core** (`addin/core/ModelBuilder.cs`): a builder that takes plain numbers in Inventor's units and returns
   the neutral item. Add a unit test in `addin/tests/Program.cs`.
2. **Extract** (`addin/inventor/Extractor.cs`): read the Inventor feature through the typed interop (never
   late-bound) and call the builder. Throw `UnsupportedException("one sentence")` for variants you do not handle.
3. **Schema and emit**: `model-schema/model.schema.json` and `crates/solidcraft-emit` are shared with
   dutchman-export-fusion. Do not change them here: send the change to that repository first, then copy the
   files over unchanged. CI reports drift.
4. **Model test**: add `tests/models/<name>.json` with mass properties computed by hand and
   `tests/golden/<name>.solidcraft.json`, the script it must emit. Build the golden with
   `solidcraft-cli eval` and check its volume, area, and center of mass against those numbers.
   Add a case to the emitter's `golden.rs` and the program's `cli.rs`.

Also add a line to the "What is covered today" list in the README and to `CHANGELOG.md`.

## Before you push

```
cargo fmt --all
cargo clippy --workspace --all-targets -- -D warnings
cargo test --workspace
dotnet run --project addin/tests/DutchmanExport.Tests.csproj
```

## Releases

### Rebuild check

Every release needs this step. Before pushing the tag, rebuild real exports in SolidCraft with the
program you are about to release:

```
python3 scripts/check-rebuild.py target/release/dutchman-export-inventor /path/to/solidcraft-cli tests/release /path/to/exports --json .lane/rebuild.json
```

Give it `*.model.json` files, or folders that hold them. Always include `tests/release`: it holds
assemblies whose features once went into the wrong part. CI builds that folder too. It emits and
builds each design and each part of an assembly, and compares volume, area, and center of mass with
Inventor's numbers. Timeline steps that shape a body are counted as rebuilt, named (left out with a
reason), or lost. It prints one line for each design or part that isn't fully rebuilt, with
SolidCraft's reason, and then a total.

Don't release while it exits with 1: a step is lost, a design differs, stops, or runs out of time, or
nothing was compared. "Not compared" means the model has no numbers to compare with; it is never a
pass, so export that design again. Two designs are checked at a time; change that with `--jobs`, and
the time limit of each design or part with `--timeout`.

## Style

US English. Plain words in commit messages and issues. Keep changes small and say what you tested.
