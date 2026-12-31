# Exercise the same setup engine with synthetic C# sources: no Inventor or Autodesk assemblies.
param([Parameter(Mandatory)][string]$Installer,
      [Parameter(Mandatory)][string]$Payload,
      [Parameter(Mandatory)][string]$Artwork,
      [Parameter(Mandatory)][string]$Version,
      [Parameter(Mandatory)][string]$Work)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $Work | Out-Null
$Work = (Resolve-Path $Work).Path
$layout = Get-Content "$PSScriptRoot/../install-layout.json" -Raw | ConvertFrom-Json
$addins = Join-Path $env:APPDATA ($layout.addins.Replace('{version}', $layout.defaultVersion).Replace('/', '\'))
$support = Join-Path $env:LOCALAPPDATA $layout.supportFolder
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DutchmanExportInventor_is1'
if ((Test-Path $support) -or (Test-Path $key)) { throw 'Use a clean runner profile for setup checks.' }
foreach ($name in $layout.files) {
    if (Test-Path (Join-Path $addins $name)) { throw "Runner already contains $name" }
}
function Run-Setup([string]$Program, [string[]]$Extra, [bool]$Succeeds = $true) {
    $arguments = @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-') + $Extra
    $process = Start-Process $Program -ArgumentList $arguments -Wait -PassThru
    if (($process.ExitCode -eq 0) -ne $Succeeds) { throw "Unexpected exit $($process.ExitCode): $Program" }
}
# The shipping setup must refuse a missing Inventor without leaving files or an apps entry.
Run-Setup (Resolve-Path $Installer).Path @("/INVENTORPATH=`"$Work/missing Inventor 2016`"", "/LOG=`"$Work/missing.log`"") $false
if ((Test-Path $support) -or (Test-Path $key)) { throw 'Refused setup left installation state.' }
foreach ($name in $layout.files) {
    if (Test-Path (Join-Path $addins $name)) { throw 'Refused setup wrote an add-in file.' }
}
# Missing artwork must fail packaging rather than silently using a compiler default.
$picture = Join-Path $Artwork 'wizard.bmp'
$aside = Join-Path $Work 'wizard.bmp'
Move-Item $picture $aside
try {
    $refused = $false
    try { & "$PSScriptRoot/../installers/windows.ps1" -Version $Version -Payload $Payload -Artwork $Artwork -Output "$Work/missing-picture" }
    catch {
        if ($_.Exception.Message -notmatch 'Missing installer picture: wizard.bmp') { throw }
        $refused = $true
    }
    if (-not $refused) { throw 'Packaging accepted a missing picture.' }
} finally { Move-Item $aside $picture }
# Build a fixture setup with precisely the shipping setup and install scripts, replacing only C# inputs.
$fixture = Join-Path $Work 'payload'
New-Item -ItemType Directory -Force $fixture | Out-Null
Copy-Item "$Payload/*" $fixture -Recurse
Remove-Item "$fixture/addin" -Recurse -Force
foreach ($dir in @('core', 'inventor', 'batch')) { New-Item -ItemType Directory -Force "$fixture/addin/$dir" | Out-Null }
'public class SyntheticCore {}' | Set-Content "$fixture/addin/core/Core.cs"
'public class SyntheticAddin {}' | Set-Content "$fixture/addin/inventor/Addin.cs"
'class Program { static void Main() {} }' | Set-Content "$fixture/addin/batch/Program.cs"
Copy-Item "$Payload/addin/dutchman-export-inventor.addin.template" "$fixture/addin"
$inventor = Join-Path $Work ('Inventor ' + $layout.defaultVersion)
$assemblies = Join-Path $inventor 'Bin\Public Assemblies'
New-Item -ItemType Directory -Force $assemblies | Out-Null
'public class SyntheticInterop {}' | Set-Content "$Work/interop.cs"
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
# The .NET Framework compiler loses folders in a path that mixes both kinds of slash.
& $csc /nologo /target:library "/out:$(Join-Path $assemblies 'Autodesk.Inventor.Interop.dll')" (Join-Path $Work 'interop.cs')
if ($LASTEXITCODE -ne 0) { throw 'Synthetic interop compilation failed.' }
& "$PSScriptRoot/../installers/windows.ps1" -Version $Version -Payload $fixture -Artwork $Artwork -Output "$Work/setup"
$setup = (Get-Item "$Work/setup/*-setup.exe").FullName
$flags = @("/INVENTORPATH=`"$inventor`"")
New-Item -ItemType Directory -Force $addins | Out-Null
$state = Join-Path $env:APPDATA $layout.stateFolder
New-Item -ItemType Directory -Force $state | Out-Null
'keep on update' | Set-Content (Join-Path $state 'export-inventor.log')
'{"enabled":false}' | Set-Content (Join-Path $state 'export-inventor-new-version.json')
'keep settings' | Set-Content (Join-Path $state 'settings.json')
'keep export' | Set-Content (Join-Path $addins 'keep.sc')
'other add-in' | Set-Content (Join-Path $addins 'other.addin')
function Assert-Installed {
    foreach ($name in $layout.files) {
        if (-not (Test-Path (Join-Path $addins $name))) { throw "Missing installed file: $name" }
    }
    $manifest = [xml](Get-Content (Join-Path $addins 'dutchman-export-inventor.addin') -Raw)
    if ($manifest.Addin.Assembly -ne (Join-Path $addins 'dutchman-export-inventor.dll')) { throw 'Wrong manifest Assembly.' }
    $module = 'dutchman-export-inventor.exe'
    if ((Get-FileHash (Join-Path $addins $module)).Hash -ne (Get-FileHash (Join-Path $Payload $module)).Hash) { throw 'Wrong module executable.' }
    $entry = Get-ItemProperty $key
    $bytes = ($layout.files | ForEach-Object { (Get-Item (Join-Path $addins $_)).Length } | Measure-Object -Sum).Sum
    if ($entry.DisplayVersion -ne $Version -or $entry.Publisher -ne 'Dutchman contributors' -or
        $entry.DisplayName -notmatch 'Inventor' -or $entry.EstimatedSize * 1024 -lt $bytes -or
        -not (Test-Path ($entry.DisplayIcon.Trim('"')))) { throw 'Incomplete Installed apps metadata.' }
    if ((Get-Content (Join-Path $state 'export-inventor.log') -Raw).Trim() -ne 'keep on update') { throw 'Upgrade changed the log.' }
    if (-not (Test-Path (Join-Path $state 'settings.json'))) { throw 'Upgrade removed settings.' }
}
function Uninstall {
    Run-Setup "$support/unins000.exe" @("/LOG=`"$Work/uninstall.log`"")
    if ((Test-Path $support) -or (Test-Path $key)) { throw 'Uninstall left support files or registry entry.' }
    foreach ($name in $layout.files) {
        if (Test-Path (Join-Path $addins $name)) { throw "Uninstall left $name" }
    }
    if (Test-Path (Join-Path $state 'export-inventor.log')) { throw 'Uninstall left the log.' }
    if (Test-Path (Join-Path $state 'export-inventor-new-version.json')) { throw 'Uninstall left the new-version switch.' }
    foreach ($path in @((Join-Path $state 'settings.json'), (Join-Path $addins 'keep.sc'), (Join-Path $addins 'other.addin'))) {
        if (-not (Test-Path $path)) { throw "Uninstall removed user data: $path" }
    }
}
Run-Setup $setup ($flags + @("/LOG=`"$Work/fresh.log`""))
Assert-Installed
# A managed update must replace the .addin file, not just the DLL.
'<Addin>stale</Addin>' | Set-Content (Join-Path $addins 'dutchman-export-inventor.addin')
Run-Setup $setup ($flags + @("/LOG=`"$Work/update.log`""))
Assert-Installed
# Neither the setup nor its uninstaller may end a running Inventor, even silently.
$exe = Join-Path $Work 'Inventor.exe'
Copy-Item "$env:WINDIR/System32/ping.exe" $exe
$open = Start-Process $exe -ArgumentList '-t 127.0.0.1' -PassThru -WindowStyle Hidden
try {
    Run-Setup $setup $flags $false
    Run-Setup "$support/unins000.exe" @() $false
    if ($open.HasExited) { throw 'Setup or uninstall ended Inventor.' }
    Assert-Installed
} finally { Stop-Process -Id $open.Id -Force }
# Updating to another supported Inventor year must not orphan the earlier registered payload.
$oldAddins = $addins
$nextYear = [string]([int]$layout.defaultVersion + 1)
$nextInventor = Join-Path $Work ('Inventor ' + $nextYear)
New-Item -ItemType Directory -Force "$nextInventor/Bin/Public Assemblies" | Out-Null
Copy-Item "$assemblies/Autodesk.Inventor.Interop.dll" "$nextInventor/Bin/Public Assemblies"
$addins = Join-Path $env:APPDATA ($layout.addins.Replace('{version}', $nextYear).Replace('/', '\'))
Copy-Item (Join-Path $oldAddins 'keep.sc') (New-Item -ItemType Directory -Force $addins).FullName
Copy-Item (Join-Path $oldAddins 'other.addin') $addins
$flags = @("/INVENTORPATH=`"$nextInventor`"")
Run-Setup $setup ($flags + @("/LOG=`"$Work/year-update.log`""))
Assert-Installed
foreach ($name in $layout.files) {
    if (Test-Path (Join-Path $oldAddins $name)) { throw 'A change of Inventor year orphaned an installed file.' }
}
if (-not (Test-Path (Join-Path $oldAddins 'keep.sc'))) { throw 'A change of Inventor year removed an export.' }
Uninstall
# Both previous unmanaged layouts are replaced; unknown files and exports survive migration.
$legacy = Join-Path $addins $layout.legacyFolder
New-Item -ItemType Directory -Force $legacy | Out-Null
foreach ($name in $layout.files) {
    'old nested payload' | Set-Content (Join-Path $legacy $name)
    'old flat payload' | Set-Content (Join-Path $addins $name)
}
'keep legacy export' | Set-Content (Join-Path $legacy 'keep.sc')
'keep on update' | Set-Content (Join-Path $state 'export-inventor.log')
Run-Setup $setup ($flags + @("/LOG=`"$Work/unmanaged.log`""))
Assert-Installed
foreach ($name in $layout.files) {
    if (Test-Path (Join-Path $legacy $name)) { throw 'Old nested payload was not replaced.' }
}
Uninstall
if (-not (Test-Path (Join-Path $legacy 'keep.sc'))) { throw 'Uninstall removed a legacy export.' }
Write-Output 'Setup, managed update, unmanaged migration, running-process refusal, metadata, and removal passed.'
