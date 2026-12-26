# Inventor visibility

Hidden solid bodies and unsuppressed hidden occurrences remain present in the
export, including children of hidden subassemblies. They contribute to volume
checks just like visible solids. Suppressed occurrences remain excluded.

The build runner checks the selected SolidCraft executable's `browser.visibility`
input schema. When it accepts `paths`, hidden occurrences are hidden as browser
placements after the complete build, including joints. A shown part's individually
hidden bodies still use body-level visibility. Nested assemblies are flattened:
each exported leaf below a hidden parent is hidden once at its root occurrence
path. Geometry and stored placements are retained.

The `build` command accepts `--solidcraft-cli PATH` to select the target. Without this option it
uses `SOLIDCRAFT_CLI` when set. Otherwise it searches PATH. The Inventor add-in passes its selected executable when building the design.
For a saved script, run `dutchman-export-inventor build SCRIPT -o DESIGN.sc`.
Running the emitted script directly uses the fallback body-level commands.
When the schema is unavailable or lacks `paths`, the exporter retains the older
body-level behavior described below. The shared `emit` API always records hidden
placements in `occurrence_visibility` metadata alongside fallback commands.
The build runner removes fallback commands when paths are supported and applies
visibility using the actual occurrence IDs returned by the build.

The script writes hidden bodies and occurrences like visible ones, so geometry,
placement, and mass are identical, and then hides them with SolidCraft's
`browser.visibility` command (SolidCraft 0.61 or newer). A hidden body is hidden
by its name. A hidden occurrence, or one below a hidden subassembly, has all its
bodies hidden by name, so each placement of a part is hidden on its own. Nothing
is printed for a visibility that the script reproduces.

The script knows the name only of a body that a command created under it (an
extrusion that names its new body, or a base STEP body). A part with any other
body, such as one made by a revolve, is hidden by the features that made its
bodies. SolidCraft then hides every placement of the part, so this is used only
when no placement is visible, or when every body of the part is hidden.

Two cases stay visible, and the export message names each one: some placements
of such a part are hidden and others aren't, or only some of a part's bodies are
hidden and one of those has no known name. These notes do not cause referenced
parts to be refused.

The neutral model records `visible` on solid bodies and occurrences. Older body
records without visibility retain their previous behavior.

## Refused sketch relations

The build report on standard error names each sketch relation that is left out:
`sketch NAME: SolidCraft refused the KIND, so it is left out. The curves stay where they are: REASON`.
Constraints, dimensions, and centerlines are optional; each refused command is removed
and the whole build starts again. Command parameters keep their original names,
and placement result indices are mapped back to the original command list.
A later command that requires a removed dimension can still fail; that refusal
stops the build with the existing `SolidCraft could not build the design:` message.

After eight individual retries, the report says `the retry limit was reached`,
and each further refusal takes out all remaining relations of its part. After
eight more, those of the whole design go. The report names the refused sketch,
the kind, the reason, and the number of relations taken out.
Saved designs and sidecars are staged together; failed attempts are discarded,
and files are published only after the build and visibility pass succeed.
`the build did not save a design` means the command succeeded without writing its requested file.
`a folder is in the way` names a folder that has the name of the design; it is never cleared away.
