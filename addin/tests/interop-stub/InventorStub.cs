// TEST-ONLY HAND-MADE STUB. Never package or execute. No vendor metadata.
// Unknown call-site shapes are dynamic; see README.md for their inventory.
using System.Collections;
namespace Inventor {
public interface StubCollection : IEnumerable { dynamic this[object index] { get; } }
public delegate void ButtonDefinitionSink_OnExecuteEventHandler(NameValueMap context);
public interface ApplicationAddInServer { void Activate(ApplicationAddInSite site, bool firstTime); void Deactivate(); void ExecuteCommand(int id); object Automation { get; } }
public enum AssemblyJointTypeEnum { kStubJointType }
public enum IntentTypeEnum { kStubIntentType }
public enum PointIntentEnum { kStubPointIntent }
public enum BOMStructureEnum { kReferenceBOMStructure }
public enum ButtonDisplayEnum { kAlwaysDisplayText }
public enum CommandTypesEnum { kNonShapeEditCmdType }
public enum DocumentTypeEnum { kAssemblyDocumentObject, kPartDocumentObject }
public enum FilletTypeEnum { kEdgeFillet }
public enum HolePlacementTypeEnum { kSketchPlacementType }
public enum HoleTypeEnum { kCounterBoreHole, kCounterSinkHole, kDrilledHole }
public enum IOMechanismEnum { kFileBrowseIOMechanism }
public enum ObjectTypeEnum { kExtrudeFeatureObject, kFilletFeatureObject, kHoleFeatureObject, kRevolveFeatureObject }
public enum PartFeatureExtentDirectionEnum { kNegativeExtentDirection, kPositiveExtentDirection, kSymmetricExtentDirection }
public enum PartFeatureExtentEnum { kAngleExtent, kDistanceExtent, kFullSweepExtent, kThroughAllExtent, kToExtent }
public enum PartFeatureOperationEnum { kCutOperation, kIntersectOperation, kJoinOperation, kNewBodyOperation }
public enum SurfaceTypeEnum { kPlaneSurface }
public interface Application : StubCollection {
dynamic ActiveDocument { get; set; }
dynamic ApplicationAddIns { get; set; }
dynamic CommandManager { get; set; }
dynamic Documents { get; set; }
bool SilentOperation { get; set; }
dynamic SoftwareVersion { get; set; }
dynamic TransientBRep { get; set; }
dynamic TransientGeometry { get; set; }
dynamic TransientObjects { get; set; }
dynamic UserInterfaceManager { get; set; }
}
public interface ApplicationAddInSite : StubCollection {
dynamic Application { get; set; }
}
public interface Document : StubCollection {
dynamic AllReferencedDocuments { get; set; }
dynamic Close { get; set; }
string DisplayName { get; set; }
DocumentTypeEnum DocumentType { get; set; }
string FullFileName { get; set; }
}
public interface PartDocument : Document {
string FullDocumentName { get; set; }
dynamic ComponentDefinition { get; set; }
}
public interface AssemblyDocument : Document {
dynamic ComponentDefinition { get; set; }
}
public enum MassPropertiesAccuracyEnum { k_VeryHigh }
public interface MassProperties {
MassPropertiesAccuracyEnum Accuracy { get; set; }
double Volume { get; }
Point CenterOfMass { get; }
}
public interface PartComponentDefinition : StubCollection {
MassProperties MassProperties { get; }
dynamic Features { get; set; }
dynamic Parameters { get; set; }
dynamic SurfaceBodies { get; set; }
dynamic WorkAxes { get; set; }
dynamic WorkPlanes { get; set; }
dynamic WorkPoints { get; set; }
dynamic SetEndOfPartToTopOrBottom { get; set; }
}
public interface AssemblyComponentDefinition : StubCollection {
dynamic Constraints { get; set; }
dynamic Occurrences { get; set; }
dynamic OccurrencePatterns { get; set; }
}
public interface SheetMetalComponentDefinition : PartComponentDefinition {
dynamic ActiveSheetMetalStyle { get; set; }
dynamic Bends { get; set; }
dynamic Thickness { get; set; }
}
public interface PartFeature : StubCollection {
string Name { get; set; }
ObjectTypeEnum Type { get; set; }
bool Suppressed { get; set; }
bool IsOwnedByFeature { get; set; }
dynamic Parent { get; set; }
dynamic SetEndOfPart { get; set; }
dynamic Faces { get; set; }
}
public interface ExtrudeFeature : PartFeature {
dynamic Profile { get; set; }
dynamic Definition { get; set; }
dynamic ExtentType { get; set; }
dynamic Extent { get; set; }
dynamic ExtentTwoType { get; set; }
dynamic ExtentTwo { get; set; }
dynamic IsTwoDirectional { get; set; }
dynamic TaperAngle { get; set; }
dynamic TaperAngleTwo { get; set; }
dynamic Operation { get; set; }
dynamic SurfaceBodies { get; set; }
}
public interface RevolveFeature : PartFeature {
dynamic Profile { get; set; }
dynamic AxisEntity { get; set; }
dynamic ExtentType { get; set; }
dynamic Extent { get; set; }
dynamic ExtentTwoType { get; set; }
dynamic ExtentTwo { get; set; }
dynamic IsTwoDirectional { get; set; }
dynamic Operation { get; set; }
}
public interface FilletFeature : PartFeature {
FilletDefinition FilletDefinition { get; set; }
}
public interface HoleFeature : PartFeature {
dynamic Sketch { get; set; }
dynamic HoleCenterPoints { get; set; }
dynamic PlacementType { get; set; }
HoleTypeEnum HoleType { get; set; }
dynamic ExtentType { get; set; }
dynamic Extent { get; set; }
dynamic HoleDiameter { get; set; }
dynamic Tapped { get; set; }
dynamic CBoreDiameter { get; set; }
dynamic CBoreDepth { get; set; }
dynamic CSinkDiameter { get; set; }
dynamic CSinkAngle { get; set; }
}
public interface FlangeFeature : PartFeature {
FlangeDefinition Definition { get; }
}
public interface ContourFlangeFeature : PartFeature {
dynamic Definition { get; set; }
}
public interface CornerRoundFeature : PartFeature {
CornerRoundDefinition Definition { get; set; }
}
public interface HemFeature : PartFeature {
dynamic Definition { get; set; }
}
public interface SplitFeature : PartFeature {
dynamic Faces { get; set; }
dynamic FaceSplitSplitAll { get; set; }
}
public interface RectangularPatternFeature : PartFeature {
dynamic XCount { get; set; }
dynamic YCount { get; set; }
dynamic Definition { get; set; }
}
public interface UnfoldFeature : PartFeature {
dynamic Bends { get; set; }
dynamic StationaryFace { get; set; }
}
public interface RefoldFeature : PartFeature {
dynamic Bends { get; set; }
dynamic StationaryFace { get; set; }
}
public interface FlangeDefinition : StubCollection {
dynamic BendOptions { get; set; }
dynamic Edges { get; set; }
dynamic HeightExtent { get; set; }
dynamic HeightExtentType { get; set; }
dynamic BendPosition { get; set; }
dynamic GetWidthExtentType(Edge edge, out bool hasOverride);
}
public interface ContourFlangeDefinition : StubCollection {
dynamic ApplyAutoMitering { get; set; }
dynamic BendOptions { get; set; }
dynamic BendRadius { get; set; }
dynamic DefaultWidthExtent { get; set; }
dynamic DefaultWidthExtentType { get; set; }
dynamic ExtentDirection { get; set; }
dynamic IsUnfoldMethodOverridden { get; set; }
dynamic Operation { get; set; }
dynamic Path { get; set; }
dynamic UnfoldMethod { get; set; }
dynamic Edges { get; set; }
}
public interface CornerRoundDefinition : StubCollection {
int EdgeSetCount { get; set; }
dynamic EdgeSetItem { get; set; }
}
public interface CornerRoundEdgeSet : StubCollection {
dynamic Edges { get; set; }
dynamic Radius { get; set; }
}
public interface HemDefinition : StubCollection {
dynamic Edges { get; set; }
dynamic HemType { get; set; }
dynamic HemTypeDefinition { get; set; }
dynamic IsOnEdgeSide { get; set; }
dynamic WidthExtentType { get; set; }
}
public interface DistanceExtent : StubCollection {
dynamic Direction { get; set; }
dynamic Distance { get; set; }
}
public interface DistanceHeightExtent : StubCollection {
dynamic Direction { get; set; }
dynamic Distance { get; set; }
dynamic FlangeDirection { get; set; }
dynamic HeightDatumType { get; set; }
}
public interface AngleExtent : StubCollection {
dynamic Angle { get; set; }
dynamic Direction { get; set; }
}
public interface ThroughAllExtent : StubCollection {
dynamic Direction { get; set; }
}
public interface FilletDefinition : StubCollection {
dynamic FilletType { get; set; }
int EdgeSetCount { get; set; }
dynamic EdgeSetItem { get; set; }
}
public interface DistanceChamferDef : StubCollection {
dynamic Distance { get; set; }
dynamic Face { get; set; }
}
public interface DistanceAndAngleChamferDef : StubCollection {
dynamic Distance { get; set; }
dynamic Angle { get; set; }
dynamic Face { get; set; }
}
public interface TwoDistancesChamferDef : StubCollection {
dynamic DistanceOne { get; set; }
dynamic DistanceTwo { get; set; }
dynamic Face { get; set; }
}
public interface GeometricConstraint : StubCollection {
ObjectTypeEnum Type { get; set; }
}
public interface DimensionConstraint : StubCollection {
ObjectTypeEnum Type { get; set; }
dynamic Parameter { get; set; }
}
public interface Bend : StubCollection {
dynamic FrontFaces { get; set; }
}
public interface PlanarSketch : StubCollection {
string Name { get; set; }
dynamic Parent { get; set; }
dynamic SketchLines { get; set; }
dynamic SketchArcs { get; set; }
dynamic SketchCircles { get; set; }
dynamic SketchPoints { get; set; }
dynamic PlanarEntityGeometry { get; set; }
dynamic GeometricConstraints { get; set; }
dynamic DimensionConstraints { get; set; }
Point SketchToModelSpace(Point2d point);
}
public interface SketchEntity : StubCollection {
dynamic Parent { get; set; }
ObjectTypeEnum Type { get; set; }
}
public interface SketchLine : SketchEntity {
bool Construction { get; set; }
dynamic Geometry { get; set; }
dynamic StartSketchPoint { get; set; }
dynamic EndSketchPoint { get; set; }
dynamic Geometry3d { get; set; }
}
public interface SketchArc : SketchEntity {
bool Construction { get; set; }
dynamic CenterSketchPoint { get; set; }
dynamic StartSketchPoint { get; set; }
dynamic EndSketchPoint { get; set; }
dynamic Radius { get; set; }
dynamic SweepAngle { get; set; }
}
public interface SketchCircle : SketchEntity {
bool Construction { get; set; }
dynamic CenterSketchPoint { get; set; }
dynamic Radius { get; set; }
}
public interface SketchPoint : SketchEntity {
bool Reference { get; set; }
dynamic Geometry { get; set; }
dynamic Geometry3d { get; set; }
}
public interface SketchLine3D : SketchEntity {
dynamic Geometry { get; set; }
}
public interface SketchArc3D : SketchEntity {
dynamic Geometry { get; set; }
}
public interface Profile : StubCollection {
dynamic Parent { get; set; }
int Count { get; set; }
}
public interface ProfilePath : StubCollection {
dynamic AddsMaterial { get; set; }
dynamic Closed { get; set; }
int Count { get; set; }
}
public interface ProfileEntity : StubCollection {
dynamic Curve { get; set; }
dynamic CurveType { get; set; }
dynamic OpposedToSketchEntity { get; set; }
dynamic SketchEntity { get; set; }
}
public interface LineSegment2d : StubCollection {
Point2d StartPoint { get; set; }
Point2d EndPoint { get; set; }
}
public interface Arc2d : StubCollection {
dynamic StartPoint { get; set; }
dynamic EndPoint { get; set; }
dynamic Center { get; set; }
dynamic Radius { get; set; }
dynamic SweepAngle { get; set; }
}
public interface Circle2d : StubCollection {
dynamic Center { get; set; }
dynamic Radius { get; set; }
}
public interface LineSegment : StubCollection {
Point StartPoint { get; set; }
Point EndPoint { get; set; }
dynamic Direction { get; set; }
}
public interface Arc3d : StubCollection {
dynamic StartPoint { get; set; }
dynamic EndPoint { get; set; }
dynamic Center { get; set; }
dynamic AxisVector { get; set; }
dynamic Radius { get; set; }
double SweepAngle { get; set; }
UnitVector Normal { get; set; }
}
public interface Point : StubCollection {
double X { get; set; }
double Y { get; set; }
double Z { get; set; }
void Get(ref double[] coordinates);
}
public interface Point2d : StubCollection {
double X { get; set; }
double Y { get; set; }
}
public interface UnitVector : StubCollection {
double X { get; set; }
double Y { get; set; }
double Z { get; set; }
}
public interface Plane : StubCollection {
Point RootPoint { get; set; }
UnitVector Normal { get; set; }
}
public interface Line : StubCollection {
Point RootPoint { get; set; }
UnitVector Direction { get; set; }
}
public interface Cylinder : StubCollection {
dynamic AxisVector { get; set; }
dynamic BasePoint { get; set; }
dynamic Radius { get; set; }
}
public interface Box : StubCollection {
Point MinPoint { get; set; }
Point MaxPoint { get; set; }
}
public interface Edge : StubCollection {
dynamic Evaluator { get; set; }
dynamic Faces { get; set; }
dynamic Geometry { get; set; }
dynamic Parent { get; set; }
dynamic PointOnEdge { get; set; }
dynamic StartVertex { get; set; }
}
public interface Face : StubCollection {
dynamic Geometry { get; set; }
dynamic SurfaceType { get; set; }
dynamic Vertices { get; set; }
dynamic PointOnFace { get; set; }
dynamic SurfaceBody { get; set; }
dynamic Evaluator { get; set; }
}
public interface Vertex : StubCollection {
dynamic Point { get; set; }
}
public interface SurfaceBody : StubCollection {
string Name { get; set; }
bool IsSolid { get; set; }
bool Visible { get; set; }
dynamic Faces { get; set; }
dynamic RangeBox { get; set; }
dynamic get_Volume { get; set; }
}
public interface EdgeCollection : StubCollection {
int Count { get; set; }
}
public interface FaceCollection : StubCollection {
int Count { get; set; }
}
public interface WorkAxis : StubCollection {
string Name { get; set; }
}
public interface WorkPlane : StubCollection {
string Name { get; set; }
}
public interface WorkPoint : StubCollection {
string Name { get; set; }
dynamic Point { get; set; }
}
public interface ComponentOccurrence : StubCollection {
string Name { get; set; }
bool Suppressed { get; set; }
bool Visible { get; set; }
dynamic Grounded { get; set; }
dynamic Flexible { get; set; }
dynamic Transformation { get; set; }
dynamic Definition { get; set; }
dynamic DefinitionDocumentType { get; set; }
dynamic ReferencedDocumentDescriptor { get; set; }
dynamic SubOccurrences { get; set; }
dynamic BOMStructure { get; set; }
dynamic AppearanceSourceType { get; set; }
}
public interface ComponentOccurrences : StubCollection {
int Count { get; set; }
}
public interface AssemblyConstraint : StubCollection {
string Name { get; set; }
bool Suppressed { get; set; }
ObjectTypeEnum Type { get; set; }
}
public interface CircularOccurrencePattern : StubCollection {
}
public interface RectangularOccurrencePattern : StubCollection {
}
public interface FeatureBasedOccurrencePattern : StubCollection {
}
public interface ControlDefinitions : StubCollection {
dynamic AddButtonDefinition { get; set; }
}
public interface ButtonDefinition : StubCollection {
dynamic Delete { get; set; }
event ButtonDefinitionSink_OnExecuteEventHandler OnExecute;
}
public interface Ribbon : StubCollection {
dynamic RibbonTabs { get; set; }
}
public interface RibbonTab : StubCollection {
dynamic RibbonPanels { get; set; }
}
public interface RibbonPanel : StubCollection {
dynamic CommandControls { get; set; }
dynamic Delete { get; set; }
}
public interface NameValueMap : StubCollection {
}
public interface ObjectCollection : StubCollection {
dynamic Add { get; set; }
int Count { get; set; }
}
public interface TranslationContext : StubCollection {
IOMechanismEnum Type { get; set; }
}
public interface DataMedium : StubCollection {
string FileName { get; set; }
}
public interface TranslatorAddIn : StubCollection {
dynamic SaveCopyAs { get; set; }
dynamic get_HasSaveCopyAsOptions { get; set; }
}
public interface Parameter : StubCollection {
dynamic Value { get; set; }
string Expression { get; set; }
string Name { get; set; }
string Comment { get; set; }
dynamic get_Units { get; set; }
}
public interface MapPointCurve : StubCollection {
dynamic GetPositionPoint { get; set; }
int PointCount { get; set; }
}
public interface Path : StubCollection {
int Count { get; set; }
}
public interface TransientGeometry : StubCollection {
Point2d CreatePoint2d(double x, double y);
}
public interface CurveEvaluator : StubCollection {
void GetParamExtents(out double low, out double high); void GetPointAtParam(ref double[] parameters, ref double[] points);
}
public interface FaceProxy : StubCollection {
dynamic Geometry { get; set; }
dynamic SurfaceType { get; set; }
dynamic ContainingOccurrence { get; set; }
}
public interface EdgeProxy : StubCollection {
dynamic Geometry { get; set; }
dynamic GeometryType { get; set; }
dynamic ContainingOccurrence { get; set; }
}
public interface WorkPlaneProxy : StubCollection {
dynamic Plane { get; set; }
dynamic ContainingOccurrence { get; set; }
}
public interface WorkAxisProxy : StubCollection {
dynamic Line { get; set; }
dynamic ContainingOccurrence { get; set; }
}
public interface WorkPointProxy : StubCollection {
dynamic Point { get; set; }
dynamic ContainingOccurrence { get; set; }
}
public interface VertexProxy : StubCollection {
dynamic Point { get; set; }
dynamic ContainingOccurrence { get; set; }
}
public interface FilletConstantRadiusEdgeSet : StubCollection {
dynamic Edges { get; set; }
dynamic Radius { get; set; }
}
public interface FilletVariableRadiusEdgeSet : StubCollection {
dynamic Edges { get; set; }
dynamic ContinuityType { get; set; }
dynamic IntermediateRadiusCount { get; set; }
dynamic StartRadius { get; set; }
dynamic EndRadius { get; set; }
}
public interface UserParameter : StubCollection {
string Name { get; set; }
string Expression { get; set; }
dynamic Value { get; set; }
string Comment { get; set; }
dynamic get_Units { get; set; }
}
public interface ModelParameter : StubCollection {
string Name { get; set; }
string Expression { get; set; }
dynamic Value { get; set; }
string Comment { get; set; }
dynamic get_Units { get; set; }
}
public interface ToExtent : StubCollection {
dynamic ToEntity { get; set; }
dynamic Direction { get; set; }
}
public interface Faces : StubCollection {
int Count { get; set; }
}
public interface SurfaceBodies : StubCollection {
int Count { get; set; }
}
}
