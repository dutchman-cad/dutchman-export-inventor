# Starts the runner, and comes back when it lives. Inventor is started by the first job that needs it.
param([int]$Seconds = 30)
. (Join-Path $PSScriptRoot 'common.ps1')
try {
    $base = (Get-RunnerSettings).base
    if ((Get-Runner).Count -eq 0) {
        Start-Process -FilePath (Join-Path $runnerFolder "$runnerName.exe") -WorkingDirectory $runnerFolder
    }
    $end = (Get-Date).AddSeconds($Seconds)
    do {
        Start-Sleep -Seconds 1
        $beat = Read-Json (Join-Path $base 'heartbeat.json')
        # A heartbeat of an earlier run that was cut off has the process of that run.
        $lives = $beat -and @(Get-Runner | Where-Object { $_.Id -eq $beat.runner_pid }).Count -gt 0
    } while (-not $lives -and (Get-Date) -lt $end)
    if (-not $lives) { throw "It doesn't write heartbeat.json. Look at runner.log in $base" }
    Write-Output "The runner is on, in $base"
} catch {
    Write-Host "Start failed: $($_.Exception.Message)" -ForegroundColor Red
    exit 1
}
exit 0
