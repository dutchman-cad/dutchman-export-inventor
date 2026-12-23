// A hand-made stand-in for Inventor's library, for a compile check only. Never package, load, or run it.
//
// Names, types, and parameter kinds are from Autodesk's public Inventor 2024 API reference, not from any Autodesk file:
//   https://help.autodesk.com/cloudhelp/2024/ENU/Inventor-API/files/<page>.htm
// The page of a type or enum is its name (ContourFlangeDefinition.htm). The page of a member is <Type>_<Member>.htm
// (ContourFlangeDefinition_GetWidthExtent.htm); an indexer is <Type>_Item.htm. A member with no page says so.
//
// How the reference's notation is written here:
//   Long is int, Boolean is bool, and Variant and Object are object. An argument the page calls Output is out.
//   A property with arguments is get_<Name>(...), or StubIndexed where the code uses square brackets.
//   get_Units() stands for the Units property, as the code calls it.
//   "Derived from" is left out: the code must cast, because the reference doesn't say what .NET converts by itself.
//   A property has a setter only where the code sets it. Collections are IEnumerable, which has no page.
// To add a member, read its page first. Don't write it from the call: that hides the mistake this check is for.
using System.Collections;

namespace Inventor
{
    /// <summary>A property that takes an index in square brackets.</summary>
    public interface StubIndexed<TIndex, T> { T this[TIndex index] { get; } }

    // The handler type of ButtonDefinition_OnExecute.htm. .NET makes its name; the reference gives only the argument.
    public delegate void ButtonDefinitionSink_OnExecuteEventHandler(NameValueMap context);

    // ---- The add-in and its button ----
    public interface ApplicationAddInServer
    {
        void Activate(ApplicationAddInSite addInSiteObject, bool firstTime);
        void Deactivate();
        void ExecuteCommand(int commandID);
        object Automation { get; }
    }
    public interface ApplicationAddInSite { Application Application { get; } }
    public interface Application
    {
        Document ActiveDocument { get; }
        ApplicationAddIns ApplicationAddIns { get; }
        CommandManager CommandManager { get; }
        Documents Documents { get; }
        bool SilentOperation { get; set; }
        SoftwareVersion SoftwareVersion { get; }
        TransientBRep TransientBRep { get; }
        TransientGeometry TransientGeometry { get; }
        TransientObjects TransientObjects { get; }
        UserInterfaceManager UserInterfaceManager { get; }
    }
    public interface SoftwareVersion { string DisplayVersion { get; } }
    public interface CommandManager { ControlDefinitions ControlDefinitions { get; } }
    public interface ControlDefinitions : IEnumerable
    {
        ControlDefinition this[object index] { get; }
        ButtonDefinition AddButtonDefinition(string displayName, string internalName, CommandTypesEnum classification, object clientId, string descriptionText, string toolTipText, object standardIcon, object largeIcon, ButtonDisplayEnum buttonDisplay);
    }
    public interface ControlDefinition { void Delete(); }
    public interface ButtonDefinition
    {
        void Delete();
        event ButtonDefinitionSink_OnExecuteEventHandler OnExecute;
    }
    public interface UserInterfaceManager { Ribbons Ribbons { get; } }
    public interface Ribbons : IEnumerable { Ribbon this[object index] { get; } }
    public interface Ribbon { RibbonTabs RibbonTabs { get; } }
    public interface RibbonTabs : IEnumerable { RibbonTab this[object index] { get; } }
    public interface RibbonTab { RibbonPanels RibbonPanels { get; } }
    public interface RibbonPanels : IEnumerable
    {
        RibbonPanel this[object index] { get; }
        RibbonPanel Add(string displayName, string internalName, string clientId, string targetPanelInternalName, bool insertBeforeTargetPanel);
    }
    public interface RibbonPanel
    {
        CommandControls CommandControls { get; }
        void Delete();
    }
    public interface CommandControls
    {
        CommandControl AddButton(ButtonDefinition buttonDefinition, bool useLargeIcon, bool showText, string targetControlInternalName, bool insertBeforeTargetControl);
    }
    public interface CommandControl { void Delete(); }
    public interface NameValueMap { int Count { get; } }

    // ---- Documents and the STEP translator ----
    public interface Documents : IEnumerable
    {
        Document this[int index] { get; }
        int Count { get; }
        Document Add(DocumentTypeEnum documentType, string templateFileName, bool createVisible);
        Document Open(string fullDocumentName, bool openVisible);
    }
    public interface DocumentsEnumerator : IEnumerable
    {
        Document this[int index] { get; }
        int Count { get; }
    }
    // Not in the 2026 reference: DisplayName. See README.md.
    public interface Document
    {
        DocumentsEnumerator AllReferencedDocuments { get; }
        string DisplayName { get; }
        DocumentTypeEnum DocumentType { get; }
        string FullFileName { get; }
        void Close(bool skipSave);
    }
    // Not in the 2026 reference: DisplayName. See README.md.
    public interface PartDocument
    {
        PartComponentDefinition ComponentDefinition { get; }
        string DisplayName { get; }
        string FullDocumentName { get; }
    }
    // Not in the 2026 reference: DisplayName. See README.md.
    public interface AssemblyDocument
    {
        AssemblyComponentDefinition ComponentDefinition { get; }
        string DisplayName { get; }
    }
    public interface DocumentDescriptor { object ReferencedDocument { get; } }
    public interface ApplicationAddIns { StubIndexed<string, ApplicationAddIn> ItemById { get; } }
    public interface ApplicationAddIn { ObjectTypeEnum Type { get; } }
    public interface TranslatorAddIn
    {
        void SaveCopyAs(object sourceObject, TranslationContext context, NameValueMap options, DataMedium targetData);
        bool get_HasSaveCopyAsOptions(object sourceObject, TranslationContext context, NameValueMap defaultOptions);
    }
    public interface TranslationContext { IOMechanismEnum Type { get; set; } }
    public interface DataMedium { string FileName { get; set; } }
    public interface TransientObjects
    {
        ObjectCollection CreateObjectCollection(object objectsEnumerator);
        TranslationContext CreateTranslationContext();
        NameValueMap CreateNameValueMap();
        DataMedium CreateDataMedium();
    }
    public interface TransientBRep { SurfaceBody Copy(object entity); }
    public interface ObjectCollection : IEnumerable
    {
        object this[int index] { get; }
        int Count { get; }
        void Add(object value);
    }

    // ---- Parts ----
    public interface ComponentDefinition { object Document { get; } }
    public interface PartComponentDefinition
    {
        PartFeatures Features { get; }
        MassProperties MassProperties { get; }
        Parameters Parameters { get; }
        SurfaceBodies SurfaceBodies { get; }
        WorkAxes WorkAxes { get; }
        WorkPlanes WorkPlanes { get; }
        WorkPoints WorkPoints { get; }
        void SetEndOfPartToTopOrBottom(bool setToTop);
    }
    public interface MassProperties
    {
        MassPropertiesAccuracyEnum Accuracy { get; set; }
        double Area { get; }
        Point CenterOfMass { get; }
        double Volume { get; }
    }
    public interface Parameters
    {
        object GetValueFromExpression(string expression, object unitsSpecifier);
        ModelParameters ModelParameters { get; }
        UserParameters UserParameters { get; }
    }
    public interface ModelParameters : IEnumerable { ModelParameter this[object index] { get; } }
    public interface UserParameters : IEnumerable { UserParameter this[object index] { get; } }
    public interface Parameter
    {
        string Comment { get; }
        string Expression { get; }
        string Name { get; }
        object Value { get; }
        string get_Units();
    }
    public interface ModelParameter
    {
        string Comment { get; }
        string Expression { get; }
        string Name { get; }
        object Value { get; }
        string get_Units();
    }
    public interface UserParameter
    {
        string Comment { get; }
        string Expression { get; }
        string Name { get; }
        object Value { get; }
        string get_Units();
    }
    public interface PartFeatures : IEnumerable
    {
        PartFeature this[object index] { get; }
        int Count { get; }
    }
    public interface PartFeature
    {
        Faces Faces { get; }
        bool IsOwnedByFeature { get; }
        string Name { get; }
        ComponentDefinition Parent { get; }
        bool Suppressed { get; }
        ObjectTypeEnum Type { get; }
        void SetEndOfPart(bool before);
    }
    public interface PartFeatureExtent { ObjectTypeEnum Type { get; } }
    public interface DistanceExtent
    {
        PartFeatureExtentDirectionEnum Direction { get; }
        Parameter Distance { get; }
    }
    public interface AngleExtent
    {
        Parameter Angle { get; }
        PartFeatureExtentDirectionEnum Direction { get; }
    }
    public interface ThroughAllExtent { PartFeatureExtentDirectionEnum Direction { get; } }
    public interface ToExtent
    {
        PartFeatureExtentDirectionEnum Direction { get; }
        bool ExtendToFace { get; }
        object ToEntity { get; }
    }

    // ---- Features ----
    public interface ExtrudeFeature
    {
        ExtrudeDefinition Definition { get; }
        string Name { get; }
        SurfaceBodies SurfaceBodies { get; }
        void SetEndOfPart(bool before);
        // No page for these: the reference has them on ExtrudeDefinition only. The code read them from the feature in
        // Inventor 2016. Types as on the same members of RevolveFeature, and Parameter for the tapers, as the code needs.
        PartFeatureExtent Extent { get; }
        PartFeatureExtent ExtentTwo { get; }
        PartFeatureExtentEnum ExtentTwoType { get; }
        PartFeatureExtentEnum ExtentType { get; }
        bool IsTwoDirectional { get; }
        Profile Profile { get; }
        Parameter TaperAngle { get; }
        Parameter TaperAngleTwo { get; }
    }
    public interface ExtrudeDefinition
    {
        ObjectCollection AffectedBodies { get; }
        PartFeatureOperationEnum Operation { get; }
    }
    public interface RevolveFeature
    {
        object AxisEntity { get; }
        PartFeatureExtent Extent { get; }
        PartFeatureExtent ExtentTwo { get; }
        PartFeatureExtentEnum ExtentTwoType { get; }
        PartFeatureExtentEnum ExtentType { get; }
        bool IsTwoDirectional { get; }
        PartFeatureOperationEnum Operation { get; }
        Profile Profile { get; }
    }
    public interface HoleFeature
    {
        Parameter CBoreDepth { get; }
        Parameter CBoreDiameter { get; }
        Parameter CSinkAngle { get; }
        Parameter CSinkDiameter { get; }
        PartFeatureExtent Extent { get; }
        PartFeatureExtentEnum ExtentType { get; }
        ObjectCollection HoleCenterPoints { get; }
        Parameter HoleDiameter { get; }
        HoleTypeEnum HoleType { get; }
        HolePlacementTypeEnum PlacementType { get; }
        PlanarSketch Sketch { get; }
        bool Tapped { get; }
    }
    public interface FilletFeature
    {
        FilletDefinition FilletDefinition { get; }
        void SetEndOfPart(bool before);
    }
    public interface FilletDefinition
    {
        int EdgeSetCount { get; }
        StubIndexed<int, FilletRadiusEdgeSet> EdgeSetItem { get; }
        FilletTypeEnum FilletType { get; }
    }
    public interface FilletRadiusEdgeSet { ObjectTypeEnum Type { get; } }
    public interface FilletConstantRadiusEdgeSet
    {
        EdgeCollection Edges { get; }
        Parameter Radius { get; }
    }
    public interface FilletVariableRadiusEdgeSet
    {
        ContinuityTypeEnum ContinuityType { get; }
        EdgeCollection Edges { get; }
        Parameter EndRadius { get; }
        int IntermediateRadiusCount { get; }
        Parameter StartRadius { get; }
    }
    // No page: the reference has only the base, ChamferDefinition.htm. The names are from the code, which was
    // tried in Inventor 2016. object says nothing about the value.
    public interface DistanceChamferDef { object Distance { get; } }
    public interface DistanceAndAngleChamferDef { object Angle { get; } object Distance { get; } object Face { get; } }
    public interface TwoDistancesChamferDef { object DistanceOne { get; } object DistanceTwo { get; } object Face { get; } }
    public interface SplitFeature
    {
        Faces Faces { get; }
        bool FaceSplitSplitAll { get; }
    }
    public interface RectangularPatternFeature
    {
        RectangularPatternFeatureDefinition Definition { get; }
        // No page for these: the reference has them on RectangularPatternFeatureDefinition, As Variant. The code read them
        // from the feature in Inventor 2016, as Parameter.
        Parameter XCount { get; }
        Parameter YCount { get; }
    }
    public interface RectangularPatternFeatureDefinition
    {
        object XCount { get; }
        object YCount { get; }
    }
    public interface MirrorFeature { MirrorFeatureDefinition Definition { get; } }
    public interface MirrorFeatureDefinition
    {
        PatternComputeTypeEnum ComputeType { get; }
        object MirrorPlaneEntity { get; }
        PartFeatureOperationEnum Operation { get; }
        ObjectCollection ParentFeatures { get; }
        bool RemoveOriginal { get; }
    }

    // ---- Lofts. LoftSourceValues.cs reads these late-bound, so no compiler checks them ----
    public interface LoftFeature
    {
        LoftDefinition Definition { get; }
        SurfaceBodies SurfaceBodies { get; }
    }
    public interface LoftDefinition
    {
        object Centerline { get; }
        bool Closed { get; }
        object FirstSectionAngle { get; }
        LoftConditionEnum FirstSectionCondition { get; }
        bool FirstSectionDirectionReversed { get; }
        object FirstSectionImpact { get; }
        object FirstSectionTangentPlane { get; }
        object LastSectionAngle { get; }
        LoftConditionEnum LastSectionCondition { get; }
        bool LastSectionDirectionReversed { get; }
        object LastSectionImpact { get; }
        object LastSectionTangentPlane { get; }
        LoftRails LoftRails { get; }
        LoftTypeEnum LoftType { get; }
        MapPointCurves MapPointCurves { get; }
        bool MergeTangentFaces { get; }
        PartFeatureOperationEnum Operation { get; }
        ObjectCollection Sections { get; }
    }
    public interface LoftRails : IEnumerable
    {
        LoftRail this[int index] { get; }
        int Count { get; }
    }
    public interface LoftRail
    {
        LoftConditionEnum Condition { get; }
        bool HasConditions { get; }
        Parameter Impact { get; }
        object Rail { get; }
    }
    public interface MapPointCurves : IEnumerable
    {
        MapPointCurve this[int index] { get; }
        int Count { get; }
    }
    public interface MapPointCurve
    {
        int PointCount { get; }
        void GetPosition(int index, out object entity, out double result);
        Point GetPositionPoint(int index);
    }

    // ---- Sheet metal ----
    public interface SheetMetalComponentDefinition
    {
        SheetMetalStyle ActiveSheetMetalStyle { get; }
        Parameter BendRadius { get; }
        BendsEnumerator Bends { get; }
        Parameters Parameters { get; }
        Parameter Thickness { get; }
        UnfoldMethod UnfoldMethod { get; }
    }
    public interface SheetMetalStyle
    {
        string BendReliefDepth { get; }
        BendReliefShapeEnum BendReliefShape { get; }
        string BendReliefWidth { get; }
    }
    public interface UnfoldMethod
    {
        string kFactor { get; }
        UnfoldMethodTypeEnum UnfoldMethodType { get; }
    }
    public interface BendsEnumerator : IEnumerable
    {
        Bend this[object index] { get; }
        int Count { get; }
    }
    public interface Bend
    {
        Faces BackFaces { get; }
        Faces FrontFaces { get; }
        bool IsFlat { get; }
    }
    public interface BendOptions
    {
        object BendReliefDepth { get; }
        BendReliefShapeEnum BendReliefShape { get; }
        object BendReliefWidth { get; }
        object MinimumRemnant { get; }
    }
    public interface BendDefinition
    {
        BendOptions BendOptions { get; }
        object BendRadius { get; }
        EdgeCollection Edges { get; }
        bool IsUnfoldMethodOverridden { get; }
        UnfoldMethod UnfoldMethod { get; }
    }
    public interface BendFeature { string Name { get; } }
    public interface FaceFeature
    {
        BendFeature BendFeature { get; }
        FaceFeatureDefinition Definition { get; }
    }
    public interface FaceFeatureDefinition
    {
        BendDefinition BendDefinition { get; }
        PartFeatureExtentDirectionEnum Direction { get; }
        PartFeatureOperationEnum Operation { get; }
        Profile Profile { get; }
    }
    public interface CutFeature { CutDefinition Definition { get; } }
    public interface CutDefinition
    {
        bool CutAcrossBends { get; }
        PartFeatureExtent Extent { get; }
        PartFeatureExtentEnum ExtentType { get; }
        Profile Profile { get; }
    }
    public interface FlangeFeature { FlangeDefinition Definition { get; } }
    // Not in the 2025 and 2026 reference: BendPosition, Edges, GetWidthExtentType. See README.md.
    public interface FlangeDefinition
    {
        BendOptions BendOptions { get; }
        BendPositionEnum BendPosition { get; }
        EdgeCollection Edges { get; }
        PartFeatureExtent HeightExtent { get; }
        PartFeatureExtentEnum HeightExtentType { get; }
        PartFeatureExtentEnum GetWidthExtentType(Edge edge, out bool hasOverride);
    }
    public interface DistanceHeightExtent
    {
        Parameter Distance { get; }
        PartFeatureExtentDirectionEnum FlangeDirection { get; }
        HeightDatumTypeEnum HeightDatumType { get; }
    }
    public interface ContourFlangeFeature { ContourFlangeDefinition Definition { get; } }
    // Not in the 2026 reference: DefaultWidthExtent, DefaultWidthExtentType, Edges, GetWidthExtent, GetWidthExtentType. See README.md.
    public interface ContourFlangeDefinition
    {
        bool ApplyAutoMitering { get; }
        BendOptions BendOptions { get; }
        object BendRadius { get; }
        PartFeatureExtent DefaultWidthExtent { get; }
        PartFeatureExtentEnum DefaultWidthExtentType { get; }
        EdgeCollection Edges { get; }
        PartFeatureExtentDirectionEnum ExtentDirection { get; }
        bool IsUnfoldMethodOverridden { get; }
        PartFeatureOperationEnum Operation { get; }
        Path Path { get; }
        UnfoldMethod UnfoldMethod { get; }
        PartFeatureExtent GetWidthExtent(Edge edge);
        PartFeatureExtentEnum GetWidthExtentType(Edge edge, out bool hasOverride);
    }
    public interface HemFeature
    {
        HemDefinition Definition { get; }
        ComponentDefinition Parent { get; }
        void SetEndOfPart(bool before);
    }
    public interface HemDefinition
    {
        EdgeCollection Edges { get; }
        HemTypeEnum HemType { get; }
        object HemTypeDefinition { get; }
        bool IsOnEdgeSide { get; }
        PartFeatureExtentEnum WidthExtentType { get; }
    }
    public interface CornerRoundFeature { CornerRoundDefinition Definition { get; } }
    public interface CornerRoundDefinition
    {
        int EdgeSetCount { get; }
        StubIndexed<int, CornerRoundEdgeSet> EdgeSetItem { get; }
    }
    public interface CornerRoundEdgeSet
    {
        EdgeCollection Edges { get; }
        object Radius { get; }
    }
    public interface UnfoldFeature
    {
        BendsEnumerator Bends { get; }
        Face StationaryFace { get; }
    }
    public interface RefoldFeature
    {
        BendsEnumerator Bends { get; }
        Face StationaryFace { get; }
    }

    // ---- Sketches, profiles, and paths ----
    public interface Sketch { string Name { get; } }
    public interface PlanarSketch
    {
        DimensionConstraints DimensionConstraints { get; }
        GeometricConstraints GeometricConstraints { get; }
        string Name { get; }
        object Parent { get; }
        Plane PlanarEntityGeometry { get; }
        SketchArcs SketchArcs { get; }
        SketchCircles SketchCircles { get; }
        SketchLines SketchLines { get; }
        SketchPoints SketchPoints { get; }
        Point SketchToModelSpace(Point2d sketchCoordinate);
    }
    public interface SketchLines : IEnumerable { SketchLine this[int index] { get; } }
    public interface SketchArcs : IEnumerable { SketchArc this[int index] { get; } }
    public interface SketchCircles : IEnumerable { SketchCircle this[int index] { get; } }
    public interface SketchPoints : IEnumerable { SketchPoint this[int index] { get; } }
    public interface SketchEntity
    {
        Sketch Parent { get; }
        ObjectTypeEnum Type { get; }
    }
    public interface SketchLine
    {
        bool Construction { get; }
        SketchPoint EndSketchPoint { get; }
        LineSegment2d Geometry { get; }
        LineSegment Geometry3d { get; }
        Sketch Parent { get; }
        SketchPoint StartSketchPoint { get; }
    }
    public interface SketchArc
    {
        SketchPoint CenterSketchPoint { get; }
        bool Construction { get; }
        SketchPoint EndSketchPoint { get; }
        double Radius { get; }
        SketchPoint StartSketchPoint { get; }
        double SweepAngle { get; }
    }
    public interface SketchCircle
    {
        SketchPoint CenterSketchPoint { get; }
        bool Construction { get; }
        double Radius { get; }
    }
    public interface SketchPoint
    {
        Point2d Geometry { get; }
        Point Geometry3d { get; }
        bool Reference { get; }
    }
    public interface SketchLine3D { LineSegment Geometry { get; } }
    public interface SketchArc3D { Arc3d Geometry { get; } }
    public interface GeometricConstraints : IEnumerable { GeometricConstraint this[int index] { get; } }
    public interface GeometricConstraint { ObjectTypeEnum Type { get; } }
    public interface DimensionConstraints : IEnumerable { DimensionConstraint this[int index] { get; } }
    public interface DimensionConstraint
    {
        Parameter Parameter { get; }
        ObjectTypeEnum Type { get; }
    }
    public interface Profile : IEnumerable
    {
        ProfilePath this[int index] { get; }
        int Count { get; }
        Sketch Parent { get; }
    }
    public interface ProfilePath : IEnumerable
    {
        ProfileEntity this[int index] { get; }
        int Count { get; }
        bool AddsMaterial { get; }
        bool Closed { get; }
    }
    public interface ProfileEntity
    {
        object Curve { get; }
        Curve2dTypeEnum CurveType { get; }
        bool OpposedToSketchEntity { get; }
        SketchEntity SketchEntity { get; }
    }
    public interface Path : IEnumerable
    {
        PathEntity this[int index] { get; }
        int Count { get; }
    }
    public interface PathEntity { object SketchEntity { get; } }

    // ---- Bodies and geometry ----
    public interface SurfaceBodies : IEnumerable
    {
        SurfaceBody this[int index] { get; }
        int Count { get; }
    }
    public interface SurfaceBody
    {
        Faces Faces { get; }
        bool IsSolid { get; }
        string Name { get; }
        Box RangeBox { get; }
        bool Visible { get; }
        double get_Volume(double precisionPercent);
    }
    public interface Faces : IEnumerable
    {
        Face this[int index] { get; }
        int Count { get; }
    }
    public interface FaceCollection : IEnumerable
    {
        object this[int index] { get; }
        int Count { get; }
    }
    public interface Face
    {
        Edges Edges { get; }
        SurfaceEvaluator Evaluator { get; }
        object Geometry { get; }
        Point PointOnFace { get; }
        SurfaceBody SurfaceBody { get; }
        SurfaceTypeEnum SurfaceType { get; }
        Vertices Vertices { get; }
    }
    public interface SurfaceEvaluator { double Area { get; } }
    public interface Edges : IEnumerable
    {
        Edge this[int index] { get; }
        int Count { get; }
    }
    public interface EdgeCollection : IEnumerable
    {
        object this[int index] { get; }
        int Count { get; }
    }
    public interface Edge
    {
        CurveEvaluator Evaluator { get; }
        Faces Faces { get; }
        object Geometry { get; }
        SurfaceBody Parent { get; }
        Point PointOnEdge { get; }
        Vertex StartVertex { get; }
    }
    public interface CurveEvaluator
    {
        void GetParamExtents(out double minParam, out double maxParam);
        void GetPointAtParam(ref double[] parameters, ref double[] points);
    }
    public interface Vertices : IEnumerable { Vertex this[int index] { get; } }
    public interface Vertex { Point Point { get; } }
    public interface WorkAxes : IEnumerable { WorkAxis this[object index] { get; } }
    public interface WorkAxis
    {
        Line Line { get; }
        string Name { get; }
    }
    public interface WorkPlanes : IEnumerable { WorkPlane this[object index] { get; } }
    public interface WorkPlane
    {
        string Name { get; }
        Plane Plane { get; }
    }
    public interface WorkPoints : IEnumerable { WorkPoint this[object index] { get; } }
    public interface WorkPoint
    {
        string Name { get; }
        Point Point { get; }
    }
    public interface TransientGeometry { Point2d CreatePoint2d(double xCoord, double yCoord); }
    public interface Point
    {
        double X { get; }
        double Y { get; }
        double Z { get; }
    }
    public interface Point2d
    {
        double X { get; }
        double Y { get; }
    }
    public interface UnitVector
    {
        double X { get; }
        double Y { get; }
        double Z { get; }
    }
    public interface Box
    {
        Point MaxPoint { get; }
        Point MinPoint { get; }
    }
    public interface Plane
    {
        UnitVector Normal { get; }
        Point RootPoint { get; }
    }
    public interface Cylinder
    {
        UnitVector AxisVector { get; }
        Point BasePoint { get; }
        double Radius { get; }
    }
    public interface Line
    {
        UnitVector Direction { get; }
        Point RootPoint { get; }
    }
    public interface LineSegment
    {
        UnitVector Direction { get; }
        Point EndPoint { get; }
        Point StartPoint { get; }
    }
    public interface Arc3d
    {
        Point Center { get; }
        Point EndPoint { get; }
        UnitVector Normal { get; }
        double Radius { get; }
        Point StartPoint { get; }
        double SweepAngle { get; }
    }
    public interface LineSegment2d
    {
        Point2d EndPoint { get; }
        Point2d StartPoint { get; }
    }
    public interface Arc2d
    {
        Point2d Center { get; }
        Point2d EndPoint { get; }
        double Radius { get; }
        Point2d StartPoint { get; }
        double SweepAngle { get; }
    }
    public interface Circle2d
    {
        Point2d Center { get; }
        double Radius { get; }
    }

    // ---- Assemblies. AssemblyExtractor.cs reads most of an occurrence late-bound ----
    public interface AssemblyComponentDefinition
    {
        AssemblyConstraints Constraints { get; }
        MassProperties MassProperties { get; }
        OccurrencePatterns OccurrencePatterns { get; }
        ComponentOccurrences Occurrences { get; }
        Box RangeBox { get; }
    }
    public interface AssemblyConstraints : IEnumerable { AssemblyConstraint this[object index] { get; } }
    public interface AssemblyConstraint
    {
        string Name { get; }
        bool Suppressed { get; }
        ObjectTypeEnum Type { get; }
    }
    public interface OccurrencePatterns : IEnumerable { OccurrencePattern this[object index] { get; } }
    public interface OccurrencePattern { string Name { get; } }
    public interface CircularOccurrencePattern { string Name { get; } }
    public interface RectangularOccurrencePattern { string Name { get; } }
    public interface FeatureBasedOccurrencePattern { string Name { get; } }
    public interface ComponentOccurrences : IEnumerable
    {
        ComponentOccurrence this[int index] { get; }
        int Count { get; }
    }
    public interface ComponentOccurrencesEnumerator : IEnumerable
    {
        ComponentOccurrence this[int index] { get; }
        int Count { get; }
    }
    public interface ComponentOccurrence
    {
        AppearanceSourceTypeEnum AppearanceSourceType { get; }
        BOMStructureEnum BOMStructure { get; }
        ComponentDefinition Definition { get; }
        DocumentTypeEnum DefinitionDocumentType { get; }
        bool Flexible { get; }
        bool Grounded { get; }
        string Name { get; }
        DocumentDescriptor ReferencedDocumentDescriptor { get; }
        ComponentOccurrencesEnumerator SubOccurrences { get; }
        bool Suppressed { get; }
        Matrix Transformation { get; }
        bool Visible { get; }
    }
    public interface Matrix { double get_Cell(int row, int col); }
    public interface FaceProxy
    {
        ComponentOccurrence ContainingOccurrence { get; }
        object Geometry { get; }
        SurfaceTypeEnum SurfaceType { get; }
    }
    public interface EdgeProxy
    {
        ComponentOccurrence ContainingOccurrence { get; }
        object Geometry { get; }
        CurveTypeEnum GeometryType { get; }
    }
    public interface VertexProxy
    {
        ComponentOccurrence ContainingOccurrence { get; }
        Point Point { get; }
    }
    public interface WorkAxisProxy
    {
        ComponentOccurrence ContainingOccurrence { get; }
        Line Line { get; }
    }
    public interface WorkPlaneProxy
    {
        ComponentOccurrence ContainingOccurrence { get; }
        Plane Plane { get; }
    }
    public interface WorkPointProxy
    {
        ComponentOccurrence ContainingOccurrence { get; }
        Point Point { get; }
    }

    // ---- Enums ----
    // Every value on the page, except ObjectTypeEnum, which has only the ones the code names.
    public enum AppearanceSourceTypeEnum
    {
        kOverrideAppearance = 100609, kFeatureAppearance = 100610, kBodyAppearance = 100611,
        kPartAppearance = 100612, kWeldsAppearance = 100613, kMaterialAppearance = 100614,
        kComponentOccurrenceAppearance = 100615, kDefaultAppearance = 100616, kMeshFeatureAppearance = 100617
    }
    public enum AssemblyJointTypeEnum
    {
        kRigidJointType = 102401, kRotationalJointType = 102402, kSlideJointType = 102403,
        kCylindricalJointType = 102404, kPlanarJointType = 102405, kBallJointType = 102406
    }
    public enum BaseFeatureOutputTypeEnum
    {
        kSurfaceOutputType = 90113, kSolidOutputType = 90114, kCompositeOutputType = 90115
    }
    public enum BendPositionEnum
    {
        kBendPositionOutsideBaseFace = 75009, kBendPositionAdjacentFace = 75010,
        kBendPositionInsideBendFace = 75011, kBendPositionTangentToSideFace = 75012,
        kBendPositionInnerEdgeOffset = 75013, kBendPositionOuterEdgeOffset = 75014,
        kBendPositionInsideReferencePlane = 75015, kBendPositionOutsideReferencePlane = 75016
    }
    public enum BendReliefShapeEnum
    {
        kStraightBendReliefShape = 27905, kRoundBendReliefShape = 27906, kDefaultBendReliefShape = 27907,
        kTearBendReliefShape = 27908
    }
    public enum BOMStructureEnum
    {
        kDefaultBOMStructure = 51969, kNormalBOMStructure = 51970, kPhantomBOMStructure = 51971,
        kReferenceBOMStructure = 51972, kPurchasedBOMStructure = 51973, kInseparableBOMStructure = 51974,
        kVariesBOMStructure = 51975
    }
    public enum ButtonDisplayEnum
    {
        kNoTextWithIcon = 43009, kAlwaysDisplayText = 43010, kDisplayTextInLearningMode = 43011
    }
    public enum CommandTypesEnum
    {
        kShapeEditCmdType = 1, kQueryOnlyCmdType = 2, kFileOperationsCmdType = 4, kFilePropertyEditCmdType = 8,
        kUpdateWithReferencesCmdType = 16, kNonShapeEditCmdType = 32, kEditMaskCmdType = 57,
        kReferencesChangeCmdType = 64, kSchemaChangeCmdType = 128, kModelStateUpdatesCmdType = 256,
        kModelStateSmudgeCmdType = 512, kViewRepSmudgeCmdType = 1024
    }
    public enum ContinuityTypeEnum
    {
        kTangentContinuity = 61953, kCurvatureContinuity = 61954
    }
    public enum Curve2dTypeEnum
    {
        kUnknownCurve2d = 5249, kLineCurve2d = 5250, kLineSegmentCurve2d = 5251, kCircleCurve2d = 5252,
        kCircularArcCurve2d = 5253, kEllipseFullCurve2d = 5254, kEllipticalArcCurve2d = 5255,
        kBSplineCurve2d = 5256, kPolylineCurve2d = 5257
    }
    public enum CurveTypeEnum
    {
        kUnknownCurve = 5121, kLineCurve = 5122, kLineSegmentCurve = 5123, kCircleCurve = 5124,
        kCircularArcCurve = 5125, kEllipseFullCurve = 5126, kEllipticalArcCurve = 5127, kBSplineCurve = 5128,
        kPolylineCurve = 5129
    }
    public enum DocumentTypeEnum
    {
        kUnknownDocumentObject = 12289, kPartDocumentObject = 12290, kAssemblyDocumentObject = 12291,
        kDrawingDocumentObject = 12292, kPresentationDocumentObject = 12293, kDesignElementDocumentObject = 12294,
        kForeignModelDocumentObject = 12295, kSATFileDocumentObject = 12296, kNoDocument = 12297,
        kNestingDocument = 12298
    }
    public enum FilletTypeEnum
    {
        kEdgeFillet = 61697, kFaceFillet = 61698, kFullRoundFillet = 61699
    }
    public enum HeightDatumTypeEnum
    {
        kHeightDatumOuter = 75521, kHeightDatumInner = 75522, kHeightDatumTangent = 75523,
        kHeightDatumOuterOrtho = 75524, kHeightDatumInnerOrtho = 75525
    }
    public enum HemTypeEnum
    {
        kSingleHemType = 75265, kTeardropHemType = 75266, kRolledHemType = 75267, kDoubleHemType = 75268
    }
    public enum HolePlacementTypeEnum
    {
        kSketchPlacementType = 48897, kLinearPlacementType = 48898, kConcentricPlacementType = 48899,
        kPointPlacementType = 48900
    }
    public enum HoleTypeEnum
    {
        kDrilledHole = 21505, kCounterSinkHole = 21506, kCounterBoreHole = 21507, kSpotFaceHole = 21508
    }
    public enum IntentTypeEnum
    {
        kPointEnumIntent = 58113, kPoint2dIntent = 58114, kParameterIntent = 58115, kGeometryIntent = 58116,
        kNoPointIntent = 58117, kPointIntent = 58118
    }
    public enum IOMechanismEnum
    {
        kUnspecifiedIOMechanism = 13057, kDataDropIOMechanism = 13058, kFileBrowseIOMechanism = 13059,
        kPasteSpecialIOMechanism = 13060
    }
    public enum LoftConditionEnum
    {
        kFreeLoftCondition = 34305, kTangentLoftCondition = 34306, kAngleLoftCondition = 34307,
        kDirectionLoftCondition = 34307, kSmoothLoftCondition = 34308, kSharpPointLoftCondition = 34309,
        kTangentToPlaneLoftCondition = 34310
    }
    public enum LoftTypeEnum
    {
        kRegularLoft = 60929, kLoftWithRails = 60930, kLoftWithCenterline = 60931,
        kLoftWithAreaGraphSections = 60932
    }
    public enum MassPropertiesAccuracyEnum
    {
        k_Low = 24577, k_Medium = 24578, k_High = 24579, k_VeryHigh = 24580, k_None = 24581
    }
    public enum ObjectTypeEnum
    {
        kExtrudeFeatureObject = 83910656, kFilletFeatureObject = 83911680, kHoleFeatureObject = 83912192,
        kRevolveFeatureObject = 83914240
    }
    public enum PartFeatureExtentDirectionEnum
    {
        kPositiveExtentDirection = 20993, kNegativeExtentDirection = 20994, kSymmetricExtentDirection = 20995
    }
    public enum PartFeatureExtentEnum
    {
        kDistanceExtent = 20737, kAngleExtent = 20738, kFullSweepExtent = 20739, kToNextExtent = 20740,
        kToExtent = 20741, kFromToExtent = 20742, kThroughAllExtent = 20743, kPitchAndRevolutionCoilExtent = 20744,
        kRevolutionAndHeightCoilExtent = 20745, kPitchAndHeightCoilExtent = 20746, kSpiralCoilExtent = 20747,
        kFlangeDistanceExtent = 20748, kFlangeToExtent = 20749, kFlangeLegacyDistanceExtent = 20750,
        kEdgeWidthExtent = 20751, kWidthOffsetWidthExtent = 20752, kOffsetWidthExtent = 20753,
        kFromToWidthExtent = 20754, kCenteredWidthExtent = 20755, kCutAcrossBendsExtent = 20756,
        kDistanceFromFaceExtent = 20757
    }
    public enum PartFeatureOperationEnum
    {
        kJoinOperation = 20481, kCutOperation = 20482, kIntersectOperation = 20483, kSurfaceOperation = 20484,
        kNewBodyOperation = 20485
    }
    public enum PatternComputeTypeEnum
    {
        kIdenticalCompute = 47361, kAdjustToModelCompute = 47362, kOptimizedCompute = 47363
    }
    public enum PointIntentEnum
    {
        kStartPointIntent = 57857, kEndPointIntent = 57858, kMidPointIntent = 57859, kCenterPointIntent = 57860,
        kCircularLeftPointIntent = 57861, kCircularRightPointIntent = 57862, kCircularTopPointIntent = 57863,
        kCircularBottomPointIntent = 57864, kAxisStartPointIntent = 57865, kAxisMidPointIntent = 57866,
        kAxisEndPointIntent = 57867, kPlanarFaceCenterPointIntent = 57868, kTopLeftPointIntent = 57869,
        kTopMiddlePointIntent = 57870, kTopRightPointIntent = 57871, kBottomLeftPointIntent = 57872,
        kBottomMiddlePointIntent = 57873, kBottomRightPointIntent = 57874, kLeftMiddlePointIntent = 57875,
        kRightMiddlePointIntent = 57876
    }
    public enum SurfaceTypeEnum
    {
        kUnknownSurface = 5889, kPlaneSurface = 5890, kCylinderSurface = 5891, kEllipticalCylinderSurface = 5892,
        kConeSurface = 5893, kEllipticalConeSurface = 5894, kTorusSurface = 5895, kSphereSurface = 5896,
        kBSplineSurface = 5897
    }
    public enum UnfoldMethodTypeEnum
    {
        kLinearUnfoldMethod = 28673, kBendTableUnfoldMethod = 28674, kCustomEquationUnfoldMethod = 28675
    }
}
