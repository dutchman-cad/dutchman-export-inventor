# Inventor flange corners

Full-width edges sharing an endpoint can be exported together at 90 degrees when
`Definition.ApplyAutoMitering` is true. SolidCraft closes meeting bends with the
rule's gap. The exporter reads `Definition.MiterGap.Value` in centimeters and
writes millimeters to a dedicated flange rule, preserving its bend relief.
Attachment edges are still read with the end of part rolled back before the
feature; the stored definition's empty Edges collection is not used.

`Definition.CornerOptions.CornerReliefShape` maps round (28417) to `round` and
tear (28419) to `tear`. `CornerReliefSize.Value` becomes the per-feature
`corner_relief` in millimeters. Auto-mitering off is refused by name. Square
(28418) is refused by name: the SolidCraft reference lists `rectangular` but does
not establish that its geometry matches Inventor square relief. Other relief
values and unreadable members are also refused rather than defaulted.

Nonmeeting edges retain the clearance proof. Partial widths, curved edges, and
multi-edge angles other than 90 degrees retain their named refusals.

The synthetic `sheet_flange_corner` model and golden exercise meeting edges with
a round relief and a dedicated gap rule. SolidCraft 0.61 replay exited 0.
