# Inventor drawing input: shared contract required

Status: design only. `.idw` export is not implemented. The ten drawing recipes
D05a, D07a and D11a–D18a remain blocked on a shared drawing representation.

## Current contract

`model-schema/model.schema.json` defines `dutchman-export.model/1` with source,
units, parameters, timeline, bodies, warnings and optional assembly data. It has
no drawing entity or definitions for drawing sheets, views or dimensions.
Sheet-metal timeline items describe solid geometry; they are not drawing sheets.
Permissive JSON properties do not establish an emitter contract.

`crates/solidcraft-emit/src/lib.rs` translates model history and assemblies.
It has no drawing translation or drawing command mapping. Adding drawing JSON
alone would therefore not produce a drawing.

The sibling Fusion exporter at `../fusion-b7-sync` also has no drawing or
D-recipe handling in its tracked source. Its `addin/DutchmanExport.py` casts the
active product to `adsk.fusion.Design` and asks for a design when that cast fails.
Its shared schema and emitter likewise have no drawing representation.

Inventor currently routes assemblies to `AssemblyExtractor` and other documents
to the part extractor in `addin/inventor/ExportService.cs`. The batch usage lists
`.ipt` and `.iam`. Enabling `.idw` requires a drawing extraction path after the
shared contract exists, rather than passing a drawing to the part extractor.

## Proposed shared schema requirements

These are contract requirements, not implemented fields or verified SolidCraft
command signatures. Agree the schema and emitter mapping with Fusion first.

- A drawing document entity with stable identity, source document metadata,
  explicit length and angle units and ordered sheets. Define how drawing-only
  documents coexist with the current required model-history fields and whether
  a schema version change is needed.
- Sheets with stable IDs, names, width, height, paper orientation and sheet order.
  Specify the sheet coordinate origin and axes. Convert Inventor centimetres to
  millimetres without conflating sheet coordinates with model coordinates.
- Referenced source models with stable document IDs, resolvable source paths,
  part or assembly identity and an exported model reference. Preserve occurrence
  identity for assembly views and define missing-reference failures. Do not
  silently substitute another model or depend on an unresolved local path.
- Views with stable IDs, sheet ID, source model reference, kind, position and
  scale. Base views need an explicit camera basis or equivalent orientation.
  Projected views need their parent view and projection direction. Section views
  need their parent, ordered cutting line, viewing direction and section depth
  semantics. Record projection convention and define parent-before-child order.
- Dimensions with stable IDs, owning sheet and view, dimension kind, value,
  units, text position and associative geometry references. References need
  model entity identity or a verified view-space attachment representation;
  screen coordinates alone cannot preserve association. Define measured versus
  overridden text and supported precision or tolerance semantics.
- Explicit refusal records identifying the sheet, view or dimension and the
  missing capability. Unsupported detail, broken, auxiliary or other views and
  unsupported annotation types must not disappear silently. Define whether any
  refusal prevents the complete drawing from being emitted.

## Implementation and validation after agreement

Inventory the available SolidCraft drawing commands and their exact parameters
before choosing dimension kinds. Map only kinds those commands can represent,
including linear, angular, radial or diameter dimensions only where verified.
No command names or parameter shapes are assumed here.

Add shared schema validation and emitter fixtures in both exporters together.
Then add an Inventor 2016 drawing adapter that opens a DrawingDocument, enumerates
Sheets, DrawingViews and DrawingDimensions and resolves referenced models.
Preserve documents already open in Inventor and close only documents opened by
the batch export. Add `.idw` to batch and UI routing only with that adapter.

Use the add-in test project's existing fake-object approach to cover multiple
sheets, base and projected views, section parentage, units, scale, placement,
orientation, reference resolution and each supported dimension kind. Include
missing models, unsupported dimensions and malformed parent references as
refusal cases. Replay D05a, D07a and D11a–D18a on Windows with Inventor 2016 and
validate emitted drawing commands in SolidCraft before claiming recipe support.

No add-in implementation or fake drawing tests are introduced in this fallback:
there is no agreed drawing schema for those tests to assert against.
