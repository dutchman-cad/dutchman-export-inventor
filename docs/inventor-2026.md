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
| Interop reference | documented — P: “Re-reference Autodesk.Inventor.interop.dll” and “Embed Interop Types” to False, “Copy Local” to True | The user supplies the InventorInterop path. Releases include neither the interop nor the stub. Copy Local is true only for the modern target; legacy retains false. |
| Batch Marshal.GetActiveObject | not confirmed — pages do not discuss this member | Framework retains Marshal.GetActiveObject; modern uses ole32 CLSIDFromProgID and oleaut32 GetActiveObject with HRESULT exception conversion and IUnknown marshaling. Verify running-object-table attachment and failure when absent. |
| WinForms, AxHost, and stdole icons | not confirmed — no icon migration guidance in these pages | Modern UseWindowsForms and a stdole package reference; legacy retains the original stdole lookup, reference, and picture conversion. Verify both ribbon icon sizes and click events. Legacy compiler behavior otherwise retained. |
| Installer compiler | documented — P: “Install .Net 8.0 SDK” | Modern requires an 8.x SDK before staging. Legacy uses Framework csc with /langversion:5. |
| Inventor API differences | not confirmed — A says “significant effort is made to allow the API to be upward compatible” | This is not evidence that any member below is unchanged. Check typed signatures against the actual 2026 interop and dynamic calls at runtime. |

## Inventor members the code uses

No member here is confirmed for Inventor 2025 or 2026.

**Typed members.** The [stand-in](../addin/tests/interop-stub/InventorStub.cs) lists every one, with its type from
Autodesk's reference. Its [README](../addin/tests/interop-stub/README.md) lists the ones the reference doesn't have.

**Members that newer references leave out.** Autodesk's 2026 reference no longer has 11 members that the code uses, and the
2025 reference lacks three of them: the edges, bend position, and width extent type of a flange; the edges and width extents
of a contour flange; and `DisplayName` of a document. The code compiles with and without them: it asks Inventor's library
for each one by name and reads the old member where there is one. The README's table says what it reads otherwise. The
stand-in leaves all 11 out, so the CI job shows that the code compiles without them.

Where the library has the member, the call is the same one the compiler wrote before: it goes through the library's own
interface, not through `IDispatch`, where Inventor 2016 hides `FlangeDefinition.Edges`.

**Check these first in Inventor 2026** (the first two in 2025 too):

1. An edge flange. If the library has no `BendPosition`, every edge flange is refused, and the reason gives its
   `FlangePlacementType`. Build one flange for each bend position the dialog offers and note the type of each. The
   positions can't be mapped before that.
2. A flange on several edges, with two edge sets of different widths. Its source values must list every edge once, in
   order. The pages don't say that sets count from 1. If they count from 0, the flange is refused as unreadable.
3. A contour flange that stands alone, made as the first feature. It exports only if `WidthExtentsFromSketchPlane` is true
   for it, and the pages don't say that it is. If it's refused for that, note the value.
4. A contour flange measured from its sketch that bends from an edge of an earlier sheet. It must be refused as attached.
5. The names of a part and an assembly. Look before the first save and again after it. `FullDisplayName` may say more than
   `DisplayName` did. In 2026.0, which came before `FullDisplayName`, `DisplayName` may still be there.

**Late-bound members.** No compiler checks these, so a tester must. Several are other spellings that the code tries in turn.

| File | Members read by name or through `dynamic` |
|---|---|
| `AssemblyExtractor.cs` | `IsiAssemblyMember`, `AssemblyComponentDefinition.Document`, `SolutionType`, `EntityOne`, `EntityTwo`, `Joints`, `Definition`, `JointType`, `OriginOne`, `OriginTwo`, `Geometry`, `PointOnFace`, `PointOnEdge`, `Intent`, `IntentType`, `OccurrencePatternElements`, `PatternElements`, `Occurrences`, `ComponentOccurrences`, and the members of `ComponentOccurrence` in the stand-in |
| `FlexiblePlacement.cs` | `Transformation.Cell` |
| `StoredShape.cs`, `StoredBodyTransfer.cs` | `IsiPartMember`, `ReferenceComponents.DerivedPartComponents`, `ReferenceComponents.DerivedAssemblyComponents`, `Features.NonParametricBaseFeatures.Add`, `TransientBRep.Copy`, `TransientObjects.CreateObjectCollection`, `ObjectCollection.Add` |
| `Extractor.cs` | The names passed to `Property`, `SourceField`, `Need`, `Maybe`, and `EdgeRead`, and to the `Read`, `FeatureInput`, `RequiredInput`, and `FirstInput` methods in `addin/core` |
| `AttachmentEdges.cs`, `FlangeCompatibility.cs`, `DesignFiles.cs` | The 11 members above and what replaces them, each with its page beside the read |
| `Extractor.cs`, second distances | `IsDistanceWidthExtentAsymmetric`, `DistanceWidthExtentTwo`, `DistanceFromFaceExtent.IsTwoDirectional`, and `DistanceFromFaceExtent.DistanceTwo`, only when the library has them |
| `LoftSourceValues.cs` | The members of `LoftDefinition`, `LoftRail`, and `MapPointCurve`, each with its page beside the read |

Two late-bound names have no page either:

- `Bend.InternalName`, the name of a bend in the source values. Without it the name is listed as unread.
- `NewBodyOperation` of a mirror. The reference has `MirrorFeatureDefinition.Operation` since Inventor 2017. Where
  Inventor lacks the old name, a mirror of whole bodies is refused by name.

## Windows 2026 acceptance checks

- Build both Inventor-facing projects with the actual 2026 interop; record compiler errors and warnings. CI compiles core and its tests on Framework and .NET 8 and compiles the add-in and batch against a test-only stub, not the actual Inventor API.
- Check the embedded X.manifest against the add-in ClassId. Confirm clean per-user discovery, loading, unloading, and restarting without COM registry entries.
- Check ribbon icons, click handling, dialogs, logs, and export of parts and assemblies; compare mass properties and refusal diagnostics with known fixtures.
- Run the batch executable with Inventor absent and running; check existing-document ownership, hidden opens, reference reporting, export, and close behavior.
- Verify every typed and late-bound member above, including collection indexers, enums, optional arguments, geometry units, and reflective fallback paths. Record 2026 evidence rather than assuming unchanged signatures or semantics.
- Check a two-way extrusion from a work plane with a draft: whether `TaperAngleTwo` can be read when the feature itself is not two-directional, and whether it holds the second side's draft.
- Read a K-factor on a Windows with a decimal comma, and record the text that `kFactor` gives.
- Exercise missing SDK and missing interop failures, side-by-side 2016/2026 installation, upgrade, and uninstall. Confirm 2016 behavior with its own interop and compiler.

## Test-only compile contract

The Windows `addin-stub-compile` job builds the hand-made
[`interop-stub`](../addin/tests/interop-stub/README.md), then both modern projects.
`InventorInterop` points at that stub. The stub README says what this check leaves
out: late-bound reads, conversions, and values. It allows only a source compile check. It does
not prove real interop signatures, COM marshaling, reflection, or runtime behavior.
No 2026 member is marked compatible on the strength of a stub compile.
The normal core test project excludes the stub sources; release packaging copies
only core, inventor, and batch directories. The stub never enters the release.

The Inventor 2016 template and build script are unchanged. For 2016, the installer looks in
Bin\Public Assemblies first. If the interop isn't there, it looks in the GAC. It finds stdole in the GAC as before. Only modern discovery
uses Bin\Autodesk.Inventor.Interop.dll. Only a selected version other than 2016
produces an untested-version warning, naming that version.
