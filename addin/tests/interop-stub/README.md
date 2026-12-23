# Test-only interop stub

Hand-made from exporter call sites; no interop metadata is copied. Never package,
install, or execute it. It provides a compile check, not API compatibility evidence.
The typed mass-properties and flange feature declarations cover the source call sites.
Enum values are arbitrary placeholders. Collections expose a dynamic indexer and
IEnumerable. Typed methods model only the signatures visible in our calls.
All properties and callable slots listed below as dynamic deliberately leave their
COM shape unchecked. Their names do not prove they exist in any Inventor release.

- `StubCollection`: `ActiveDocument`, `ApplicationAddIns`, `CommandManager`, `Documents`, `SoftwareVersion`, `TransientBRep`, `TransientGeometry`, `TransientObjects`, `UserInterfaceManager`
- `ApplicationAddInSite`: `Application`
- `Document`: `AllReferencedDocuments`, `Close`
- `PartDocument`: `ComponentDefinition`
- `AssemblyDocument`: `ComponentDefinition`
- `PartComponentDefinition`: `Features`, `Parameters`, `SurfaceBodies`, `WorkAxes`, `WorkPlanes`, `WorkPoints`, `SetEndOfPartToTopOrBottom`
- `AssemblyComponentDefinition`: `Constraints`, `Occurrences`, `OccurrencePatterns`
- `SheetMetalComponentDefinition`: `ActiveSheetMetalStyle`, `Bends`, `Thickness`
- `PartFeature`: `Parent`, `SetEndOfPart`, `Faces`
- `ExtrudeFeature`: `Profile`, `Definition`, `ExtentType`, `Extent`, `ExtentTwoType`, `ExtentTwo`, `IsTwoDirectional`, `TaperAngle`, `TaperAngleTwo`, `Operation`, `SurfaceBodies`
- `RevolveFeature`: `Profile`, `AxisEntity`, `ExtentType`, `Extent`, `ExtentTwoType`, `ExtentTwo`, `IsTwoDirectional`, `Operation`
- `HoleFeature`: `Sketch`, `HoleCenterPoints`, `PlacementType`, `ExtentType`, `Extent`, `HoleDiameter`, `Tapped`, `CBoreDiameter`, `CBoreDepth`, `CSinkDiameter`, `CSinkAngle`
- `ContourFlangeFeature`: `Definition`
- `HemFeature`: `Definition`
- `SplitFeature`: `Faces`, `FaceSplitSplitAll`
- `RectangularPatternFeature`: `XCount`, `YCount`, `Definition`
- `UnfoldFeature`: `Bends`, `StationaryFace`
- `RefoldFeature`: `Bends`, `StationaryFace`
- `FlangeDefinition`: `BendOptions`, `Edges`, `HeightExtent`, `HeightExtentType`, `BendPosition`, `GetWidthExtentType`
- `ContourFlangeDefinition`: `ApplyAutoMitering`, `BendOptions`, `BendRadius`, `DefaultWidthExtent`, `DefaultWidthExtentType`, `ExtentDirection`, `IsUnfoldMethodOverridden`, `Operation`, `Path`, `UnfoldMethod`, `Edges`
- `CornerRoundDefinition`: `EdgeSetItem`
- `CornerRoundEdgeSet`: `Edges`, `Radius`
- `HemDefinition`: `Edges`, `HemType`, `HemTypeDefinition`, `IsOnEdgeSide`, `WidthExtentType`
- `DistanceExtent`: `Direction`, `Distance`
- `DistanceHeightExtent`: `Direction`, `Distance`, `FlangeDirection`, `HeightDatumType`
- `AngleExtent`: `Angle`, `Direction`
- `ThroughAllExtent`: `Direction`
- `FilletDefinition`: `FilletType`, `EdgeSetItem`
- `DistanceChamferDef`: `Distance`, `Face`
- `DistanceAndAngleChamferDef`: `Distance`, `Angle`, `Face`
- `TwoDistancesChamferDef`: `DistanceOne`, `DistanceTwo`, `Face`
- `DimensionConstraint`: `Parameter`
- `Bend`: `FrontFaces`
- `PlanarSketch`: `Parent`, `SketchLines`, `SketchArcs`, `SketchCircles`, `SketchPoints`, `PlanarEntityGeometry`, `GeometricConstraints`, `DimensionConstraints`
- `SketchEntity`: `Parent`
- `SketchLine`: `Geometry`, `StartSketchPoint`, `EndSketchPoint`, `Geometry3d`
- `SketchArc`: `CenterSketchPoint`, `StartSketchPoint`, `EndSketchPoint`, `Radius`, `SweepAngle`
- `SketchCircle`: `CenterSketchPoint`, `Radius`
- `SketchPoint`: `Geometry`, `Geometry3d`
- `SketchLine3D`: `Geometry`
- `SketchArc3D`: `Geometry`
- `Profile`: `Parent`
- `ProfilePath`: `AddsMaterial`, `Closed`
- `ProfileEntity`: `Curve`, `CurveType`, `OpposedToSketchEntity`, `SketchEntity`
- `Arc2d`: `StartPoint`, `EndPoint`, `Center`, `Radius`, `SweepAngle`
- `Circle2d`: `Center`, `Radius`
- `LineSegment`: `Direction`
- `Arc3d`: `StartPoint`, `EndPoint`, `Center`, `AxisVector`, `Radius`
- `Cylinder`: `AxisVector`, `BasePoint`, `Radius`
- `Edge`: `Evaluator`, `Faces`, `Geometry`, `Parent`, `PointOnEdge`, `StartVertex`
- `Face`: `Geometry`, `SurfaceType`, `Vertices`, `PointOnFace`, `SurfaceBody`, `Evaluator`
- `Vertex`: `Point`
- `SurfaceBody`: `Faces`, `RangeBox`, `get_Volume`
- `WorkPoint`: `Point`
- `ComponentOccurrence`: `Grounded`, `Flexible`, `Transformation`, `Definition`, `DefinitionDocumentType`, `ReferencedDocumentDescriptor`, `SubOccurrences`, `BOMStructure`, `AppearanceSourceType`
- `ControlDefinitions`: `AddButtonDefinition`
- `ButtonDefinition`: `Delete`
- `Ribbon`: `RibbonTabs`
- `RibbonTab`: `RibbonPanels`
- `RibbonPanel`: `CommandControls`, `Delete`
- `ObjectCollection`: `Add`
- `TranslatorAddIn`: `SaveCopyAs`, `get_HasSaveCopyAsOptions`
- `Parameter`: `Value`, `get_Units`
- `MapPointCurve`: `GetPositionPoint`
- `FaceProxy`: `Geometry`, `SurfaceType`, `ContainingOccurrence`
- `EdgeProxy`: `Geometry`, `GeometryType`, `ContainingOccurrence`
- `WorkPlaneProxy`: `Plane`, `ContainingOccurrence`
- `WorkAxisProxy`: `Line`, `ContainingOccurrence`
- `WorkPointProxy`: `Point`, `ContainingOccurrence`
- `VertexProxy`: `Point`, `ContainingOccurrence`
- `FilletConstantRadiusEdgeSet`: `Edges`, `Radius`
- `FilletVariableRadiusEdgeSet`: `Edges`, `ContinuityType`, `IntermediateRadiusCount`, `StartRadius`, `EndRadius`
- `UserParameter`: `Value`, `get_Units`
- `ModelParameter`: `Value`, `get_Units`
- `ToExtent`: `ToEntity`, `Direction`
