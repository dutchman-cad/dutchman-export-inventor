# Installs the exporter from this clone, for the Inventor that the runner uses. Send the job "quit" first: the exporter
# can't be replaced while Inventor is open.
# -Program: a new dutchman-export-inventor.exe, after a change in crates\. Without it, the installed one stays.
param([string]$Program)
. (Join-Path $PSScriptRoot 'common.ps1')
$kept = $null
try {
    $settings = Get-RunnerSettings
    $folder = Split-Path $settings.exporter -Parent
    $inventor = Split-Path (Split-Path $settings.inventor -Parent) -Parent
    $year = Get-InventorYear $inventor
    # After the job "quit", Inventor needs a moment to end.
    for ($i = 0; $i -lt 60 -and (Get-Process -Name Inventor -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Seconds 2 }
    $programName = 'dutchman-export-inventor.exe'
    if (-not $Program) { $Program = Join-Path $folder $programName }
    if (-not (Test-Path -LiteralPath $Program -PathType Leaf)) { throw "There is no file $Program" }
    # The installer replaces the whole folder, and a clone has no program beside it.
    $kept = Join-Path ([IO.Path]::GetTempPath()) ('exporter-program-' + [guid]::NewGuid().ToString('N') + '.exe')
    Copy-Item -LiteralPath $Program -Destination $kept
    $installer = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'scripts\install.ps1'
    # Which PowerShell runs this doesn't matter: the installer ends with exit, so it gets a process of its own.
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $installer -InventorPath $inventor -Version $year
    if ($LASTEXITCODE -ne 0) { throw 'the installer stopped; see its message above' }
    Copy-Item -LiteralPath $kept -Destination (Join-Path $folder $programName) -Force
    Write-Output 'The next export uses this version.'
} catch {
    Write-Host "Not updated: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
} finally {
    if ($kept -and (Test-Path -LiteralPath $kept)) { Remove-Item -LiteralPath $kept -Force -ErrorAction SilentlyContinue }
}
exit 0
