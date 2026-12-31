# Windows setup

Releases include a source zip and an Inno Setup 6 executable. Both downloads are listed in
`SHA256SUMS`. Setup installs for the current user, requires no administrator rights, and
registers Dutchman Export for Inventor in Installed apps with an icon, publisher, version,
and size. The wizard includes a welcome page, the repository license, opaque Dutchman
pictures that remain readable in light and dark appearances, and the button location.

Setup uses `scripts/install.ps1` to compile the C# add-in and batch program against the user's
installed Inventor interop before replacing any files. It ships source and the Rust executable,
with no Autodesk assemblies. Inventor 2016 to 2024 are supported. A missing compiler, interop,
or supported Inventor installation stops setup with an explanation. Setup does not start Inventor.

`scripts/install-layout.json` defines the per-user Addins location, supported years, owned file
names, legacy subfolder, and log location. The Rust command embeds it, PowerShell reads it, and
`scripts/installers/windows.ps1` generates the Inno removal entries from it. Only named files
are removed. Unknown files and exports survive updates, migration, and removal. Settings and
logs survive updates; removal deletes the export log and the switch for new versions, and keeps exports.

Setup keeps its icon, removal record, and uninstaller under
`%LOCALAPPDATA%\DutchmanExportInventorInstaller`. The record identifies the Inventor year actually
installed. When an update targets another supported Inventor year, the earlier registered
payload is removed from that year, with its other files left in place. The uninstaller validates that location against supported per-user paths before
removing files. A missing or invalid record asks for reinstallation. Close Inventor before
installing or removing; Retry checks again, Cancel is selected by default, and silent runs
stop while Inventor is open. Neither operation ends Inventor.

The source zip and setup share the same source installer. An update replaces flat installations
from the Rust command and migrates the older source installer's `DutchmanExport` subfolder.
Both the DLL and manifest are replaced, and the manifest points at the installed DLL.

Artwork comes from the Fusion exporter's original Dutchman drawings and contains no Autodesk
marks. See [artwork sources](../assets/installers/README.md). Release packaging requires every
SVG source, BMP size, and ICO. There is no fallback to generic installer pictures.

The setup and add-in make no network requests during installation or removal. The add-in's
programmatic and batch export behavior is unchanged.
