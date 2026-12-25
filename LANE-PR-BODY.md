## What changes for you

- **Fillets with a tangent chain** round every edge Inventor rounded, not only the picked ones.
- **Variable fillets** keep the radii between their ends. This works along a straight edge between flat faces.
- **Fillets with several edge sets** come over even when one set has a variable radius, as one step for each set.
- **Face fillets** come over when the two sets of faces meet at an edge.
- **All rounds and all fillets** come over when every edge can be read.
- **Chamfers with two sizes** have each size on the face where the finished chamfer shows it.
- **Partial chamfers** are refused. They came over along the whole edge.

A variable fillet is now refused when the finished round doesn't show how its radius changes, for example along a curved
edge or with Inventor's smooth radius transition. Before, a straight change was assumed.

Full round fillets are still refused, because the model shared with the Fusion exporter has no field for them.

## Not tested

Nothing here was compiled or run, and no part was tried in Inventor. `docs/inventor-rounds.md` lists what is assumed
about Inventor, with a short read-only macro for each question.
