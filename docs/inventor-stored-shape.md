# Stored iPart and derived shapes

The exporter copies the single stored solid with `TransientBRep.Copy`, puts the
copy in an `ObjectCollection`, and adds it to a new unlinked part document with
`NonParametricBaseFeatures.CreateDefinition` and `AddByDefinition`. Inventor 2016
refuses the collection in `NonParametricBaseFeatures.Add` ("Could not convert
argument 0").

The scratch document is exported with the STEP translator's translation context,
options map, and data medium. It is closed without saving and the temporary STEP
file is deleted. The existing single-solid guard and refusal behavior remain.
No factory or parent geometry is opened to obtain the member shape.

The add-in unit runner tests the copy, collection, and definition sequence using
fakes. The COM binding and the STEP output were checked with an iPart member on
Inventor 2016.
