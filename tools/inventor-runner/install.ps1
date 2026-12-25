# Installs the runner for the person who runs this. Nothing needs administrator rights, and Inventor can stay open.
#   powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1 -Base C:\inventor-round-1 -Source "D:\My Inventor files"
# -Base:    the folder for jobs, answers, and exports. The runner writes only there.
# -Source:  the folder with the designs. It is only read. Leave it out to work only with made-up parts.
# -Version: the Inventor to use, for example 2022, when the exporter is installed for more than one.
# -InventorPath: its folder, when it isn't found by itself.
# -NoStart: the runner may not start Inventor; a person does.
param([Parameter(Mandatory = $true)][string]$Base, [string]$Source, [string]$Version, [string]$InventorPath, [switch]$NoStart)
. (Join-Path $PSScriptRoot 'common.ps1')
$stage = $null
try {
    if ($Version -and $Version -notmatch '^20\d\d$') { throw 'Pass the release year of Inventor, for example -Version 2022.' }
    foreach ($path in @($Base, $Source) | Where-Object { $_ }) {
        if (-not [IO.Path]::IsPathRooted($path)) { throw "Give the full path of this folder: $path" }
    }
    $baseFull = [IO.Path]::GetFullPath($Base).TrimEnd('\')
    $settings = [ordered]@{ base = $baseFull }
    if ($Source) {
        if (-not (Test-Path -LiteralPath $Source -PathType Container)) { throw "There is no folder $Source" }
        $sourceFull = [IO.Path]::GetFullPath($Source).TrimEnd('\')
        $a = "$baseFull\"; $b = "$sourceFull\"
        if ($a.StartsWith($b, 'OrdinalIgnoreCase') -or $b.StartsWith($a, 'OrdinalIgnoreCase')) {
            throw 'The base folder and the folder of the designs have to be two separate folders, so that nothing is ever written beside a design.'
        }
        $settings.source = $sourceFull
    }

    # Which Inventor
    $years = @(Get-ExporterYears)
    if ($Version) { $year = [int]$Version } elseif ($years.Count -gt 0) { $year = $years[0] }
    else { throw "The exporter is not installed for Inventor $firstVersion to $lastVersion. Install it first, then run this again." }
    if ($year -lt $firstVersion -or $year -gt $lastVersion) { throw "Inventor $year isn't supported yet. This works with Inventor $firstVersion to $lastVersion." }
    if ($years -notcontains $year) { throw "The exporter is not installed for Inventor $year. Install it first, then run this again." }
    if (-not $InventorPath) { $InventorPath = Find-Inventor $year }
    if (-not $InventorPath -or -not (Test-Path -LiteralPath (Join-Path $InventorPath 'Bin\Inventor.exe'))) {
        throw "Inventor $year was not found. Pass -InventorPath with its installation folder."
    }
    $found = Get-InventorYear $InventorPath
    if ($found -ne $year) { throw "This is Inventor $found, but the exporter to use is the one for Inventor ${year}: $InventorPath" }
    $interop = Find-Interop $InventorPath $year
    if (-not $interop) { throw "Autodesk.Inventor.Interop.dll for Inventor $year was not found. Repair the Inventor installation." }
    $settings.exporter = Join-Path (Get-ExporterFolder $year) $batchName
    $settings.inventor = Join-Path $InventorPath 'Bin\Inventor.exe'
    $settings.interop = [string]$interop
    $settings.start = -not $NoStart

    # Build in a folder beside, and put it in place only when everything succeeded
    $core = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'addin\core'
    $sources = @(Get-ChildItem (Join-Path $PSScriptRoot 'src\*.cs') | ForEach-Object { $_.FullName })
    $sources += @('Json.cs', 'DesignFiles.cs' | ForEach-Object { Join-Path $core $_ })
    foreach ($file in $sources) { if (-not (Test-Path -LiteralPath $file)) { throw "Missing $file. Run this from a complete copy of the repository." } }
    $stage = Join-Path ([IO.Path]::GetTempPath()) ('inventor-runner-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Force $stage | Out-Null
    $exe = Join-Path $stage "$runnerName.exe"
    & (Find-Compiler) /nologo /langversion:5 /target:winexe /platform:x64 "/out:$exe" /r:System.dll /r:System.Core.dll /r:Microsoft.CSharp.dll $sources
    if ($LASTEXITCODE -ne 0) { throw 'The runner did not compile; see the output above.' }
    [IO.File]::WriteAllText((Join-Path $stage 'settings.json'), ($settings | ConvertTo-Json))

    Stop-Runner
    New-Item -ItemType Directory -Force $baseFull, (Join-Path $baseFull 'jobs'), $runnerFolder | Out-Null
    foreach ($name in "$runnerName.exe", 'settings.json') {
        Copy-Item -LiteralPath (Join-Path $stage $name) -Destination (Join-Path $runnerFolder $name) -Force
    }
    Write-Output "Installed the runner for Inventor $year in $runnerFolder"
    Write-Output "Start it with start.ps1. Jobs go into $(Join-Path $baseFull 'jobs')"
} catch {
    Write-Host "Install failed: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
} finally {
    if ($stage -and (Test-Path -LiteralPath $stage)) { Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue }
}
exit 0
