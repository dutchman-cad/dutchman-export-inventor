# Stored shapes

The exporter copies each stored solid with `TransientBRep.Copy`, puts the
copy in an `ObjectCollection`, and adds it to a new unlinked part document with
`NonParametricBaseFeatures.CreateDefinition` and `AddByDefinition`. Inventor 2016
refuses the collection in `NonParametricBaseFeatures.Add` ("Could not convert
argument 0").

The scratch document is exported with the STEP translator's translation context,
options map, and data medium. It is closed without saving and the temporary STEP
file is deleted. Each solid gets its own scratch document, STEP entry, and listed body with
Inventor's volume, area, and center of mass. A surface body is left out, and
the notes name it.
No factory or parent geometry is opened to obtain the member shape.

The add-in unit runner tests the copy, collection, and definition sequence using
fakes. The COM binding and the STEP output were checked with an iPart member on
Inventor 2016 while a shape held one solid; listing several solids and their
mass properties from the scratch document isn't proven there yet.

A part with a refused step that shapes a body uses the same route. The stored shape
then replaces the `timeline`, and what was read of the history stays in the model as
`replaced_timeline`. The emitter and the validator don't use it. A body with
several lumps is split by copying each outer `FaceShell` with
`TransientBRep.Copy`. That copy is not proven on a real Inventor yet; the
exporter refuses the shape when the copies' volumes don't add up to the body's.
