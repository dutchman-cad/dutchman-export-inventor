# Stored iPart and derived shapes

The exporter copies the single stored solid with `TransientBRep.Copy`, creates an
`ObjectCollection` with `TransientObjects.CreateObjectCollection`, inserts the
copy with `ObjectCollection.Add`, and passes that collection directly to
`NonParametricBaseFeatures.Add` in a new unlinked part document. Passing a feature
definition to `Add` fails argument conversion in Inventor 2016. The direct path
needs neither `CreateDefinition` nor `BRepEntities` assignment.

The scratch document is exported with the STEP translator's translation context,
options map, and data medium. It is closed without saving and the temporary STEP
file is deleted. The existing single-solid guard and refusal behavior remain.
No factory or parent geometry is opened to obtain the member shape.

The add-in unit runner tests the copy/collection/Add argument sequence using
fakes. Live COM binding and STEP output require Inventor 2016 validation.
