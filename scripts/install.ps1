# Windows PowerShell 4.0 or newer; compile against the user's installed Inventor interop.
# Builds into a temporary folder and moves into place only when everything succeeded.
param([string]$InventorPath, [string]$Version)
$ErrorActionPreference = 'Stop'
# Inventor 2016 to 2024 use .NET Framework; 2025 and 2026 use .NET 8.
$firstVersion = 2016
$firstModern = 2025
$lastVersion = 2026
function Get-InventorVersion([string]$Path) {
    if ($Path -match 'Inventor (20\d\d)') { return [int]$Matches[1] }
    $exe = Join-Path $Path 'Bin\Inventor.exe'
    if (Test-Path $exe) { return 1996 + (Get-Item $exe).VersionInfo.FileMajorPart }
    return 0
}
$stage = $null
$old = $null
$replaced = $false
try {
# An open Inventor holds the old add-in's files, so nothing can be replaced safely.
if (Get-Process -Name Inventor -ErrorAction SilentlyContinue) { throw 'Inventor is running. Close it, then run this again.' }
if ($PSVersionTable.PSVersion.Major -lt 4) { throw "Windows PowerShell 4.0 or newer is required (this is $($PSVersionTable.PSVersion))." }
$root = Split-Path $PSScriptRoot -Parent
# The release also places this script at the zip root.
if (Test-Path (Join-Path $PSScriptRoot 'addin')) { $root = $PSScriptRoot }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }

if (-not $InventorPath) {
    $candidates = @()
    $registry = 'HKLM:\SOFTWARE\Autodesk\Inventor'
    if (Test-Path $registry) {
        foreach ($key in Get-ChildItem $registry -Recurse -ErrorAction SilentlyContinue) {
            $props = Get-ItemProperty $key.PSPath -ErrorAction SilentlyContinue
            foreach ($name in @('InstallLocation', 'InstallDir', 'InventorLocation')) {
                if ($props.$name) { $candidates += [string]$props.$name }
            }
        }
    }
    $candidates += @(Get-ChildItem (Join-Path $env:ProgramFiles 'Autodesk') -Directory -Filter 'Inventor 20*' -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
    $found = @($candidates | Where-Object { Test-Path $_ } | Sort-Object { Get-InventorVersion $_ } -Descending)
    # An uninstalled version can leave its folder behind.
    $installed = @($found | Where-Object { Test-Path (Join-Path $_ 'Bin\Inventor.exe') })
    if ($installed.Count -gt 0) { $found = $installed }
    # Prefer the newest version up to 2024 when several are installed, then the untested 2025 and 2026 builds.
    $InventorPath = $found | Where-Object { $v = Get-InventorVersion $_; $v -ge $firstVersion -and $v -lt $firstModern } | Select-Object -First 1
    if (-not $InventorPath) { $InventorPath = $found | Where-Object { $v = Get-InventorVersion $_; $v -ge $firstModern -and $v -le $lastVersion } | Select-Object -First 1 }
    if (-not $InventorPath) { $InventorPath = $found | Select-Object -First 1 }
}
if (-not $InventorPath -or -not (Test-Path $InventorPath)) { throw "Inventor not found. Install Inventor $firstVersion to $lastVersion, or pass -InventorPath to its installation folder." }
if (-not $Version) { $Version = [string](Get-InventorVersion $InventorPath) }
if ($Version -notmatch '^20\d\d$') { throw "Cannot tell which Inventor version is in $InventorPath. Pass its release year, for example -Version 2022." }
if ([int]$Version -lt $firstVersion -or [int]$Version -gt $lastVersion) { throw "Inventor $Version isn't supported yet. This preview works with Inventor $firstVersion to $lastVersion. If you also have one of those, pass -InventorPath with its installation folder." }
$modern = [int]$Version -ge $firstModern
if ($Version -ne '2016') { Write-Output "Inventor $Version is untested. Inventor 2016 is the tested version." }
if ($modern) {
    $dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $dotnet) { throw '.NET 8 SDK is required. Download: https://dotnet.microsoft.com/download/dotnet/8.0 . Nothing will be installed.' }
    $sdks = & dotnet --list-sdks
    if (-not ($sdks -match '^8\.')) { throw '.NET 8 SDK is required. Download: https://dotnet.microsoft.com/download/dotnet/8.0 . Nothing will be installed.' }
} elseif (-not (Test-Path $csc)) { throw 'The Windows .NET Framework 4 C# compiler was not found.' }
if ($modern) {
    $interop = Join-Path $InventorPath 'Bin\Autodesk.Inventor.Interop.dll'
    if (-not (Test-Path $interop)) { throw 'Inventor interop not found in the selected installation Bin folder.' }
} else {
$interop = Join-Path $InventorPath 'Bin\Public Assemblies\Autodesk.Inventor.Interop.dll'
if (-not (Test-Path $interop)) {
    # The interop's major version is Inventor's own (2016 is 20), so a newer Inventor's file is never used for an older one.
    $major = [int]$Version - 1996
    $interop = Get-ChildItem (Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\Autodesk.Inventor.Interop') -Recurse -Filter Autodesk.Inventor.Interop.dll -ErrorAction SilentlyContinue | Where-Object { $_.Directory.Name -match "_$major\." } | Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}
if (-not $interop -or -not (Test-Path $interop)) { throw "Autodesk.Inventor.Interop.dll for Inventor $Version was not found in its installation folder or in the .NET GAC. Repair the Inventor installation." }
$stdole = @('assembly\GAC_MSIL\stdole', 'assembly\GAC\stdole', 'Microsoft.NET\assembly\GAC_MSIL\stdole') | ForEach-Object {
    Get-ChildItem (Join-Path $env:WINDIR $_) -Recurse -Filter stdole.dll -ErrorAction SilentlyContinue
} | Select-Object -First 1 -ExpandProperty FullName
if (-not $stdole) { throw 'stdole.dll not found in the Windows GAC. Repair the .NET Framework installation.' }
}
$dest = Join-Path $env:APPDATA "Autodesk\Inventor $Version\Addins\DutchmanExport"
$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("DutchmanExport-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $stage | Out-Null
if ($modern) {
    # Keep all intermediate output outside the source/release tree.
    $work = Join-Path $stage 'src'
    New-Item -ItemType Directory $work | Out-Null
    Copy-Item (Join-Path $root 'addin') $work -Recurse
    $project = Join-Path $work 'addin\batch\DutchmanExport.Batch.csproj'
    & dotnet build $project -c Release -f net8.0-windows -r win-x64 "-p:InventorInterop=$interop"
    if ($LASTEXITCODE -ne 0) { throw 'The .NET 8 add-in and batch build failed.' }
    $output = Join-Path $work 'addin\batch\bin\Release\net8.0-windows\win-x64'
    Copy-Item (Join-Path $output '*') $stage -Recurse -Force
    $invOutput = Join-Path $work 'addin\inventor\bin\Release\net8.0-windows\win-x64'
    Copy-Item (Join-Path $invOutput '*') $stage -Recurse -Force
    Remove-Item $work -Recurse -Force
} else {
$refs = @("/r:$interop", "/r:$stdole", '/r:System.dll', '/r:System.Core.dll', '/r:System.Xml.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:Microsoft.CSharp.dll')
$sources = @(Get-ChildItem (Join-Path $root 'addin\core\*.cs'), (Join-Path $root 'addin\inventor\*.cs') | ForEach-Object { $_.FullName })
$dll = Join-Path $stage 'dutchman-export-inventor.dll'
& $csc /nologo /langversion:5 /target:library "/out:$dll" $refs $sources
if ($LASTEXITCODE -ne 0) { throw 'Add-in compilation failed; see the compiler output above.' }
$batch = Join-Path $stage 'dutchman-export-inventor-batch.exe'
& $csc /nologo /langversion:5 /target:exe "/out:$batch" $refs "/r:$dll" (Join-Path $root 'addin\batch\Program.cs')
if ($LASTEXITCODE -ne 0) { throw 'Batch exporter compilation failed; see the compiler output above.' }
}
$template = 'addin\dutchman-export-inventor.addin.template'
if ($modern) { $template = 'addin\dutchman-export-inventor.net8.addin.template' }
$manifest = [xml](Get-Content (Join-Path $root $template) -Raw)
# The manifest names the final location; PowerShell 4 needs a plain string for an XmlNode value.
$assembly = 'dutchman-export-inventor.dll'
$manifest.Addin.Assembly = [string](Join-Path $dest $assembly)
$manifest.Save([string](Join-Path $stage 'dutchman-export-inventor.addin'))
Get-ChildItem (Join-Path $root '*.exe') | Copy-Item -Destination $stage -Force
New-Item -ItemType Directory -Force (Split-Path $dest -Parent) | Out-Null
if (Test-Path $dest) {
    # Keep the old add-in outside the Addins folder, which Inventor scans, until the new one is in place.
    $keep = Join-Path $env:APPDATA 'Dutchman'
    New-Item -ItemType Directory -Force $keep | Out-Null
    $aside = Join-Path $keep ('previous-addin-' + [guid]::NewGuid().ToString('N'))
    Move-Item $dest $aside
    $old = $aside
    $replaced = $true
}
Move-Item $stage $dest
$stage = $null
if ($old) { Remove-Item $old -Recurse -Force -ErrorAction SilentlyContinue }
$old = $null
if ($replaced) { Write-Output "Replaced the earlier add-in and batch exporter in $dest" }
else { Write-Output "Installed add-in and batch exporter to $dest" }
Write-Output "To uninstall: close Inventor and remove $dest (the export log is %APPDATA%\Dutchman\export-inventor.log)"
exit 0
} catch {
    $problem = $_.Exception.Message
    if ($old -and (Test-Path $old)) {
        if (Test-Path $dest) { Remove-Item $dest -Recurse -Force -ErrorAction SilentlyContinue }
        try { Move-Item $old $dest } catch { $problem += " Your earlier add-in is in $old; move it back to $dest." }
    }
    if ($stage -and (Test-Path $stage)) { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "Install failed: $problem" -ForegroundColor Red
    Write-Host 'Nothing was changed.'
    exit 1
}
