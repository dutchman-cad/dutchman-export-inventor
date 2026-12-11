# Changelog

All notable changes to this project are listed here.

## Unreleased

- Skeleton: the Inventor 2016 add-in loads and adds **Export to SolidCraft** to the Part
  environment's Tools tab; the `dutchman-export-inventor` module program (`info`,
  `install-addin`, `open-docs`, `emit`, `validate`); the neutral model schema and
  `solidcraft-emit` shared with the Fusion exporter.
- The add-in reads sketches (lines, arcs, circles, points), extrude, revolve, fillet, and
  hole features, user and model parameters, work geometry, and the part's mass properties
  into the neutral model. Other features become `unsupported` rows with a warning.
