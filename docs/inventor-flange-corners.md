# Inventor flange corners

The trimmed corner between two 90 degree flanges inside their edges is now exported when its faces show the miter gap. See
[inventor-sheet-measuring.md](inventor-sheet-measuring.md). Not tried in Inventor yet.

Meeting full-width flange edges now refuse with the source corner relief shape,
auto-miter mode and "not verified yet". The former round and tear mappings had
synthetic replay coverage but no Inventor volume verification. See
[inventor-corner-reliefs.md](inventor-corner-reliefs.md) for the refusal matrix and
required measurements.

Nonmeeting edges retain the clearance proof. Partial widths, curved edges, and
multi-edge angles other than 90 degrees retain their named refusals. Attachment
edges are read with the end of part rolled back before the feature.

## One rule per sheet

SolidCraft applies the rule of the sheet an edge flange stands on, and 0.65 refuses a `rule` on the
flange itself. We write none. We check the flange's thickness, miter gap, and bend relief sizes against
the sheet's rule, fill in the sizes that rule leaves out, and refuse a flange that contradicts it. A
different K-factor goes on the flange.
