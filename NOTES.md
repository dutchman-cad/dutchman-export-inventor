# Inventor occurrence patterns

## Done
- Rectangular, circular and feature-based occurrence patterns: enumerate evaluated elements and their occurrences, merge with definition-level occurrences by case-insensitive name, and emit each placement once. Suppressed patterns/elements are skipped; definition-level suppressed occurrences remain suppressed records. No spacing/axis reconstruction.
- Compatibility collection probes: OccurrencePatternElements / PatternElements and Occurrences / ComponentOccurrences. Missing collections refuse with the pattern name and every attempted member. These are fallback names, not verified 2016 probe evidence.
- Mirrored components with resolved referenced documents and rigid transforms use the existing document extraction and placement path. The mirror golden exercises a symmetric reused component at its resolved placement, not Inventor mirror-document creation.
- Synthetic C# checks cover supported types, unknown types, deduplication, fallback names and missing collections, and negative determinant refusal. Four shared model/golden pairs cover expanded placement output, with suppressed records. Added Rust golden comparison registration.

## Refused by name / limitations
- Unknown occurrence pattern types refuse with pattern name and API type.
- Negative determinant occurrence transforms refuse with occurrence name: SolidCraft 0.60.2 occurrence.move rejects reflections. Baking reflected body geometry is not implemented. This part of the mirror brief remains unsupported.
- Existing refusals for flexible assemblies, appearances, joints and unsupported referenced part features remain in force.
- Actual Inventor 2016 COM traversal and suppression behavior need Windows validation; no Inventor or .NET compiler is available here.

## Fixture expectations
The r12 results contain no assembly occurrence-pattern rows; no published fixture ID can responsibly be claimed to flip. P09a/P09b are part MirrorFeature failures and are outside this assembly slice. DE-06/DE-13 require a Windows re-export before any match claim.

## Validation
- Released SolidCraft CLI 0.60.2: rectangular, circular, feature-based and rigid-placement mirror goldens all eval successfully (exit 0).
- Initial negative determinant mirror diagnostic failed as expected, exposing the runtime limit; now explicitly refused in extraction.
- git diff --check passed.
- C# runner and Rust golden comparison tests not run: no .NET here, and cargo is reserved for CI. Source/fixture mass and face comparisons still require Inventor re-export.

## Shared changes
- tests/golden/assembly_circular_occurrences.solidcraft.json
- tests/golden/assembly_feature_based_occurrences.solidcraft.json
- tests/golden/assembly_mirrored_occurrences.solidcraft.json
- tests/golden/assembly_rectangular_occurrences.solidcraft.json
- tests/models/assembly_circular_occurrences.json
- tests/models/assembly_feature_based_occurrences.json
- tests/models/assembly_mirrored_occurrences.json
- tests/models/assembly_rectangular_occurrences.json
- crates/solidcraft-emit/tests/golden.rs
