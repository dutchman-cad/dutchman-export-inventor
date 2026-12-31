# Install on Windows

Download `dutchman-export-inventor-<version>-windows-setup.exe` from Releases and open it.
Read the license, close Inventor, and continue. Setup offers **Retry** and **Cancel** while Inventor is open,
with Cancel selected. Close Inventor yourself, then choose Retry. Setup never
ends Inventor. Start Inventor, then choose **Tools > Dutchman > Export to SolidCraft**.
If asked on first launch, allow the add-in in Inventor's Add-In Manager.

Setup installs for the current user without administrator rights. Inventor 2016 to 2024 and
Windows PowerShell 4.0 or newer are required. Setup compiles against your installed Inventor
interop and includes no Autodesk files. Inventor 2025 and newer are not supported yet.

Run the new setup to update. Both the add-in and its `.addin` manifest are replaced. Settings,
logs, and exports are kept. The shared `scripts/install-layout.json` defines the installation
locations for setup, the source installer, and the Rust `install-addin` command:

- Add-in DLL, `.addin` manifest, batch program, and Rust program: `%APPDATA%\Autodesk\Inventor <year>\Addins`.
- Setup icon, installation record, and uninstaller: `%LOCALAPPDATA%\DutchmanExportInventorInstaller`.
- Export log: `%APPDATA%\Dutchman\export-inventor.log`.
- The switch for new versions, the last question, and its answer: `%APPDATA%\Dutchman\export-inventor-new-version.json`.

An earlier source installation in `Addins\DutchmanExport` is migrated. Only the named add-in
files are replaced; other add-ins and files, including exports saved there, stay in place.
The Rust command defaults to Inventor 2016; the source installer and setup choose the newest
supported installed version.

## Source zip and version selection

The zip remains available. Extract it, close Inventor, and double-click **Install.bat**.
The window stays open with the result. PowerShell fallback:

```powershell
powershell -ExecutionPolicy Bypass -File install.ps1
```

To choose an installation in the source zip, pass
`-InventorPath "C:\Program Files\Autodesk\Inventor 2022" -Version 2022`.
With setup, use `/INVENTORPATH="C:\Program Files\Autodesk\Inventor 2022"`.
A failed compilation leaves an earlier add-in in place and reports the reason.

## Remove

Close Inventor and remove **Dutchman Export for Inventor** through **Settings > Apps > Installed apps**.
Removal deletes the named add-in files, setup support files, the export log, and the
switch for new versions. It leaves exports and other add-ins. It also offers Retry or Cancel if Inventor is running.

Close Inventor before removing a zip-only installation. Remove only the four
`dutchman-export-inventor` files listed above from the printed Addins folder. If present, remove
those same files from its older `DutchmanExport` subfolder. Keep any exports saved there.

## About, new versions, and icons

On the **Tools** tab, **About Dutchman Export...** sits beside **Export to
SolidCraft**. It shows the version, Apache-2.0 license, credits, and the remembered
new-version switch. When enabled, the add-in asks GitHub for the newest release at
most once a day using one request bearing the add-in's fixed name; GitHub receives
the connection's IP address but no design data, file, user, or computer names. The switch starts on; clear it
to stop the question. If a preference cannot be saved, About says so. The switch
then applies until Inventor closes.

The question runs only on an interactive export or when About opens, in the
background with a three-second time limit. Connection failures stay silent.
A newer version appears in About and the export result with **Open release page**.
Release installs offer releases; preview installs can also offer previews.
If Dutchman installed the add-in, update it there. Otherwise, download the Windows
setup from that page and run it.
Batch and automation exports show no new windows and make no release request.

The export and About buttons have light and dark icons at 16 and 32 pixels.
Inventor releases that expose their active UI theme update the icons within two
seconds of a change. If a release does not expose theme changes, restart Inventor
after changing the theme; releases without a UI theme API use light icons.
