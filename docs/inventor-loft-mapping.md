# Inventor loft section mapping

A profile point selects a region. It does not specify the seam, generated splits,
or automatic correspondence Inventor uses between loft sections. Identical
section dimensions do not guarantee identical interpolated surfaces across kernels.
MergeTangentFaces controls topology and does not repair this correspondence.

The extractor refuses sections with differing total edge counts, including
polygon-to-circle transitions, with a named automatic section mapping diagnostic.
This is conservative: equal edge counts are not proof of equivalence, and rails
or connectors do not currently waive the check. An exact translation needs a
verified representation of Inventor's generated correspondence and surface shape.

The emitter retains source model warnings in its report. Strict timeline mode
refuses unsupported active features; partial mode skips them with a named warning.
Neither result should be treated as a verified mass match.

Regression coverage uses synthetic edge counts and synthetic warning/refusal
models only. Revalidate the native export and rebuilt mass on Windows with
Inventor before claiming an exact polygon-to-circle loft translation.

The unequal-edge diagnostic names both section numbers and their edge counts.
For example, a four-edge section followed by a six-edge section is refused as
not supported yet. Split the section with fewer edges so both have the same
number of edges, then verify the rebuilt shape. This edit removes the count
mismatch; it does not establish equivalence of the two kernels' loft surfaces.

Implementation review: `ReadLoft` counts all `ProfilePath` entities and calls
`RequireMatchingSectionEdges` before reading rails or `MapPointCurves`.
`ReadLoftConnectors` uses `MapPointCurve.PointCount` and `GetPositionPoint` but
only translates exported line endpoints to curve parameters zero or one.
Interior points and arc parameters have no verified translation. Splitting
curves at those positions would also require proving the resulting loft's
correspondence and interpolation match Inventor, not just its boundary curves.
The shared emitter's `emit_loft_wall` resolves section sketches and forwards
rails and connectors; it does not implement or verify that correspondence.
Its connector passthrough test proves serialization only.

The SolidCraft 0.62 loft schema and executable are not available in this
worktree. The neutral model schema describes section profile selection, not
Inventor's generated splitting. Consequently, acceptance of unequal sections
by SolidCraft 0.62 has not been established here and cannot justify removing
the refusal. No exact unequal-section path is claimed from this code review.
The fake section-count cases cover both count orders and a later mismatch.
Native P11a and P11b replay and shape validation remain required on Inventor.
