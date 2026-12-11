# Inventor assembly export

## Constructs

- Done: batch .iam dispatch and tools/xps/export-document.ps1 routing; recursive definition occurrences (including expanded pattern members), unique referenced part extraction keyed by FullDocumentName, parent-local row-major placement with cm-to-mm translation, grounded state, suppressed unresolved references skipped.
- Done: additive assembly envelope and shared part definitions; emitter creates components and copies shared part occurrences; rigid nested subassemblies are emitted as component containers. Source occurrence names are retained in the model; generated SolidCraft names are used to avoid collisions.
- Refused by name: all active Inventor assembly constraints and joints. Face/edge-to-joint frame translation is not certified; do not substitute a rigid joint for a Mate, Flush, Angle, Insert, or Tangent.
- Refused by name: flexible subassemblies, hidden active occurrences (SolidCraft visibility needs numeric placement paths), conflicting document-global parameters, referenced parts with warnings or STEP sidecars. Suppression records only the active configuration, not alternate model states or saved view representations. Pattern placements are expanded, not editable pattern relationships.
- Remaining limitation: source occurrence labels are not assigned to generated SolidCraft occurrences; repeated subassembly definitions are currently separate containers, whereas repeated parts share definitions. Assembly-level appearance overrides refuse by occurrence name; alternate configurations are not translated. These are not claimed as matching constructs.

## Validation

- solidcraft-cli 0.60.2 eval: assembly_instances and assembly_nested goldens PASS (two shared boxes; second translated 40 mm and rotated 90 degrees; nested container translated 60 mm). Instances total: 24000 mm³, 7600 mm², 12 faces.
- Python jsonschema validation: both new models PASS. cargo fmt and git diff --check: PASS.
- Added pure C# matrix test for row/column order and all three translation coordinates; not executed (no .NET on fleet).
- Added Rust golden equality, named relationship refusal, suppression and hidden-state tests; not executed (CI must compile Rust).
- Inventor COM compilation, .iam fixture exports, nested placements, and mass/face scorer comparison remain to run on Windows. No fixture flip is asserted without those checks. Candidate flips: unconstrained A01*, expanded A07*, active-master A08*, active-default A09*; dependent part P02a was mismatched in r12, so placement support alone cannot establish a match.

## Assembly fixture inventory

The r12 evidence contains these 21 parts-only assembly refusals:

| ID | Needs |
|---|---|
| A01a | Two referenced parts and their placements; P02a part fidelity still required. |
| A01b | Two referenced parts and their placements; P02a part fidelity still required. |
| A01c | Two referenced parts and their placements; P02a part fidelity still required. |
| A01d | Two referenced parts and their placements; P02a part fidelity still required. |
| A01e | Two referenced parts and their placements; P02a part fidelity still required. |
| A02a | Mate face references, offsets and residual freedom (named refusal). |
| A02b | Mate face references, offsets and residual freedom (named refusal). |
| A03a | Flush face references and residual freedom (named refusal). |
| A03b | Flush face references and residual freedom (named refusal). |
| A04a | Angle face frames and 30-degree relationship (named refusal). |
| A04b | Angle face frames and 30-degree relationship (named refusal). |
| A05a | Insert circular edge references and axes (named refusal). |
| A05b | Insert circular edge references and axes (named refusal). |
| A06a | Tangent cylindrical/planar references (named refusal). |
| A06b | Tangent cylindrical/planar references (named refusal). |
| A07a | Expanded rectangular component pattern placements; editable pattern relationship remains unsupported. |
| A07b | Expanded rectangular component pattern placements; editable pattern relationship remains unsupported. |
| A09a | Active default placement; alternate saved visibility representation not translated. |
| A09b | Active default placement; alternate saved visibility representation not translated. |
| A10a | Assembly appearance override (not translated). |
| A10b | Assembly appearance override (not translated). |

## Shared changes

- `crates/solidcraft-emit/src/lib.rs`
- `crates/solidcraft-emit/tests/golden.rs`
- `model-schema/model.schema.json`
- `tests/models/assembly_instances.json`
- `tests/golden/assembly_instances.solidcraft.json`
- `tests/models/assembly_nested.json`
- `tests/golden/assembly_nested.solidcraft.json`
