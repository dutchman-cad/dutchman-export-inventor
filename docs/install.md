# Source release installation

Close Inventor, extract the Windows release zip, and double-click **Install.bat**.
The window stays open with the result. Run it again to replace an earlier preview;
the installer says "Replaced the earlier add-in" instead of "Installed".

Fallback: open PowerShell in the extracted folder and run
`powershell -ExecutionPolicy Bypass -File install.ps1`.
Your Inventor (2016 to 2024) supplies the interop; Windows supplies the C# 5 compiler.
No Autodesk files are redistributed. Close Inventor before installing or removing the folder printed by the installer.
