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

The emitter retains source model warnings in its report. It also warns for
Inventor lofts, including old neutral models written before the extractor guard,
that cross-kernel mapping is unverified and mass may differ. Strict timeline mode
refuses unsupported active features; partial mode skips them with a named warning.
Neither result should be treated as a verified mass match.

Regression coverage uses synthetic edge counts and synthetic warning/refusal
models only. Revalidate the native export and rebuilt mass on Windows with
Inventor before claiming an exact polygon-to-circle loft translation.
