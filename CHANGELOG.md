# Changelog

All notable changes to this project are listed here.

## Unreleased

### Added
- Build and install the add-in for Inventor 2025 and 2026, which run add-ins on .NET 8. The installer picks the build from the Inventor version and needs the .NET 8 SDK there. **Nobody has tried it in Inventor 2025 or 2026 yet**; Inventor 2016 is the tested version. See docs/inventor-2026.md.

### Fixed
- Build the add-in also where Inventor's library no longer has 11 members that Autodesk's 2025 and 2026 references leave out. One missing member would have stopped the install. The export reads what replaces them. An edge flange is refused where Inventor has no bend position. Not tried in Inventor. See docs/inventor-2026.md.
- Read the sizes of a refused flange the same way on a Windows that writes numbers with a decimal comma. A size given as text with a comma is listed as unread: 1,5 could be read as 15. Not tried in Inventor.
- Check a contour flange for the second width distance that Inventor has since 2023. The export used only the first one, so the part could come out too narrow without a word. Two equal distances are exported as a symmetric width; two different ones are refused, with both values. Not tried in Inventor. See docs/inventor-contour-flange.md.
- Export both distances of an extrusion that starts from a work plane and goes both ways (Inventor 2018 and later). The second one was ignored. Not tried in Inventor.
- Read a contour flange's K-factor the same way on a Windows that writes numbers with a decimal comma. Inventor gives it as text, and 0.44 could be read as 44. Text such as 0,44 is read as 0.44, and any other comma is refused; it could come out as a wrong K-factor. Not tried in Inventor.
- Keep the profiles of a refused sheet-metal cut when another feature runs along a spline of the same sketch backward or uses only a piece of it. All of them were named in `unread`, even when the cut didn't use the spline, so the cut couldn't be rebuilt. `reversed` fits the exported spline, also when a later feature turns it. A region given by a point is kept too when the cut itself uses a piece of a spline that the export doesn't have. A curve that is missing or really differs is named. Not tried in Inventor yet. See docs/source-values.md.
- Name the curves or region of a loft section, rail, or center line that is its whole sketch when a later feature adds a piece of a spline to that sketch. A reader would have taken the piece as part of the section. Not tried in Inventor yet. See docs/inventor-loft-mapping.md.
- Keep a loft's point mapping, rails, and sections when a profile runs along a spline of the same sketch backward or uses only a piece of it. They were all named in `unread`, even on a line beside the spline, so the loft couldn't be rebuilt. A map point on such a spline gives its position along the exported curve, and a rail says in `reversed` when it runs along it backward. A curve that really differs is named. Not tried in Inventor yet. See docs/inventor-loft-mapping.md.
- Write a loft's sections, rails, center line, operation, end conditions (with angle and weight), point mapping, and the result's volume and area to the model file, so other programs can rebuild it. Lofts between sections with different numbers of edges have it too. Whatever can't be read is named in `unread`. Not tried in Inventor yet. See docs/inventor-loft-mapping.md.
- Write a spline or ellipse that several features use once. When one feature ran along it backward and another used it again, the sketch got a second copy on top of the first, and a third use could turn that copy around. A profile now says in `reversed` which splines it runs along backward. See docs/inventor-sketch-nurbs.md.
- Save the finished shape of a part that comes over without its steps. The export named a STEP file it never wrote, so SolidCraft couldn't build the design.
- Keep holes, fillets, and chamfers of an assembly in their own part. A hole could drill an earlier part that stood at the same place, and a fillet or chamfer there stopped the design.
- Write each parameter after the ones its formula uses. An older parameter can use a newer one in Inventor; the whole design then failed to build in SolidCraft.
- State the unit of counts and of every parameter that isn't in millimeters, angles too. A count of 2 arrived as 2 mm, and a plain 5 in an inch parameter as 5 mm. A formula with a unit or function SolidCraft doesn't know is written as its value.
- Give each sketch a name of its own. SolidCraft stopped the whole design when two sketches had the same name.
- Keep the finished shape of a part with a closed inner void. It was refused.
- Hide hidden assembly placements in the SolidCraft browser after the build when the target supports occurrence paths; retain body-level hiding for older targets.
- An assembly part whose export carries only information notes is now placed instead of being refused; the notes appear in the export message.
- Install by double-clicking `Install.bat` in the extracted Windows zip. Reinstalling replaces the earlier add-in and says so.
- Keep readable profile, extent, direction, and across-bend values on refused sheet-metal cuts, and bend selections and stationary face points on refused refolds.
- Compile the add-in again: two names in the code for refused features clashed, and the C# compiler stops at that.
- Keep the bends and the stationary face point of a refused unfold, as for a refold. Both now record where each bend is, its angle, and its inner radius, so a bend can be found without its name. See docs/source-values.md.
- Say which regions of its sketch a refused sheet-metal cut uses, and which way a refused cut or contour flange goes in the model. A sketch with several regions left the cut region to a guess. See docs/source-values.md.
- Keep the mirror plane, the compute type, and the mirrored features of a refused mirror in the export, such as the mirror of a sheet-metal flange. The mirror is still refused. See docs/inventor-mirrors.md.
- Read consumed Inventor Unfold bends while the part is unfolded, match them to the part’s existing bends, and restore history even when reading fails. See docs/sheet-unfold.md.
- Name the components, features, and bodies of an exported assembly after their parts: `block`, not `__inv_component_1`.
- Hide a hidden part by the features that made it when its body has no name SolidCraft knows, such as a revolved part. It was shown before. A copy placed after a hidden one no longer gets hidden too. The export message names each hidden copy that SolidCraft still shows.
- Use the newest SolidCraft found on the computer instead of the first one on `PATH`, and say which version built the design. A version older than 0.61 is refused with the version to install.
- Read a standalone contour flange on Inventor 2016, where it stopped with an error. Refuse an attached one, and missing contour inputs, by name.
- Let go of Inventor's objects as soon as a part is read. Inventor 2016 could crash when a part with a contour flange was closed afterward.
- Keep independent plain source values on refused edge flanges, contour flanges, lofts, sheet-metal cuts, and refolds without changing replay support.
- Say which bend relief and corner relief a refused flange has when Inventor only says "default": the export adds the sheet-metal style's own shape and sizes next to it. See docs/source-values.md.
- Name an empty unfold or refold bend list once and refuse it.
- List the section and rail sketches of a refused loft, and the sketch of a refused contour flange or sheet-metal cut, so its values have something to refer to. SolidCraft then shows those sketches too.
- Say on which side of its profile a contour flange puts its thickness. The side is measured from the faces of replayed and refused flanges alike. A refused one also keeps its width extent, the width at each attachment edge, and the relief that applies. See docs/source-values.md.
- Keep the sketch, profiles, thickness, side, and bend settings of a refused sheet-metal face that joins an existing sheet. The edge it bends from is named as unread. See docs/source-values.md.
- **Export to SolidCraft** saves a `.sc` design under the name you choose when SolidCraft is installed. The script and model files go beside it, and no file is ever replaced. When SolidCraft is installed but does not start, as before Windows 10, the message says so instead of reporting a mismatch. It also exports an open assembly; before, the button took only parts.
- `validate` compares every body of an assembly where it stands. It compared the assembly's total with the single bodies, so it called every correct assembly a mismatch. It also says when a model lists no bodies to compare (`"compared": false`).

### Formats
- Record the center of mass for Inventor parts with one solid body. Parts with several bodies still leave it out, because Inventor only states it for the whole part.
- Build sheet-metal edge flanges in SolidCraft 0.65, which refuses a rule on them. A flange's bend relief sizes and miter gap now go on its sheet's rule, where SolidCraft applies them; before, it ignored them. A flange whose sizes or thickness contradict its sheet is refused by name, and a different K-factor stays on the flange. See docs/inventor-flange-corners.md.
- Use the Fusion exporter's neutral internal names `__base_<a>_<b>` and `__split_<a>_<b>`; scripts with the old names still work.
- Correct the height and return length of verified Inventor single hems on upright flanges; refuse other attachment configurations. See docs/inventor-hems.md.
- Keep Inventor single hem placement refused with an explicit unsupported-option diagnostic and record synthetic placement checks. See docs/inventor-hems.md.
- Refuse Inventor single hems by name until their placement is verified: they matched Inventor's volume but not where the hem sits.
- Write Inventor's `kBendPositionOutsideBaseFace` flanges as SolidCraft `inside` with the height and height datum unchanged, which puts the flange where Inventor built it instead of one thickness outside; every other bend position, and angles above 90 degrees, are not supported yet. See docs/inventor-bend-positions.md.
- Preserve Inventor rational sketch splines of degrees 1 through 9 with exact poles, knots, and weights; retain named refusals for unsupported forms. See docs/inventor-sketch-nurbs.md.
- Measure Inventor partial flange widths from bend cylinders and export equal setbacks; retain named refusals for unproven spans and unequal-setback direction. See docs/inventor-flange-setbacks.md.
- Read Inventor unfold and refold bend selections by index before history rollback. Retain exact whole-sheet coverage checks and named refusals. See docs/sheet-unfold.md.
- Replay Inventor hole and fillet mirrors using normalized feature types and refuse sources that were not exported successfully. See docs/inventor-mirrors.md.
- Name both section edge counts in unsupported Inventor lofts and suggest splitting the section with fewer edges. See docs/inventor-loft-mapping.md.
- Name numeric Inventor hem options in refusals and document why the SolidCraft 0.62 hem and flange schemas do not establish exact rolled, teardrop, or double hem mappings. See docs/inventor-hems.md.
- Refuse unverified Inventor meeting-flange corner reliefs and name standalone corner seam kinds. See docs/inventor-corner-reliefs.md.
- Export Inventor sketch ellipses, elliptical arcs, and splines as exact curves, including profiles they bound; unsupported forms get a named refusal. See docs/inventor-sketch-nurbs.md.
- Name the missing sheet-metal cut semantics in Inventor refusals. See docs/inventor-sheet-cut.md.
- Unify the shared Fusion and Inventor visibility fixtures and retain nested occurrence hiding and hidden body geometry.
- Guard selected-face splits before reading result topology and cover retained multi-region extrude selections. See docs/inventor-multiregion-and-split.md.

- Keep hidden Inventor solid bodies and occurrences in exported geometry. The build runner hides placements using returned occurrence IDs when SolidCraft supports paths. Older targets use body-level fallback. Named Info notes describe visibility it cannot reproduce. See docs/visibility.md.

- Refuse Inventor double, teardrop, and rolled hems with the feature name and source hem type rather than approximating their section. See docs/hem-kinds.md.


- Validate complete bend selections for Inventor unfold and refold and name the missing selection capability in partial-selection refusals. Explain Tangent assembly contact refusals. See docs/sheet-unfold.md and docs/assembly-relation-capabilities.md.

- Export standalone Inventor distance contour flanges with open sketch paths, direction, bend radius, and sheet relief rules. See docs/inventor-contour-flange.md.

### Command line and install

- The installer stops when Inventor is open, and puts the earlier add-in back when an install fails.
- The installer stops on Inventor versions outside 2016 to 2024 and says why, and picks the newest supported version when several are installed.
- The installer runs on Windows PowerShell 4.0 and installs nothing when a step fails. The export button writes the file name you chose.
- Ship source releases with a Windows installer that compiles against the local Inventor interop, a batch exporter, and checksums.

### Docs

- Record synthetic hole, fillet, and edge flange mirror command fixtures and the downstream replay prerequisite. See docs/inventor-mirrors.md.
- Document Inventor corner refusals and the required volume variant measurements in docs/inventor-corner-reliefs.md.
- Record the source-data requirements for exact flange corner mapping in docs/inventor-flange-corners.md.

- Document source release installation for Inventor 2016 or newer in README.md. See docs/install.md.

### Assemblies
- Export Inventor flexible instances with resolved child placements and named losses for omitted internal relations. See docs/inventor-flexible-subassemblies.md.
- Refuse conflicting Inventor slider and cylindrical origin axes before as-built emission; preserve coaxial axes and limit channels. See docs/inventor-slider-cylindrical.md.

- Include the Inventor angle solution type in named refusals when no exact angle mate mapping exists. See docs/assembly-angle-constraints.md.


- Read separate slider and cylindrical joint limit switches; keep hidden occurrences at their stored placements and report visibility loss. Retain named Angle and Tangent refusals. See docs/assembly-relation-capabilities.md.

### Formats

- Capture stored iPart member solids using the Inventor body collection API. See docs/inventor-stored-shape.md.
- Refuse Inventor lofts with differing section edge counts rather than assume equivalent automatic mapping. Preserve extractor warnings in emitted reports and flag legacy Inventor loft mass uncertainty. See docs/inventor-loft-mapping.md.
- Export planar-face mirror planes and preserve body mirror join/new-body options; refuse source removal explicitly. See docs/inventor-mirrors.md.
- Disable the former meeting-flange round and tear mappings pending Inventor volume verification.
- Preserve available Inventor corner option values and parameter values in flange refusal diagnostics. See docs/inventor-flange-corners.md.

- Require an established body name for sheet unfold and refold and preserve that name in base sheet commands. See docs/sheet-unfold.md.

- Map Inventor 2016 flange height datums to SolidCraft's by measurement: kHeightDatumInner is SolidCraft's `outer`, and kHeightDatumOuter is `outer` lowered by the sheet thickness times tan(angle/2), which removes a one-thickness error in the flange height; refuse outer datums past 90 degrees and the unmeasured tangent datum by name. See docs/inventor-flange-height.md.

- Read Inventor flange widths through the 2016 per-edge API and recover all-face split inputs before the split; refuse partial widths and unavailable selected-face inputs by name. See docs/inventor-width-and-split.md.
- Export Inventor whole-body unfold and refold features with their stationary face point; refuse partial bend selections by name. See docs/sheet-unfold.md.
- Decode Inventor extrusion target enum names in refusals and accept singleton Faces collections. See docs/inventor-to-entity.md.
- Export Inventor flanges on several independent, well-separated straight edges with shared right-angle parameters; refuse interacting corners and per-edge overrides by name. See docs/inventor-multi-edge-flanges.md.

- Export Inventor lofts whose sections, rails, map points, and operation map exactly even when MergeTangentFaces is off. It only decides whether tangent faces are merged and leaves the solid unchanged, so it is recorded as a warning, not a refusal. Closed lofts, centerline, and area lofts, point, face, and edge sections, and section or rail conditions stay refused by name. See README.md.
- Export full-edge Inventor single hems with their outer length, clear gap, and direction; refuse double, teardrop, rolled, and partial-width hems by name. See docs/inventor-hem.md.

- Clarify the Inventor angle refusal after reviewing SolidCraft 0.61 relation semantics; retain tangent and disconnected new-body refusals. See docs/assembly-relation-capabilities.md.

- Refuse Inventor contour flanges by name without reading their definition, which could leave Inventor unresponsive in a batch.
- Export Inventor mirrors of selected extrude and revolve features as a feature mirror, so only the selected features are replayed across the work plane; holes, fillets, and chamfers mirror the same way; other mirrored feature kinds and non-identical compute types are refused by name. Mirrors of whole bodies are unchanged.
- Read Inventor constant fillet edges, rectangular pattern counts, extrusion termination entities, and affected bodies through typed inputs; preserve negative revolve direction. Ambiguous extrusion targets and body subsets remain refused.
- Export Inventor coils using their placed sketch section, preserving the section plane, axis, and rotation; refuse spiral, taper, and start/end transitions by name.
- Export Inventor work-plane trims as a split and removal when a single retained solid proves the kept side; refuse ambiguous retained sides and unverified joined feature mirrors by name.
- Export Inventor non-planar sweep paths made of exact 3D sketch lines and circular arcs. Preserve curve order and local planes. Refuse fitted splines and loft topology options without an exact command equivalent.

- Export Inventor face splits by work plane or planar sketch as a face split; record cosmetic threads as a named loss instead of refusing the export, keep refusing modeled threads, and reference a coil's profile sketch by its exported id.

- Require complete timeline emission for new Inventor exports, refusing active translation failures with the feature name instead of emitting incomplete geometry.

- Resolve Inventor flange bend relief defaults from the active sheet-metal style and refuse explicit corner relief by name.

### Assemblies

- Map mates inside rigid nested Inventor subassemblies using world geometry and qualified occurrence paths; retain named flexible-subassembly refusals. See docs/nested-assembly-constraints.md.

- Compose parent-relative nested placements and emit leaf occurrences in assembly space; retain named flexible-occurrence refusals.

- Map Inventor assembly joints to shared as-built joints with evaluated origin frames and limits; try referenced document descriptors before occurrence definitions.
- Qualify component geometry and parameter names to preserve repeated sketch references; export assembly range boxes and centers of mass.

### Docs

- A new-body extrude of several profile regions is refused (`MultiRegionNewBody`) only when
  the regions form disconnected groups; touching or nested regions form one lump and export.
- Shell (inside, outside, both sides, any removed faces including none), Thicken/Offset on
  solid faces (join + positive, cut + negative) and Split part by a work plane now export;
  unequal face thicknesses, symmetric/new-body/surface thicken, split trim, and split face
  are refused by name.
- Skeleton: the Inventor 2016 add-in loads and adds **Export to SolidCraft** to the Part
  environment's Tools tab; the `dutchman-export-inventor` module program (`info`,
  `install-addin`, `open-docs`, `emit`, `validate`); the neutral model schema and
  `solidcraft-emit` shared with the Fusion exporter.
- The add-in reads sketches (lines, arcs, circles, points), extrude, revolve, fillet, and
  hole features, user and model parameters, work geometry, and the part's mass properties
  into the neutral model. Other features become `unsupported` rows with a warning.
