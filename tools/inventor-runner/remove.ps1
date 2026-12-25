# Removes the runner. Inventor, the exporter, and the base folder with the exports stay as they are.
. (Join-Path $PSScriptRoot 'common.ps1')
try {
    if (-not (Test-Path -LiteralPath $runnerFolder)) { Write-Output 'The runner is not installed.'; exit 0 }
    $settings = Read-Json (Join-Path $runnerFolder 'settings.json')
    if ((Get-Runner).Count -gt 0) { Stop-Runner }
    Remove-Item -LiteralPath $runnerFolder -Recurse -Force
    Write-Output "Removed the runner from $runnerFolder"
    if ($settings) { Write-Output "The exports and answers are still in $($settings.base)" }
} catch {
    Write-Host "Not removed: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
exit 0
