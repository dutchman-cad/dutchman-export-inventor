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
Removal deletes the named add-in files, setup support files, and the export log. It leaves
exports, settings, and other add-ins. It also offers Retry or Cancel if Inventor is running.

Close Inventor before removing a zip-only installation. Remove only the four
`dutchman-export-inventor` files listed above from the printed Addins folder. If present, remove
those same files from its older `DutchmanExport` subfolder. Keep any exports saved there.
