# State check: does an export leave the design unchanged?

A check for our own test runs. It is off by default, and the add-in's button never runs it.

The batch tool opens a design, reads its state, exports it, reads its state again, and compares the two.

## Run it

```
tools/windows-run.sh --check-state <tag> tools/windows/state-check-ids.txt <input-dir>
```

`tools/windows/state-check-ids.txt` is the fixed set of recipe ids. Build those parts into one folder first. The set has no
assembly, so run one separately to check occurrence placements. For one design, with Inventor already running:

```
dutchman-export-inventor-batch.exe DESIGN.ipt OUT-BASE --check-state
```

Use a new tag for every exporter version. Each design must be freshly opened: when it, or a part it places, is already open in
Inventor, the tool refuses with exit code 6 and writes no result.

## The result

Each design gets one `<id>.state.json`:

```json
{
  "design": "E01c.ipt",
  "unchanged": false,
  "complete": true,
  "inventor": "Inventor 2016",
  "exporter_build": "2f0c...",
  "export_error": null,
  "tolerances": { "volume_area_relative": 1e-6, "position_cm": 1e-6 },
  "compared": 41,
  "differences": [
    { "item": "E01c.ipt: Dirty flag", "before": false, "after": true }
  ],
  "not_checked": [],
  "notes": []
}
```

- `unchanged` is true only when nothing differs and no read that should work failed. A failed read is listed in
  `differences` with its reason.
- `complete` is false when `not_checked` lists something: a member this Inventor release does not have, or a Dirty flag that
  was already set. Read that list before calling a design proven.
- `exporter_build` differs for every compiled add-in.
- A changed design does not fail the run. The batch log has a line that starts with `state unchanged` or `state changed`.
- An export that fails is checked too, with its message in `export_error`.

## What is compared

For the design, and for every part and assembly it places:

| What | How |
| --- | --- |
| Features: count, order, and suppression | exact |
| End-of-part position | exact |
| Bodies: name, face count, and edge count | exact |
| Bodies: volume and area | relative, 1e-6 |
| Bodies: center of mass and bounding box | 1e-6 cm |
| Assembly: volume and area | relative, 1e-6 |
| Assembly: center of mass | 1e-6 cm |
| Occurrences: order, suppression, and placement | exact, and 1e-6 for each matrix number |
| Document Dirty flag | exact |

- **One accuracy.** Asking Inventor for a sharper value changes what later reads return. Both states ask for volumes at
  0.000001 and for mass properties at the very high setting. The exporter asks for the same and never for more.
- **End-of-part position.** Inventor 2016 cannot answer `GetEndOfPartPosition`. Everything after the marker reports that in its
  health status, so the check compares the names of what stands after it.
- **Center of mass.** The part's center is the body's own when the part has one solid body. With several bodies the check asks
  each body for its mass properties. Where the release has none, `not_checked` says so, and the part's center is compared.
- **Dirty flag.** Reading mass properties can set it. The check clears a flag that its own first reading set, with a line in
  `notes`, and after the export it reads the flag before anything else. The document is hidden and closed without saving.
