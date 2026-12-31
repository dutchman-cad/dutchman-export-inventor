# Windows PowerShell 4.0 or newer; compile against the user's installed Inventor interop.
# Builds into a temporary folder and moves into place only when everything succeeded.
param([string]$InventorPath, [string]$Version, [string]$Record, [string]$PreviousRecord)
$ErrorActionPreference = 'Stop'
# Inventor 2025 and newer run add-ins on .NET 8; this add-in is built for .NET Framework.
$layout = Get-Content (Join-Path $PSScriptRoot 'install-layout.json') -Raw | ConvertFrom-Json
$firstVersion = $layout.firstVersion
$lastVersion = $layout.lastVersion
function Get-InventorVersion([string]$Path) {
    if ($Path -match 'Inventor (20\d\d)') { return [int]$Matches[1] }
    $exe = Join-Path $Path 'Bin\Inventor.exe'
    if (Test-Path $exe) { return 1996 + (Get-Item $exe).VersionInfo.FileMajorPart }
    return 0
}
$stage = $null
$backup = $null
$installed = @()
$saved = @()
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
if (-not (Test-Path $csc)) { throw 'The Windows .NET Framework 4 C# compiler was not found.' }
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
    # Prefer the newest supported version when several are installed.
    $InventorPath = $found | Where-Object { $v = Get-InventorVersion $_; $v -ge $firstVersion -and $v -le $lastVersion } | Select-Object -First 1
    if (-not $InventorPath) { $InventorPath = $found | Select-Object -First 1 }
}
if (-not $InventorPath -or -not (Test-Path $InventorPath)) { throw "Inventor not found. Install Inventor $firstVersion to $lastVersion, or pass -InventorPath to its installation folder." }
if (-not $Version) { $Version = [string](Get-InventorVersion $InventorPath) }
if ($Version -notmatch '^20\d\d$') { throw "Cannot tell which Inventor version is in $InventorPath. Pass its release year, for example -Version 2022." }
if ([int]$Version -lt $firstVersion -or [int]$Version -gt $lastVersion) { throw "Inventor $Version isn't supported yet. This preview works with Inventor $firstVersion to $lastVersion. If you also have one of those, pass -InventorPath with its installation folder." }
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
$dest = Join-Path $env:APPDATA ($layout.addins.Replace('{version}', $Version).Replace('/', '\'))
$stage = Join-Path ([System.IO.Path]::GetTempPath()) ("DutchmanExport-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $stage | Out-Null
$refs = @("/r:$interop", "/r:$stdole", '/r:System.dll', '/r:System.Core.dll', '/r:System.Xml.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:Microsoft.CSharp.dll', '/r:System.Web.Extensions.dll')
$sources = @(Get-ChildItem (Join-Path $root 'addin\core\*.cs'), (Join-Path $root 'addin\inventor\*.cs') | ForEach-Object { $_.FullName })
$dll = Join-Path $stage 'dutchman-export-inventor.dll'
& $csc /nologo /langversion:5 /target:library "/out:$dll" $refs $sources
if ($LASTEXITCODE -ne 0) { throw 'Add-in compilation failed; see the compiler output above.' }
$batch = Join-Path $stage 'dutchman-export-inventor-batch.exe'
& $csc /nologo /langversion:5 /target:exe "/out:$batch" $refs "/r:$dll" (Join-Path $root 'addin\batch\Program.cs')
if ($LASTEXITCODE -ne 0) { throw 'Batch exporter compilation failed; see the compiler output above.' }
$manifest = [xml](Get-Content (Join-Path $root 'addin\dutchman-export-inventor.addin.template') -Raw)
# The manifest names the final location; PowerShell 4 needs a plain string for an XmlNode value.
$manifest.Addin.Assembly = [string](Join-Path $dest 'dutchman-export-inventor.dll')
$manifest.Save([string](Join-Path $stage 'dutchman-export-inventor.addin'))
Copy-Item (Join-Path $root 'dutchman-export-inventor.exe') $stage -Force
# Commit only our named files: Addins may hold other add-ins and user exports.
# Check again after compilation, before touching an earlier installation.
if (Get-Process -Name Inventor -ErrorAction SilentlyContinue) { throw 'Inventor is running. Close it, then run this again.' }
New-Item -ItemType Directory -Force $dest | Out-Null
$backup = Join-Path ([System.IO.Path]::GetTempPath()) ('DutchmanExport-backup-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $backup | Out-Null
$previous = @($layout.files) + @($layout.files | ForEach-Object { Join-Path $layout.legacyFolder $_ })
$locations = @($dest)
if ($PreviousRecord -and (Test-Path $PreviousRecord)) {
    $recordText = Get-Content $PreviousRecord -Raw
    $match = [regex]::Match($recordText, '(?m)^Addins=([^\r\n]+)')
    if ($match.Success) {
        $oldAddins = $match.Groups[1].Value
        $allowed = @($firstVersion..$lastVersion | ForEach-Object {
            Join-Path $env:APPDATA ($layout.addins.Replace('{version}', [string]$_).Replace('/', '\'))
        })
        if (($allowed -contains $oldAddins) -and ($oldAddins -ne $dest)) { $locations += $oldAddins }
    }
}
foreach ($location in $locations) {
    foreach ($name in $previous) {
        $path = Join-Path $location $name
        if (Test-Path $path) {
            if (Test-Path $path -PathType Container) { throw "An add-in file path is a folder: $path. Move it aside, then try again." }
            $aside = Join-Path $backup ([string]$saved.Count)
            Move-Item $path $aside
            $saved += @{ Path = $path; Backup = $aside }
            $replaced = $true
        }
    }
}
foreach ($name in $layout.files) {
    Move-Item (Join-Path $stage $name) (Join-Path $dest $name)
    $installed += $name
}
if ($Record) {
    # Inno Setup saves this location for removal, including a nondefault Inventor year.
    "[Payload]`r`nAddins=$dest" | Set-Content $Record -Encoding Unicode
}
Remove-Item $stage -Recurse -Force
$stage = $null
Remove-Item $backup -Recurse -Force -ErrorAction SilentlyContinue
$backup = $null
$legacy = Join-Path $dest $layout.legacyFolder
if ((Test-Path $legacy) -and -not (Get-ChildItem $legacy -Force)) { Remove-Item $legacy -Force -ErrorAction SilentlyContinue }
if ($replaced) { Write-Output "Replaced the earlier add-in and batch exporter in $dest" }
else { Write-Output "Installed add-in and batch exporter to $dest" }
Write-Output "To uninstall: close Inventor and remove only these files from ${dest}:"
$layout.files | ForEach-Object { Write-Output "  $_" }
exit 0
} catch {
    $problem = $_.Exception.Message
    if ($backup -and (Test-Path $backup)) {
        foreach ($name in $installed) { Remove-Item (Join-Path $dest $name) -Force -ErrorAction SilentlyContinue }
        try {
            foreach ($file in $saved) { Move-Item $file.Backup $file.Path }
            Remove-Item $backup -Recurse -Force
        } catch { $problem += " Your earlier add-in files are in $backup; restore them to $dest." }
    }
    if ($stage -and (Test-Path $stage)) { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }
    Write-Host "Install failed: $problem" -ForegroundColor Red
    Write-Host 'No new add-in was installed.'
    exit 1
}
