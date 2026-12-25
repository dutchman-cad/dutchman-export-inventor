# Inventor runner

A small program that takes jobs as JSON files, works in Inventor, and answers with JSON files. It runs no code from a job: a job names one action from a fixed list. It works with Inventor 2016 to 2024 on Windows, the same years as the exporter.

It runs beside Inventor and not inside it, so it goes on when Inventor hangs or ends.

An agent can do all of this on its own. To tell it something while it works, write it into the main chat.

## Folders

One base folder, for example `C:\inventor-round-1`:

```
jobs\NAME.json          a new job
running\NAME.json       the runner has taken it (don't touch)
results\NAME.json       the answer; "state" is running, done, or failed
heartbeat.json          written every 2 seconds
runner.log              one line per start, job, and error
exports\...             what an export writes; any folder name below the base folder works
```

- Everything the runner writes is below the base folder. A path in a job is given from the base folder or the folder of the designs on. One with a drive, `..`, or a link in it is refused.
- The folder of the designs is only read. The runner opens files there, never saves them, and closes them without saving.
- NAME: letters, digits, `-`, `_`, `.`, at most 80 characters, new for each job.

## Install and start

Install the exporter first, as the README of this repository says: Inventor has to be closed for that. Then, from a complete copy of the repository:

```powershell
$tool = 'C:\inventor-round-1\repo\tools\inventor-runner'
powershell -NoProfile -ExecutionPolicy Bypass -File "$tool\install.ps1" -Base C:\inventor-round-1 -Source 'D:\My Inventor files'
powershell -NoProfile -ExecutionPolicy Bypass -File "$tool\start.ps1"
```

The scripts are for the Windows PowerShell 5.1 that comes with Windows, and also work in PowerShell 7 (`pwsh` instead of `powershell`). They need no administrator rights.

- The runner is built with the compiler of Windows and put into `%LOCALAPPDATA%\Dutchman\inventor-runner`, with its `settings.json`. A job can't change these settings. Run `install.ps1` again to change them, then `start.ps1`.
- Several Inventors: the newest one that has the exporter is used. `-Version 2022` picks another, and `-InventorPath` names its folder if it isn't found.
- Without `-Source`, only made-up parts can be built and exported.
- The runner starts Inventor when a job needs it. With `-NoStart`, a person does that.
- The base folder and the folder of the designs have to be two separate folders. `repo` can be in the base folder.
- Start the runner as the same person as Inventor. When one of them runs as administrator and the other doesn't, they can't find each other.
- After the first install, Inventor can ask whether the exporter's add-in may be loaded. A person answers that once.

`remove.ps1` ends the runner between two jobs and removes it. The base folder with the exports stays, and so do Inventor and the exporter.

## Send a job

Write the job into a file, then:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "$tool\send.ps1" -JobFile C:\inventor-round-1\state.json
```

It prints the answer. Exit 0: done. Exit 1: failed, with the reason in `why`. Exit 2: no answer after 5 minutes (`-Minutes` changes that); the job goes on, and `-Name NAME -WaitOnly` waits again. Exit 3: not sent, or a person has to look at Inventor.

Write job files as UTF-8, for example with `[IO.File]::WriteAllText`. In PowerShell 5.1, `>` writes a kind of text that the runner can't read.

## Actions

| Action | Job | Answer (beside `job`, `action`, `state`, `why`, `run`, and `seconds`) |
|---|---|---|
| `state` | `{"action": "state"}` | `{"inventor": "2022", "unsaved": 1, "documents": [{"name": "Bracket.ipt", "unsaved": true, "ours": false}]}` |
| `open` | `{"action": "open", "file": "small\\clip.ipt"}` | `{"document": "clip", "steps": 12}`. It stays open until `close`. A design that is open already is refused. |
| `export` | see below | see below |
| `close` | `{"action": "close"}` | `{"closed": 1}`. Closes only what the runner opened or built, without saving. What someone has changed by hand since then stays open, and the answer is `failed` with its name. |
| `build` | see below | see below |
| `quit` | `{"action": "quit"}` | `{"quit": true}` and Inventor ends, or `failed` with the names of the documents that have unsaved changes. |

A field that an action doesn't know is refused, so a typing error can't change what a job does.

### `export`

```json
{"action": "export", "folder": ".", "output": "exports", "max_steps": 30, "count": 5}
{"action": "export", "file": "small\\clip.ipt", "output": "exports"}
{"action": "export", "open": true, "output": "made"}
```

- Exactly one of: `folder` (below the folder of the designs, with its subfolders), `file`, `open` (what is open in a window now, if it is a design from that folder or a part that `build` made).
- `output`: below the base folder. `max_steps`: larger designs are skipped; the parts of an assembly count, too. `count`: at most so many exports in this job.
- `minutes` (default 20): the time limit for each design, with SolidCraft.
- `again: true` also takes designs that are already in this `output`. After a change to the exporter, use a new `output` instead, so that both results stay.

The answer, also while it runs: `{"state": "running", "design": "clip", "exported": 4, "skipped": 9, "failed": 1}`.

Each design writes `NAME.model.json`, `NAME.solidcraft.json`, and `NAME.sc`, as the button in Inventor does, and `NAME.runner.json` with the box of each body for `check.py`. Nothing is replaced: a second one is `NAME (2)`. `<output>\designs.jsonl` gets one line per event:

```json
{"time": "2026-12-24T13:02:11", "key": "file:small/clip.ipt", "version": "639021121317210000-48211", "design": "clip", "run": "5f0c", "state": "exported", "why": null, "steps": 12, "bodies": 1, "unsupported": 2, "matches": true, "model": "clip.model.json", "sc": "clip.sc", "seconds": 9.1}
```

`state` is `started`, `exported`, `skipped`, `failed`, or `ended Inventor`. The last line of a `key` counts. `matches`: what the exporter's own check says (true or false), null when nothing was compared. Later jobs leave out each design whose `key` with the same `version` is there. One that was too large (`max_steps`) is looked at again.

- A file or folder that is a link isn't read, and neither is one that Windows doesn't give. They are named in `unread` of the answer.
- Folders called `OldVersions` are left out: Inventor keeps earlier versions of a file there.
- A design that someone has open isn't exported from its file. It is skipped with that reason.

### `build`

Draws a small made-up part from a fixed list of steps, for example to show a problem without a private design:

```json
{"action": "build", "name": "plate", "output": "made", "steps": [
  {"do": "sketch", "id": "s1", "on": "xy", "draw": [{"rectangle": [[0, 0, 0], [40, 20, 0]]}]},
  {"do": "extrude", "id": "e1", "sketch": "s1", "distance": 10},
  {"do": "hole", "id": "h1", "at": [10, 10, 10], "diameter": 5, "through": true},
  {"do": "rectangular-pattern", "of": ["h1"], "axis": "x", "count": 3, "spacing": 10},
  {"do": "fillet", "edges": [[0, 0, 5]], "radius": 3}]}
```

The answer has `file` (`made/plate.ipt`, below the base folder), `steps`, `bodies`, `volume_mm3`, and `area_mm2`. The part stays open, so `{"action": "export", "open": true, "output": "made"}` can follow. An existing file is never replaced. When a step is refused, `why` names it, and nothing is kept.

All lengths are in millimeters, all angles in degrees. Every point is `[x, y, z]` in the space of the part, also in a sketch, and has to lie on the sketch's plane.

| `do` | Fields |
|---|---|
| `sketch` | `id`, `on`: `"xy"`, `"xz"`, `"yz"`, `{"plane": "xy", "offset": 5}`, or `{"face": [x, y, z]}` (a flat face, by a point on it); `draw`: a list of `{"line": [a, b]}`, `{"rectangle": [corner, corner]}`, `{"circle": [center, radius]}`, and `{"arc": [start, any point between, end]}`. The whole sketch is used: an area inside another is a hole in it. |
| `extrude` | `sketch`, `distance` (negative: the other way), `operation`: `new` (default), `join`, `cut`, or `intersect`; `taper`; `symmetric` |
| `revolve` | `sketch`, `axis`: `"x"`, `"y"`, or `"z"`; `angle` (default 360), `operation` |
| `hole` | `at`: a point on a flat face; `diameter`; `depth` or `"through": true` |
| `fillet` | `edges`: a point on each, not at a corner; `radius` |
| `chamfer` | `edges`, `distance`; for two distances also `distance2` and `face`: a point on the face that `distance` is measured on |
| `rectangular-pattern` | `of`: ids of steps; `axis`, `count`, `spacing`; optional `axis2`, `count2`, `spacing2` |
| `circular-pattern` | `of`, `axis`, `count`, `angle` (default 360) |
| `mirror` | `of`, `plane`: `"xy"`, `"xz"`, or `"yz"` |
| `sheet` | `sketch`, `thickness`: a flat sheet-metal part. It has to be the first shape. |
| `flange` | `edges` of the sheet, `distance`, `angle` (default 90) |

## Heartbeat, messages, and crashes

```json
{"time": 1798117331.2, "answered": 1798117330.9, "runner_pid": 812, "inventor_pid": 4312, "job": "e1", "design": "clip", "since": 1798117300.0, "unsaved_before": 0, "message": null, "ask": null}
```

- `time`: the runner lives. `answered`: Inventor answered last. During a design it stands still, that's normal. `since`: when the current design (or job) began. `unsaved_before`: how many documents with unsaved changes of a person were open at that time, null when that isn't known.
- `ask` isn't null: a person has to look at Inventor. Tell them the text, and wait.
- `time` older than a minute: the runner has ended. Run `start.ps1`.

You never have to end Inventor yourself. The runner does this:

1. A message of Inventor that stays for a minute during a design is closed like with its X, which stands for Cancel. The design counts as failed, with the title of the message, and the next one follows.
2. After the time limit, the export is stopped, and Inventor gets 2 minutes to come back.
3. If it doesn't, it is ended hard, but only when `unsaved_before` was 0. In every other case the runner asks for a person.
4. The design that was open when Inventor ended is noted as `ended Inventor` and left out from then on. Don't use its files: they can be incomplete. The runner starts Inventor again and goes on with the next design. After three such ends in a row, the job stops.

When the runner itself ended, an `export` job goes on by itself after `start.ps1`. Every other job is `failed` with "the runner ended during this job": send it again.

Don't work in Inventor while a job runs. A message that belongs to your own work would be closed, too, and changes that you make after a design has begun aren't in `unsaved_before`. An export of a design that you have open marks it as changed in Inventor, although nothing in it was changed or saved.

## Change the exporter

Send the job `quit`, then:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "$tool\update-exporter.ps1"
```

It installs the add-in and the batch exporter from this clone. After a change in `crates\`, build the program first and name it: `cargo build --release -p dutchman-export-inventor`, then `-Program target\release\dutchman-export-inventor.exe`. The next export uses the new version. After a change in this folder, run `install.ps1` and `start.ps1` again.

## Check the exports outside of Inventor: `check.py`

Plain Python 3.8 or newer, one file, no packages. Windows comes without Python: `python` alone may only open the Microsoft Store. Install it once with `winget install -e --id Python.Python.3.12`, open a new PowerShell, and use `py -3 check.py ...`.

```
check.py run EXPORTS WORK FOUND --exporter PROGRAM --solidcraft-cli PROGRAM [--before OLD_RESULTS.csv]
check.py one MODEL DESIGN
check.py words EXPORTS FILE [FILE ...] [--repo CLONE]
```

- `run` takes every `*.model.json` below EXPORTS, copies it to WORK, builds it in SolidCraft, compares every body with Inventor, and writes `results.csv` and `gaps.csv` into FOUND. Prints at most 10 lines. A design whose export and programs didn't change isn't built again. Exits with 0; with 1 when something got worse than in `--before`; with 2 when it couldn't run.
- `one` compares one design and names the first step of each part that didn't come over.
- What is compared: volume, area, center, and box of each body, and the whole volume of an assembly. Inventor gives a center only for a part with one body. The box of each body comes from `NAME.runner.json`, so keep that file beside the export; the parts of an assembly have none. When neither is there, `first_problem` says that the place wasn't compared.
- `results.csv`: `design, steps, editable, blocked, bodies, matches (yes, no, not compared), first_problem`. `steps` is what Inventor has, `editable` what came over as a step, and `blocked` what the exporter refused. One refused step can turn a whole part into a finished shape, and then `editable` is 0.
- `gaps.csv`: `feature, reason, steps, designs, example`, most frequent first. In a reason, `NAME` stands for a name from the design. A design that is wrong without any reason for it is the most serious kind and stands at the top of both.
- PROGRAM for `--exporter`: `%APPDATA%\Autodesk\Inventor 2022\Addins\DutchmanExport\dutchman-export-inventor.exe` (with your year), or your own build.
- `words` refuses a text, a `git diff`, or a model.json that has a name from a design in EXPORTS, a folder or the user name of this computer, an e-mail address, or a private body. It also takes the names in `designs.jsonl`. Exit 0: may be sent. Exit 1: must not, and it says why. Exit 2: not checked, so don't send either. Exit 3: a person has to read the printed places before it is sent. Names that Inventor gives by itself ("Extrusion1", "Solid1") are neither looked for nor printed, so watch for a design of yours that has such a name. `--repo` is the clone: words it already has are public. EXPORTS must hold ONLY the person's designs, never the made-up parts. It can't tell whether a number in a text is a size from one of the designs: only take numbers from a made-up part.

It comes from the runner of [dutchman-export-fusion](https://github.com/dutchman-cad/dutchman-export-fusion), and the file says what was changed.

## To add an action or a step

- An action: the table in the constructor of `src/Runner.cs`. It fills `answer` and throws `Refused("why")` for a job it doesn't do. Paths only through `Folders.Inside`.
- A step of `build`: look it over in `src/BuildPlan.cs`, draw it in `src/PartBuilder.cs`.
- Tests: `python -m pytest tools/inventor-runner/tests` (needs pytest and a .NET SDK, no Inventor).
