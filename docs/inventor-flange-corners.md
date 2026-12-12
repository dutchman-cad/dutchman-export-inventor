# Inventor flange corners

Meeting full-width flange edges now refuse with the source corner relief shape,
auto-miter mode and "not verified yet". The former round and tear mappings had
synthetic replay coverage but no Inventor volume verification. See
[inventor-corner-reliefs.md](inventor-corner-reliefs.md) for the refusal matrix and
required measurements.

Nonmeeting edges retain the clearance proof. Partial widths, curved edges, and
multi-edge angles other than 90 degrees retain their named refusals. Attachment
edges are read with the end of part rolled back before the feature.
