# Flexible subassembly verification

Implemented occurrence-specific resolved child trees without shared model or
schema edits. Internal relations are conservatively omitted with named losses;
children inside flexible instances are grounded.

Unverified against live Inventor 2016: ComponentOccurrence.SubOccurrences,
ComponentOccurrenceProxy.SubOccurrences, Transformation root-context semantics
through nested proxies, Flexible, Grounded, DefinitionDocumentType, Definition,
and ReferencedDocumentDescriptor on proxies. Synthetic tests exercise two proxy
transforms under a rotated parent. Windows add-in compilation and live flexible
assembly replay remain required; no C# compiler is installed on this host.
