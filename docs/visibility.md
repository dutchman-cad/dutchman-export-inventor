# Inventor visibility

Hidden solid bodies and unsuppressed hidden occurrences remain present in the
export, including children of hidden subassemblies. They contribute to volume
checks just like visible solids. Suppressed occurrences remain excluded.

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
