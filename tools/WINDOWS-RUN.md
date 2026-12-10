# Running the batch exporter on the Windows test machine over a fixture set

0. Describe the machine in your shell (see `tools/windows/env.sh`): `INV_BOX` (its win-run name), `INV_DEPLOY_DIR` (the exporter folder on it) and `INV_GUARD_DIR` (the folder holding the shared CAD-box guard, `inv-guard.ps1` and `batch-lib.ps1`). `INV_WINRUN` may name a retrying win-run wrapper.
1. `tools/windows-build.sh` builds the batch exe and DLL on the machine (`$INV_DEPLOY_DIR\src\addin\out`). The machine only reads parts into model.json; emit and validate run here, so it needs no exporter module.
2. Put the recipe ids in a list and the matching `.ipt`/`.iam` files in one folder. Assemblies are recorded, never uploaded or run.
3. `tools/windows-run.sh --dry <tag> <ids> <inputs>` previews; drop `--dry` to start (`--resume` continues an upload that stopped before anything was exported). It refuses if Inventor is running or a run is active, then runs our own fresh Inventor in batches of ten in a hidden interactive task.
4. Watch the progress command it prints. At the end it restores saved options, closes only its own documents and Inventor, and removes its marker. No add-in load, allow prompt or ribbon change is involved.
5. `tools/windows-fetch.sh <tag> <outputs>` zips the outputs on the machine, pulls one archive and removes the run's task.
6. `tools/validate-run.py <outputs> <dutchman-export-inventor> <solidcraft-cli> --run <name> -o <results.json>` emits each script here from the model read on the machine, then runs the exporter's own `validate` and writes the coverage report; `reason` records the first export warning and `silent` (body differs with no warning).
