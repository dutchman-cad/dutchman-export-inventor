# Inventor visibility

Hidden solid bodies and unsuppressed hidden occurrences remain present in the
export, including children of hidden subassemblies. They contribute to volume
checks just like visible solids. Suppressed occurrences remain excluded.

The current SolidCraft command mapping has no verified body or occurrence
visibility command. The exporter therefore emits the same geometry and placement
as for visible objects, with a named Info note on the command line for each
hidden body or occurrence. Referenced part notes include the occurrence name.
Info notes do not cause referenced parts to be refused.

The neutral model records `visible` on solid bodies and occurrences. Older body
records without visibility retain their previous behavior.
