# Inventor mirrors

Work planes and planar faces map to an explicit model-space plane in millimetres.
The exported plane records the evaluated geometry at export time.
Identical-compute extrudes and revolves replay as selected features, without
copying unrelated geometry in their resulting body. Other feature types and
compute modes retain `Mirror_features` refusals.

Body mirrors preserve NewBodyOperation: new bodies use `combine: false`,
joining the original uses `combine: true`. RemoveOriginal is refused as
`Mirror_remove_original`; missing option inputs are refused as
`Mirror_body_options`, rather than silently choosing an operation.

Synthetic join/new-body goldens extend the offset-plane body mirror example.
Windows Inventor extraction must still be verified on the target release.
