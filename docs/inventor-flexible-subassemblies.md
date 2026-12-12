# Flexible subassemblies

Each assembly occurrence has its own child tree in the existing assembly model.
The Inventor adapter follows `SubOccurrences` in the root assembly context,
including through rigid ancestors, and reads each proxy's `Transformation`.
It converts resolved root transforms into parent-relative matrices before export.
Repeated references to the same part still share the exported part document.

Inside a flexible instance, children are grounded at their resolved positions.
Internal constraints and joints are omitted with their names recorded as losses:
definition-level relations have not been verified at those positions. Missing
proxy collections or transforms produce named refusals rather than falling back
to the native definition's placement.
