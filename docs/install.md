# Source release installation

Extract the Windows release zip and run `powershell -ExecutionPolicy Bypass -File install.ps1`.
Inventor 2016 is the tested version. Inventor 2025 and 2026 are untested.
Other releases have not been verified.

The installer discovers an installation or accepts `-InventorPath` and `-Version`.
For 2025 and later it uses that installation's interop in `Bin`.
The legacy path retains `Bin\Public Assemblies`, then the GAC fallback, and the stdole lookup.
No interop assembly is downloaded or included in releases.

For 2025 and later, the .NET 8 SDK must already be installed:
https://dotnet.microsoft.com/download/dotnet/8.0 . If it is missing, installation stops
before creating the staging or destination folder. The SDK builds the Windows x64
add-in and batch application from the same C# 5 sources. Keep the runtime configuration, dependencies, and managed DLL together.
The X manifest is embedded in the modern add-in through ApplicationManifest.
The `.addin` Assembly points to the managed DLL; no registry registration is performed.
This loading arrangement still needs an Inventor 2026 smoke test.

Earlier versions use the Windows .NET Framework 4 C# compiler and the managed DLL.
Close Inventor before installing or removing the per-user version-specific folder
printed by the installer. If prompted, allow the add-in through the Add-In Manager.
See [porting evidence](inventor-2026.md) for the outstanding checks.
