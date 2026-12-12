# Inventor visibility

Hidden solid bodies and unsuppressed hidden occurrences remain present in the
export, including children of hidden subassemblies. They contribute to volume
checks just like visible solids. Suppressed occurrences remain excluded.

The script writes hidden bodies and occurrences like visible ones, so geometry,
placement, and mass are identical, and then hides them with SolidCraft's
`browser.visibility` command (SolidCraft 0.61 or newer). A hidden body is hidden
by its name. A hidden occurrence, or one below a hidden subassembly, has all its
bodies hidden by name, so each placement of a part is hidden on its own. No Info
note is printed for a visibility that the script reproduces.

SolidCraft addresses a body by name, and the script knows the name only of a
body that a command created under it (an extrusion that names its new body, or a
base STEP body). A hidden body with no known name is exported visible, and a
hidden occurrence whose part has such a body is exported visible, each with a
named Info note on the command line. Info notes do not cause referenced parts to
be refused.

The neutral model records `visible` on solid bodies and occurrences. Older body
records without visibility retain their previous behavior.
