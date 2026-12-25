# Shared by the scripts beside it. Works in Windows PowerShell 5.1 and in PowerShell 7. ASCII only: PowerShell 5.1 reads
# a file without a byte-order mark in the computer's own code page.
$ErrorActionPreference = 'Stop'
# The same years as scripts\install.ps1: Inventor 2025 and newer run add-ins on .NET 8, and the exporter isn't built for that.
$firstVersion = 2016
$lastVersion = 2024
$runnerFolder = Join-Path $env:LOCALAPPDATA 'Dutchman\inventor-runner'
$runnerName = 'dutchman-inventor-runner'
$batchName = 'dutchman-export-inventor-batch.exe'

function Get-ExporterFolder([int]$Year) { Join-Path $env:APPDATA "Autodesk\Inventor $Year\Addins\DutchmanExport" }

# The years that have the exporter, the newest first.
function Get-ExporterYears {
    @($lastVersion..$firstVersion | Where-Object { Test-Path -LiteralPath (Join-Path (Get-ExporterFolder $_) $batchName) })
}

function Get-InventorYear([string]$Path) {
    $exe = Join-Path $Path 'Bin\Inventor.exe'
    if (Test-Path -LiteralPath $exe) {
        # Inventor 2016 is version 20.
        $major = (Get-Item -LiteralPath $exe).VersionInfo.FileMajorPart
        if ($major -ge 20) { return 1996 + $major }
    }
    if ($Path -match 'Inventor (20\d\d)') { return [int]$Matches[1] }
    return 0
}

function Find-Inventor([int]$Year) {
    $candidates = @(Join-Path $env:ProgramFiles "Autodesk\Inventor $Year")
    $registry = 'HKLM:\SOFTWARE\Autodesk\Inventor'
    if (Test-Path $registry) {
        foreach ($key in Get-ChildItem $registry -Recurse -ErrorAction SilentlyContinue) {
            $props = Get-ItemProperty $key.PSPath -ErrorAction SilentlyContinue
            foreach ($name in 'InstallLocation', 'InstallDir', 'InventorLocation') {
                if ($props -and $props.PSObject.Properties[$name] -and $props.$name) { $candidates += [string]$props.$name }
            }
        }
    }
    $candidates | Where-Object { (Test-Path -LiteralPath (Join-Path $_ 'Bin\Inventor.exe')) -and (Get-InventorYear $_) -eq $Year } |
        Select-Object -First 1
}

# The file that names Inventor's constants. Its major version is Inventor's own, so one of another year is never taken.
function Find-Interop([string]$InventorPath, [int]$Year) {
    $beside = Join-Path $InventorPath 'Bin\Public Assemblies\Autodesk.Inventor.Interop.dll'
    if (Test-Path -LiteralPath $beside) { return $beside }
    $major = $Year - 1996
    Get-ChildItem (Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\Autodesk.Inventor.Interop') -Recurse -Filter Autodesk.Inventor.Interop.dll -ErrorAction SilentlyContinue |
        Where-Object { $_.Directory.Name -match "_$major\." } | Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}

function Find-Compiler {
    foreach ($bits in 'Framework64', 'Framework') {
        $csc = Join-Path $env:WINDIR "Microsoft.NET\$bits\v4.0.30319\csc.exe"
        if (Test-Path -LiteralPath $csc) { return $csc }
    }
    throw 'The Windows .NET Framework 4 C# compiler was not found.'
}

function Get-Runner { @(Get-Process -Name $runnerName -ErrorAction SilentlyContinue) }

function Read-Json([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    # The runner replaces its files in one step, and a read can fall right into it.
    for ($try = 0; $try -lt 5; $try++) {
        try { return [IO.File]::ReadAllText($Path) | ConvertFrom-Json } catch { Start-Sleep -Milliseconds 200 }
    }
    return $null
}

function Get-RunnerSettings {
    $found = Read-Json (Join-Path $runnerFolder 'settings.json')
    if (-not $found) { throw 'The runner is not installed: run install.ps1 first.' }
    return $found
}

# Ends the runner between two jobs. Never ends Inventor.
function Stop-Runner([int]$Seconds = 60) {
    if ((Get-Runner).Count -eq 0) { return }
    $base = (Get-RunnerSettings).base
    [IO.File]::WriteAllText((Join-Path $base 'stop'), '')
    $end = (Get-Date).AddSeconds($Seconds)
    while ((Get-Runner).Count -gt 0) {
        if ((Get-Date) -gt $end) {
            $beat = Read-Json (Join-Path $base 'heartbeat.json')
            if ($beat -and $beat.job) { throw "The runner is still at the job $($beat.job). It ends after that job; then run this again." }
            throw 'The runner does not end. Look at runner.log in the base folder.'
        }
        Start-Sleep -Seconds 1
    }
}
