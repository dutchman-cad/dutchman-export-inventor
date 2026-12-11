Assembly opening and dispatch

Evidence: full4 reports 69 assembly errors and five matching A-row parts. A01a's
log and stderr contain only E_INVALIDARG, without a stack or call name. That
output cannot establish which COM call failed.

Suspected cause and fix: the batch entry point queried every document for the
PartDocument interface before checking whether it was an assembly. ExportService
also used an interface probe to select the assembly extractor, and traversal
queried every occurrence definition for AssemblyComponentDefinition, including
parts. COM interface probing is not a reliable document-kind discriminator.
Use Document.DocumentType and ComponentOccurrence.DefinitionDocumentType before
casting to the matching interface. The batch entry point now explicitly uses an
STA thread for Inventor automation. Documents.Open(path, false) remains unchanged;
there is no speculative OpenWithOptions map or add-in activation change.

Diagnostics: the batch records the open/enumeration/type/export operation and
prints Exception.ToString(), preserving inner exceptions and stacks. Assembly
extraction wraps failures with the current COM operation (or closely related
property group), including occurrences, constraints, patterns, joints, transforms,
referenced-part extraction, and mass properties. Close failures are logged too.
No exception handler emits just a bare HRESULT on this path.

Expected rows: all 69 failing .iam A rows are candidates to change from export
error to extracted models. Matches are not promised: constraints, unsupported
features, references, and geometry may still produce refusals or mismatches. The
five A-row .ipt matches should retain the part path.

Verification: three Python source regression guards pass, and git diff --check
passes. These guards cover enum-based routing, the unchanged Open signature,
STA, and diagnostic coverage; they do not simulate COM. No cargo was run.
Inventor 2016 is unavailable here. The cause is therefore a hypothesis, not a
reproduced diagnosis. Compile on the XPS with addin/build.ps1, run its core tests,
then rerun A01a and all 69 .iam fixtures to confirm or localize the remaining
failure. The changed DocumentType / DefinitionDocumentType dispatch and casts,
STA automation, and existing Open / assembly COM calls could not be compile-
checked against the real 2016 interop on this machine.

Runner compatibility: inspected origin/inventor-runner-assemblies. It passes .iam
through the same positional batch arguments with a 600-second assembly timeout.
Those arguments, output paths, exit codes, and hidden-open behavior are preserved.
Its runner changes are not copied onto this branch; use that runner for the live
rerun. No shared emit, schema, golden, or model files were changed.
