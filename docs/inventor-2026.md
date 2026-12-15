# Inventor 2025 and 2026 port status

Inventor 2016 is tested. Inventor 2025 and 2026 are untested. No .NET target
or Inventor-facing assembly was compiled on the implementation machine: it has
neither dotnet nor Inventor. We do not infer API compatibility from a target change.

Evidence: the supplied public pages “Port .Net Framework-based project to .Net”
(P) and “Creating an Add-In” (A). Quotes below preserve their wording. These pages
establish the 2025 migration; they do not establish a separate 2026 API audit.

| Item | Status and page evidence | Implementation and remaining check |
|---|---|---|
| Add-in target and .NET version | documented — P: “Inventor 2025 has migrated from .Net Framework to .Net 8” | Keep net45 and add net8.0-windows; confirm 2026 loading. |
| Project file | documented — P: “Edit the InventorAddinSample.vbproj using a text editor” and “ApplicationManifest” | SDK-style multitarget projects share C# 5 sources. EnableWindowsTargeting is a build choice, not specified in these pages. |
| COM hosting, registration, and manifest keys | documented — P: “Add below <PropertyGroup> tag to <Project> for embedding manifest file to the result binary” and “<ApplicationManifest>$projectname$.X.manifest</ApplicationManifest>”; deployment names “InventorAddinSample.dll” | Modern target embeds DutchmanExport.X.manifest and the .addin names the managed DLL. Its clrClass uses the class GUID and modern ProgId attribute from StandardAddInServer.cs. No native COM host or registration step. Actual loading still needs a 2026 smoke test. |
| .addin manifest | documented — A: “The file that Inventor looks for has a .addin extension.” | Retain ClassId and ClientId, use Win64, LoadAutomatically, and LoadBehavior. Assembly names the managed DLL for both targets; modern load elements have a separate template. |
| Manifest folders | documented — A: “Per User, Version Dependent” and “%APPDATA%\Autodesk\Inventor 20xx\Addins\” | Install in a subfolder of that version-specific directory. Other documented roots are all-user independent Inventor Addins, all-user dependent Bin\Addins (since 2024), and per-user independent ApplicationPlugins. |
| Supported-version keys | documented — A: “These values are ignored if the manifest file is located in a version-specific folder.” | GreaterThan remains 19..; the selected year folder isolates each build. EqualTo, GreaterThan, LessThan, and NotEqualTo are documented keys; this is not a compatibility claim. |
| Interop reference | documented — P: “Re-reference Autodesk.Inventor.interop.dll” and “Embed Interop Types” to False, “Copy Local” to True | User-supplied InventorInterop path, no shipping interop or stub. Copy Local is true only for the modern target; legacy retains false. |
| Batch Marshal.GetActiveObject | not confirmed — pages do not discuss this member | Framework retains Marshal.GetActiveObject; modern uses ole32 CLSIDFromProgID and oleaut32 GetActiveObject with HRESULT exception conversion and IUnknown marshaling. Verify running-object-table attachment and failure when absent. |
| WinForms, AxHost, and stdole icons | not confirmed — no icon migration guidance in these pages | Modern UseWindowsForms and a stdole package reference; legacy retains the original stdole lookup, reference, and picture conversion. Verify both ribbon icon sizes and click events. Legacy compiler behavior otherwise retained. |
| Installer compiler | documented — P: “Install .Net 8.0 SDK” | Modern requires an 8.x SDK before staging. Legacy uses Framework csc with /langversion:5. |
| Inventor API differences | not confirmed — A says “significant effort is made to allow the API to be upward compatible” | This is not evidence that any member below is unchanged. Check typed signatures against the actual 2026 interop and dynamic calls at runtime. |

## Member verification inventory

The following conservative lexical inventory includes every dotted member token in
Inventor-facing and batch sources, including dynamic access, enum values, properties,
events, and helper or framework members. Extra non-Inventor entries are retained to
avoid hiding ambiguous receivers. Indexers and foreach enumeration must also be checked
on their receiver types. Each entry is **not confirmed** for the 2026 interop.
String-based reflective member probes are listed separately. Source file names provide
context for resolving receivers; the source remains authoritative for overload arguments.

### Program.cs

Members: `AllReferencedDocuments`, `Application`, `CharSet`, `Close`, `DllImport`, `DocumentType`, `Documents`, `Emitted`, `Equals`, `Error`, `Export`, `ExportModel`, `Flush`, `FullFileName`, `GetActiveObject`, `GetFullPath`, `HasValue`, `IO`, `IUnknown`, `InteropServices`, `Inv`, `Length`, `Marshal`, `MarshalAs`, `Messages`, `ModelPath`, `NET`, `Open`, `OrdinalIgnoreCase`, `Path`, `Report`, `Resolve`, `Runtime`, `ScriptSuffix`, `SilentOperation`, `Sink`, `ToString`, `Unicode`, `UnmanagedType`, `Validated`, `Value`, `WriteLine`, `Zero`, `bool`, `dll`, `exe`, `iam`, `ipt`, `json`, `kAssemblyDocumentObject`, `kPartDocumentObject`, `model`, `operation`.

String tokens (including reflective probes): .

### AssemblyExtractor.cs

Members: `A`, `Add`, `AngleSolutionType`, `AppearanceSourceType`, `Application`, `Area`, `AxisVector`, `B`, `BOMStructure`, `BasePoint`, `Body`, `COMException`, `CSharp`, `Cell`, `Center`, `CenterOfMass`, `CheckAsBuiltAxes`, `Cm3ToMm3`, `Collection`, `Collections`, `ComponentDefinition`, `ComponentOccurrences`, `Compose`, `ConstraintEntity`, `ConstraintWorld`, `Constraints`, `ContainingOccurrence`, `Count`, `Definition`, `DefinitionDocumentType`, `Description`, `Direction`, `DisplayName`, `Document`, `EndPoint`, `EndsWith`, `EntityOne`, `EntityTwo`, `Export`, `Extract`, `Flexible`, `Frame`, `FullDocumentName`, `Generic`, `Geometry`, `GeometryType`, `Get`, `GetType`, `Grounded`, `IEnumerable`, `Identity`, `IndexOf`, `Intent`, `IntentType`, `InteropServices`, `Inv`, `IsiAssemblyMember`, `JointType`, `Joints`, `Kind`, `Length`, `Line`, `List`, `Local`, `Map`, `MassProperties`, `MaxPoint`, `Message`, `MinPoint`, `MissingPoint`, `Name`, `Normal`, `OccurrencePatternElements`, `OccurrencePatterns`, `Occurrences`, `Ordinal`, `OrdinalIgnoreCase`, `OriginOne`, `OriginTwo`, `PatternElements`, `Plane`, `Point`, `Point3Mm`, `PointOnEdge`, `PointOnFace`, `Proxy`, `RangeBox`, `ReadLimits`, `ReferencedDocument`, `ReferencedDocumentDescriptor`, `Report`, `Root`, `RootPoint`, `Rows`, `Runtime`, `RuntimeBinder`, `RuntimeBinderException`, `SolutionType`, `StartPoint`, `StartsWith`, `SubOccurrences`, `Substring`, `Supported`, `Suppressed`, `SurfaceType`, `The`, `ToInt32`, `ToString`, `Transformation`, `TryGetValue`, `Type`, `Unique`, `Validate`, `Visible`, `Volume`, `X`, `Y`, `Z`, `kAssemblyDocumentObject`, `kPartDocumentObject`, `kReferenceBOMStructure`, `object`, `operation`, `private`, `public`, `static`, `string`, `try`, `value`.

String tokens (including reflective probes): `Angle`, `ComponentOccurrences`, `Constraint`, `Edge`, `Face`, `Flush`, `Insert`, `Mate`, `Object`, `Occurrence`, `OccurrencePatternElements`, `Occurrences`, `PatternElements`, `Vertex`.

### ExportService.cs

Members: `Add`, `AppendLine`, `Application`, `Assembly`, `BeginErrorReadLine`, `BeginOutputReadLine`, `Collections`, `Combine`, `CreateNoWindow`, `Data`, `Diagnostics`, `DocumentType`, `Emitted`, `EndsWith`, `Environment`, `ErrorDataReceived`, `Exists`, `ExitCode`, `Export`, `Extract`, `File`, `Generic`, `GetDirectoryName`, `GetEnvironmentVariable`, `GetFileNameWithoutExtension`, `GetFullPath`, `IO`, `Inv`, `IsNullOrEmpty`, `Join`, `Kill`, `Length`, `Location`, `Messages`, `Model`, `ModelPath`, `OrdinalIgnoreCase`, `OutputDataReceived`, `Path`, `PathSeparator`, `RedirectStandardError`, `RedirectStandardOutput`, `Replace`, `ScriptPath`, `Split`, `Start`, `Substring`, `Text`, `ToArray`, `ToString`, `Trim`, `UseShellExecute`, `Validated`, `WaitForExit`, `Write`, `WriteAllText`, `exe`, `json`, `kAssemblyDocumentObject`, `model`, `solidcraft`.

String tokens (including reflective probes): `DUTCHMAN_EXPORT_INVENTOR`, `PATH`, `SOLIDCRAFT_CLI`.

### Extractor.cs

Members: `A`, `Abs`, `ActiveSheetMetalStyle`, `Add`, `AddArc`, `AddArcBoundary`, `AddCircle`, `AddConstraint`, `AddDimension`, `AddLine`, `AddNurbsBoundary`, `AddPoint`, `AddProfileSpline`, `AddSpline`, `AddsMaterial`, `AffectedBodies`, `AffectedBodyTargets`, `An`, `Angle`, `Application`, `ApplyAutoMitering`, `ArcKey`, `Area`, `Assembly`, `Atan2`, `AxisEntity`, `AxisVector`, `BaseBody`, `BasePoint`, `BendOptions`, `BendPosition`, `BendRadius`, `Bends`, `BindingFlags`, `Body`, `Boundary`, `Build`, `Built`, `CBoreDepth`, `CBoreDiameter`, `CSinkAngle`, `CSinkDiameter`, `Center`, `CenterSketchPoint`, `Chamfer`, `ChamferDefinitionKind`, `ChamferKind`, `ChamferReferenceFlip`, `ChamferedEdges`, `CheckBooleanBodyScope`, `CheckOptions`, `CheckSetback`, `CheckSplitBodies`, `CheckedExtrudeOperation`, `CircleKey`, `Clear`, `Closed`, `CmToMm`, `Coil`, `CoilCompatibility`, `Collections`, `Comment`, `ComponentDefinition`, `Compute`, `Construction`, `Contains`, `ContinuityType`, `CornerRoundGroups`, `CornerSeamRefusal`, `CorrectUprightFlange`, `CosmeticLoss`, `Count`, `CreatePoint2d`, `Cross`, `CultureInfo`, `Curve`, `CurveType`, `Curves`, `DefaultWidthExtent`, `DefaultWidthExtentType`, `Definition`, `DerivedAssemblyComponents`, `DerivedPartComponents`, `Diagnostics`, `Dimension`, `DimensionConstraints`, `Dimensions`, `Direction`, `Dispatch`, `DisplayName`, `DisplayVersion`, `Distance`, `DistanceExtent`, `DistanceOne`, `DistanceTwo`, `Dot`, `EdgeSetCount`, `EdgeSetItem`, `Edges`, `Emboss`, `EmbossMode`, `EndPoint`, `EndRadius`, `EndSketchPoint`, `EndpointConnector`, `EndsWith`, `Equals`, `Evaluator`, `Export`, `Expression`, `Extent`, `ExtentDirection`, `ExtentTwo`, `ExtentTwoType`, `ExtentType`, `Extrude`, `ExtrusionProperty`, `Face`, `FaceSetCount`, `FaceSplitSplitAll`, `Faces`, `Failure`, `FeatureInput`, `FeatureReadRefusal`, `Features`, `Fillet`, `FilletDefinition`, `FilletType`, `Find`, `FirstInput`, `FlangeAudit`, `FlangeDefinition`, `FlangeDimensions`, `FlangeDirection`, `FlangeOption`, `FlangePosition`, `FlangeRead`, `FlangeRequireDistanceExtent`, `FlipDirection`, `FlipFromDirection`, `Frame`, `FrontFaces`, `Generic`, `GeometricConstraints`, `Geometry`, `Geometry3d`, `Get`, `GetFileLineNumber`, `GetFrame`, `GetMethod`, `GetName`, `GetParamExtents`, `GetPointAtParam`, `GetPositionPoint`, `GetProperty`, `GetType`, `GetValueFromExpression`, `GetValueOrDefault`, `GetWidthExtentType`, `Globalization`, `HasValue`, `HeightDatumType`, `HeightExtent`, `HeightExtentType`, `HemType`, `HemTypeDefinition`, `Hole`, `HoleCenterPoints`, `HoleDiameter`, `HoleType`, `IEnumerable`, `Id`, `IndexOf`, `InputFaces`, `InteriorPoint`, `IntermediateRadiusCount`, `Inv`, `InvariantCulture`, `InventorTwoSidesExtent`, `InvokeMember`, `InvokeMethod`, `IsEnum`, `IsOnEdgeSide`, `IsOwnedByFeature`, `IsSolid`, `IsTwoDirectional`, `IsUnfoldMethodOverridden`, `Item`, `Items`, `JObj`, `Join`, `Keep`, `Key`, `Kind`, `Length`, `LineKey`, `List`, `Loft`, `Loops`, `Materialize`, `Max`, `MaxPoint`, `MeasuredSetbacks`, `Meet`, `Member`, `MergeTangentFacesNote`, `Message`, `Min`, `MinPoint`, `MirrorBodyCombine`, `MirrorExportedSource`, `MirrorFeatureSources`, `MirrorPlane`, `ModelParameters`, `Multi`, `Name`, `Negate`, `NegativeInfinity`, `Never`, `NextId`, `Normal`, `Normalize`, `ObjectCollection`, `Only`, `Operation`, `OpposedToSketchEntity`, `Optional`, `Ordinal`, `OrdinalIgnoreCase`, `PI`, `ParallelPlaneExtent`, `Parameter`, `Parameters`, `Parent`, `PartialWidth`, `Path`, `Pattern`, `PatternDirection`, `PatternSkips`, `Pieces`, `PlacementType`, `PlanarEntityGeometry`, `Plane`, `Point`, `Point3Mm`, `PointCount`, `PointOnEdge`, `PointOnFace`, `PositiveInfinity`, `Pow`, `Profile`, `Profiles`, `Property`, `Quantity`, `RadToDeg`, `Radius`, `Rail`, `RangeBox`, `Read`, `ReadAlias`, `ReadProfile`, `ReadProfileData`, `ReadSelection`, `RectangularPatternExtent`, `RectangularPatternOptions`, `Reference`, `Reflection`, `Refusal`, `RegularLoftOptions`, `Replace`, `ReplayBodyNameAllowed`, `RequireAllBends`, `RequireAllSplitFaces`, `RequireFreeCondition`, `RequireFullEdge`, `RequireIndependentEdges`, `RequireMatchingSectionEdges`, `RequireVerifiedPlacement`, `RequiredEdgeValue`, `RequiredInput`, `Resolve`, `ResolveCorner`, `ResolveRelief`, `Revolve`, `RevolveAngle`, `RevolveAngles`, `Rolling`, `Root`, `RootPoint`, `Section`, `SelectLineRegions`, `SelectedEdges`, `Separate`, `SetEndOfPart`, `SetEndOfPartToTopOrBottom`, `SetbackVertices`, `Setbacks`, `Shell`, `ShellFaceSetCount`, `ShellInputFaces`, `Sketch`, `SketchArcs`, `SketchCircles`, `SketchEntity`, `SketchLines`, `SketchPoints`, `SketchToModelSpace`, `SketchesByName`, `SoftwareVersion`, `SourceRegionCount`, `SpatialCurve`, `Split`, `SplitBody`, `SplitFace`, `SplitFaceToolRefusal`, `SplitMode`, `Sqrt`, `StackFrame`, `StackTrace`, `StartPoint`, `StartRadius`, `StartSketchPoint`, `StartVertex`, `StartsWith`, `StationaryFace`, `Substring`, `Suppressed`, `SurfaceBodies`, `SurfaceBody`, `SurfaceType`, `Sweep`, `SweepAngle`, `SweepOptions`, `Taper`, `TaperAngle`, `TaperAngleTwo`, `Tapped`, `The`, `Thicken`, `ThickenAsOffset`, `Thickness`, `Thread`, `ThreadInfo`, `ThreadedFace`, `ThreadedFaces`, `ThroughAllExtent`, `TipAngleDegrees`, `ToArray`, `ToBoolean`, `ToDouble`, `ToEntity`, `ToExtent`, `ToFaceExtent`, `ToInt32`, `ToLowerInvariant`, `ToObject`, `ToString`, `ToolBodies`, `TransientGeometry`, `TrimSide`, `Truncate`, `TryGetValue`, `Type`, `Typed`, `UnfoldMethod`, `Unsupported`, `UnsupportedReason`, `Until`, `UserParameters`, `Value`, `Values`, `Variable`, `VariableEnds`, `Vector`, `Vector3`, `Vertices`, `Visible`, `Wall`, `Warn`, `Warnings`, `WidthExtentType`, `WithRollback`, `Work`, `WorkAxes`, `WorkGeometry`, `WorkPlanes`, `WorkPoints`, `X`, `XCount`, `Y`, `YCount`, `Z`, `angle`, `bool`, `double`, `for`, `foreach`, `get_Units`, `get_Volume`, `if`, `int`, `kAngleExtent`, `kCounterBoreHole`, `kCounterSinkHole`, `kCutOperation`, `kDistanceExtent`, `kDrilledHole`, `kEdgeFillet`, `kExtrudeFeatureObject`, `kFilletFeatureObject`, `kFullSweepExtent`, `kHoleFeatureObject`, `kIntersectOperation`, `kJoinOperation`, `kNegativeExtentDirection`, `kNewBodyOperation`, `kPlaneSurface`, `kPositiveExtentDirection`, `kRevolveFeatureObject`, `kSketchPlacementType`, `kSymmetricExtentDirection`, `kThroughAllExtent`, `kToExtent`, `object`, `outList`, `private`, `return`, `string`, `taper`, `throw`, `try`.

String tokens (including reflective probes): `Angle`, `AutomaticBlending`, `AutomaticFaceChain`, `AxisDirectionReversed`, `AxisEntity`, `BaseBody`, `Bend`, `BendRadius`, `BendReliefShape`, `BendReliefShapeEnum`, `Body1`, `BoundaryPatchFeature`, `CBoreDepth`, `CBoreDiameter`, `Centerline`, `Chamfer`, `ChamferDefinitionTypeEnum`, `ChamferFeature`, `CircularPatternFeature`, `ClockwiseRotation`, `Closed`, `CoilFeature`, `CoilType`, `CombineFeature`, `ComputeType`, `Condition`, `ConditionType`, `Constraint`, `ContourFlangeFeature`, `CornerRoundFeature`, `CornerSeamFeature`, `Count`, `CreateVerticalSurfaces`, `Curve2dTypeEnum`, `Definition`, `DeleteFaceFeature`, `Depth`, `Designation`, `Direction`, `DirectionEntity`, `DirectionMidPlanePattern`, `DirectionSpacingType`, `Distance`, `EdgeCollection`, `Edges`, `EmbossDepth`, `EmbossFace`, `EmbossFeature`, `EmbossType`, `EmbossTypeEnum`, `EndCondition`, `Entity`, `Extend`, `ExtendFeature`, `ExtendProfile`, `ExtendProfileToBody`, `ExtendSurfaceFeature`, `ExtendToFace`, `Extent`, `ExtentType`, `ExtrudeFeature`, `Face`, `FaceDraftFeature`, `FaceFeature`, `Faces`, `Fillet`, `FilletDefinition`, `FirstSectionCondition`, `FitWithinAngle`, `Flange`, `FlangeAngle`, `FlangeEdges`, `FlangeFeature`, `FlatEnd`, `FlatEndType`, `FlatStart`, `FlatStartType`, `FromEntity`, `FromFace`, `FromPlane`, `Gap`, `Geometry`, `HasConditions`, `HemFeature`, `InputEdges`, `InputFaces`, `IsModeled`, `IsParallelToSketchPlane`, `IsParamReversed`, `IsSplitBody`, `IsWeb`, `IsWebFeature`, `IsWrapped`, `Item`, `KeepToolBodies`, `KnitFeature`, `LastSectionCondition`, `Length`, `Line`, `LoftConditionEnum`, `LoftFeature`, `LoftRails`, `LoftType`, `LoftTypeEnum`, `MapPointCurves`, `MaxPoint`, `MergeTangentFaces`, `MidPlanePattern`, `MinPoint`, `MirrorFeature`, `MirrorPlaneEntity`, `Modeled`, `MoveFaceFeature`, `Name`, `Natural`, `NaturalAxisDirection`, `NewBodyOperation`, `Object`, `Operation`, `Orientation`, `OrientationMethod`, `ParallelToSketch`, `ParallelToSketchPlane`, `ParentFeatures`, `PartFeatureExtentDirectionEnum`, `PartFeatureExtentEnum`, `Path`, `PatternComputeTypeEnum`, `PatternElements`, `PatternOrientationEnum`, `PatternSpacingTypeEnum`, `Plane`, `Point`, `PointOnFace`, `Profile`, `ProfileOrientation`, `Rail`, `RangeBox`, `RectangularPatternFeature`, `RefoldFeature`, `ReliefShape`, `RemoveOriginal`, `ReplaceFaceFeature`, `RevolveFeature`, `RibFeature`, `RibThickness`, `SculptFeature`, `SectionCondition`, `Sections`, `ShellFeature`, `SketchControlPointSplines`, `SketchEllipses`, `SketchEllipticalArcs`, `SketchEntity`, `SketchEquationCurves`, `SketchSplines`, `Spacing`, `SpacingType`, `SplitBody`, `SplitFeature`, `SplitMethod`, `SplitMethodEnum`, `SplitOperation`, `SplitOperationEnum`, `SplitOperationTypeEnum`, `SplitTool`, `SplitToolEntity`, `SplitType`, `SplitTypeEnum`, `SplittingTool`, `SpotFaceDepth`, `SpotFaceDiameter`, `StitchFeature`, `Suppressed`, `SurfaceType`, `SurfaceTypeEnum`, `SweepFeature`, `SweepProfileOrientationEnum`, `SweepType`, `SweepTypeEnum`, `Tangent`, `TaperAngle`, `ThickenFeature`, `Thickness`, `ThicknessDirection`, `ThreadDesignation`, `ThreadFeature`, `ThreadInfo`, `ThreadInformation`, `ThreadedFace`, `ThreadedFaces`, `ToEntity`, `ToFace`, `ToPlane`, `Tool`, `ToolBodies`, `ToolEntity`, `TransientKey`, `TrimFeature`, `TrimSurfaceFeature`, `TwistAngle`, `Type`, `UnfoldFeature`, `UnfoldMethod`, `UnfoldMethodType`, `UnfoldMethodTypeEnum`, `Unknown`, `Value`, `Web`, `Wrap`, `WrapFace`, `X`, `X8`, `Y`, `Z`.

### FlexiblePlacement.cs

Members: `Cell`, `Compose`, `Export`, `Inv`, `Rows`, `Transformation`, `public`.

String tokens (including reflective probes): .

### Icons.cs

Members: `AntiAlias`, `Clear`, `DrawLine`, `Drawing`, `Drawing2D`, `Export`, `FillRectangle`, `Forms`, `FromArgb`, `FromImage`, `Inv`, `Max`, `SmoothingMode`, `Transparent`, `White`, `Windows`.

String tokens (including reflective probes): .

### Progress.cs

Members: `Export`, `Inv`.

String tokens (including reflective probes): .

### StandardAddInServer.cs

Members: `ActiveDocument`, `Add`, `AddButton`, `AddButtonDefinition`, `AddExtension`, `App`, `AppendAllText`, `Application`, `ApplicationData`, `AutoDual`, `Automation`, `Collect`, `Combine`, `CommandControls`, `CommandManager`, `ControlDefinitions`, `CreateDirectory`, `Delete`, `DisplayName`, `Draw`, `Emitted`, `Environment`, `Export`, `ExportModel`, `File`, `FileName`, `Filter`, `Forms`, `FullFileName`, `GetFileNameWithoutExtension`, `GetFolderPath`, `HasValue`, `IO`, `InteropServices`, `Inv`, `Inventor`, `IsNullOrEmpty`, `Message`, `Messages`, `ModelPath`, `NewLine`, `None`, `Now`, `OK`, `OnExecute`, `Path`, `Returns`, `RibbonPanels`, `RibbonTabs`, `Ribbons`, `Runtime`, `ScriptPath`, `ScriptPathFor`, `Show`, `ShowDialog`, `SpecialFolder`, `Title`, `ToPicture`, `ToString`, `UserInterfaceManager`, `Validated`, `Value`, `WaitForPendingFinalizers`, `Windows`, `addin`, `dlg`, `export`, `ipt`, `json`, `kAlwaysDisplayText`, `kNonShapeEditCmdType`, `log`, `panel`, `solidcraft`.

String tokens (including reflective probes): `Dutchman`, `Part`.

### StoredBodyTransfer.cs

Members: `Add`, `Copy`, `CreateObjectCollection`, `Export`, `Inv`, `No`, `The`, `internal`, `object`.

String tokens (including reflective probes): .

### StoredShape.cs

Members: `Add`, `Application`, `ApplicationAddIns`, `Close`, `Combine`, `ComponentDefinition`, `Copy`, `Count`, `CreateDataMedium`, `CreateNameValueMap`, `CreateObjectCollection`, `CreateTranslationContext`, `Delete`, `DerivedAssemblyComponents`, `DerivedPartComponents`, `Documents`, `Exists`, `Export`, `Features`, `File`, `FileName`, `IO`, `Inv`, `IsNullOrEmpty`, `IsSolid`, `IsiPartMember`, `ItemById`, `Message`, `Name`, `Never`, `NewGuid`, `NonParametricBaseFeatures`, `Path`, `ReadAllText`, `ReferenceComponents`, `SaveCopyAs`, `Snapshot`, `SurfaceBodies`, `ToString`, `TransientBRep`, `TransientObjects`, `Type`, `get_HasSaveCopyAsOptions`, `internal`, `kFileBrowseIOMechanism`, `kPartDocumentObject`, `scratch`, `step`, `stored`.

String tokens (including reflective probes): `N`.

## Windows 2026 acceptance checks

- Build both Inventor-facing projects with the actual 2026 interop; record compiler errors and warnings. CI compiles core and its tests on Framework and .NET 8 and compiles the add-in and batch against a test-only stub, not the actual Inventor API.
- Check the embedded X.manifest against the add-in ClassId. Confirm clean per-user discovery, loading, unloading, and restarting without COM registry entries.
- Check ribbon icons, click handling, dialogs, logs, and export of parts and assemblies; compare mass properties and refusal diagnostics with known fixtures.
- Run the batch executable with Inventor absent and running; check existing-document ownership, hidden opens, reference reporting, export, and close behavior.
- Verify every typed and dynamic member above, including collection indexers, enums, optional arguments, geometry units, and reflective fallback paths. Record 2026 evidence rather than assuming unchanged signatures or semantics.
- Exercise missing SDK and missing interop failures, side-by-side 2016/2026 installation, upgrade, and uninstall. Confirm 2016 behavior with its own interop and compiler.

## Test-only compile contract

The Windows `addin-stub-compile` job builds the hand-made
[`interop-stub`](../addin/tests/interop-stub/README.md), then the complete modern
add-in and batch projects with `InventorInterop` set to that stub. The stub README
lists every member whose shape is left dynamic. Interfaces, enumeration, dynamic
indexers, and placeholder enum values allow only a source compile check. They do
not prove real interop signatures, COM marshaling, reflection, or runtime behavior.
No 2026 member is marked compatible on the strength of a stub compile.
The normal core test project excludes the stub sources; release packaging copies
only core, inventor, and batch directories. The stub never enters the release.

The legacy template and build script are restored byte for byte from the baseline.
Legacy installer discovery uses Bin\Public Assemblies followed by the GAC fallback,
with the original stdole GAC lookup and compiler reference. Only modern discovery
uses Bin\Autodesk.Inventor.Interop.dll. Only a selected version other than 2016
produces an untested-version warning, naming that version.
