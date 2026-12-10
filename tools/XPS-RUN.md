# Running the batch exporter on the XPS over a fixture set

1. `tools/xps-build.sh` builds the batch exe and DLL on the box (deployed `src\addin\out`). The box only reads parts into model.json; emit and validate run here, so the box needs no exporter module.
2. Put the recipe ids in a list and the matching `.ipt`/`.iam` files in one folder. Assemblies are recorded, never uploaded or run.
3. `tools/xps-run.sh --dry <tag> <ids> <inputs>` previews; drop `--dry` to start. It refuses if Inventor is running or a run is active, then runs our own fresh Inventor in batches of ten in a hidden interactive task.
4. Watch the progress command it prints. At the end it restores saved options, closes only its own documents and Inventor, removes its marker and task. No add-in load, allow prompt or ribbon change is involved.
5. `tools/xps-fetch.sh <tag> <outputs>` pulls the outputs one file at a time.
6. `tools/validate-run.py <outputs> <dutchman-export-inventor> <solidcraft-cli> --run <name> -o <results.json>` emits each script here from the model read on the box, then runs the exporter's own `validate` and writes the coverage report; `reason` records the first export warning and `silent` (body differs with no warning).
