# Inventor drawing extraction

The Inventor 2016 adapter reads an open DrawingDocument. The batch exporter opens
`.idw` files through Inventor's normal Documents.Open path. ExportService routes
DrawingDocument to DrawingExtractor rather than casting it to a PartDocument.
The export button accepts drawings too. `tools/windows-run.sh` accepts explicit
`.idw` names and discovers extensionless IDs in `.ipt`, `.iam`, `.idw` order.
Referenced model files must also be available to Inventor on the test machine.

The output uses the unchanged shared `drawing` entity described in
[the shared contract](shared-drawings.md). It has empty model parameters,
timeline, and bodies. Sheets retain collection order and names. Inventor's sheet
width and height are multiplied by ten to give millimeters; their relationship
preserves portrait or landscape orientation. Projection comes from the active
drawing standard. Base views retain names, referenced document paths, named
camera orientations, paper:model scale and centre positions measured from the
lower-left sheet corner. Positions are converted from centimetres to millimetres.
Custom cameras retain their unsupported orientation name for emitter refusal.

A resolved Inventor model path is evidence of the source, not a SolidCraft design.
The adapter records an explicit source refusal rather than inventing a `.sc`
path or drawing an empty current model. Different model references, missing
references, and suppressed references receive named refusals. There is currently
no automatic referenced-model conversion or linked-view replay. Even mapped
external base views remain blocked by SolidCraft's linked-design limitation.

Projected views and section views produce sheet/view refusals matching the shared
emitter's generated-parent-ID limitation. Other view types are refused too.
Dimensions receive stable collection-order names such as `dimension-1` and
sheet/dimension refusals explaining the generated-view-ID requirement. Extraction
never silently converts these entities to base views or unassociated paper text.
The emitter checks the source refusals before writing any drawing commands.

The add-in test runner uses public fakes for sheets, views, references, and
dimensions. It covers sheet order, paper conversion, projection, scale, view
position, source identity, and named refusals. GitHub CI runs these tests without
Inventor. Compilation against the Inventor 2016 interop and real IDW exports
still require the Windows test machine. Drawing recipe replay remains blocked.
