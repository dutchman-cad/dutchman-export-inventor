# Unverified Inventor API members

- SplitFeature.Definition: no SplitFeature entry was found in the supplied
  inv2016-members-add.txt or inv2016-members2.txt dumps. A definition getter
  exposing the original selected faces remains unverified.
- SplitFeature.SurfaceBody and SplitFeature.Faces: neither establishes the
  consumed selected-face subset. Do not substitute output topology for input
  selection without a verified Inventor 2016 correspondence API.
- SetToSplitFaces FacesOrBody is an input argument, not a verified getter.
  Selected-face splits remain refused by name pending a verified input API.

Multi-region extrusion already preserves selected paths. Disconnected new-body
regions remain refused because replay body identity differs. Runtime Inventor
and SolidCraft replay validation remains outstanding for this lane.
