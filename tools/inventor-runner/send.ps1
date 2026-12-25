# Sends one job and waits for its answer.
#   powershell -NoProfile -ExecutionPolicy Bypass -File send.ps1 -JobFile C:\inventor-round-1\my-job.json
# The job comes from a file, because quotes in a command line get lost on the way to -File.
# -Name:    the name of the job, new for each; without it, the name of the file and the time.
# -Minutes: how long this waits. The job itself goes on, and -Name NAME -WaitOnly waits again.
param([string]$JobFile, [string]$Name, [int]$Minutes = 5, [switch]$WaitOnly)
. (Join-Path $PSScriptRoot 'common.ps1')
try {
    $base = (Get-RunnerSettings).base
    if ($WaitOnly) { if (-not $Name) { throw 'Give the -Name of the job.' } }
    else {
        if (-not $JobFile -or -not (Test-Path -LiteralPath $JobFile -PathType Leaf)) { throw "There is no file $JobFile" }
        $text = [IO.File]::ReadAllText($JobFile)
        $null = $text | ConvertFrom-Json
        if (-not $Name) { $Name = [IO.Path]::GetFileNameWithoutExtension($JobFile) + '-' + (Get-Date -Format 'yyyyMMdd-HHmmss') }
        if ($Name -notmatch '^[A-Za-z0-9_-][A-Za-z0-9._-]{0,79}$') { throw 'A name has only letters, digits, -, _, and .' }
        foreach ($folder in 'jobs', 'running', 'results') {
            if (Test-Path -LiteralPath (Join-Path $base "$folder\$Name.json")) { throw "There was a job $Name already: give this one another name." }
        }
        if ((Get-Runner).Count -eq 0) { throw 'The runner is not on: run start.ps1 first.' }
        # Under another ending first, so that the runner never sees half a job
        [IO.File]::WriteAllText((Join-Path $base "jobs\$Name.tmp"), $text)
        Move-Item -LiteralPath (Join-Path $base "jobs\$Name.tmp") -Destination (Join-Path $base "jobs\$Name.json")
    }
    $end = (Get-Date).AddMinutes($Minutes)
    while ($true) {
        $answer = Read-Json (Join-Path $base "results\$Name.json")
        if ($answer -and $answer.state -ne 'running') { break }
        $beat = Read-Json (Join-Path $base 'heartbeat.json')
        if ($beat -and $beat.ask) { throw "Ask the person: $($beat.ask)" }
        if ((Get-Runner).Count -eq 0) { throw 'The runner has ended: run start.ps1, and an export goes on by itself.' }
        if ((Get-Date) -gt $end) { Write-Output "No answer yet. Wait again with: -Name $Name -WaitOnly"; exit 2 }
        Start-Sleep -Seconds 2
    }
    Write-Output ($answer | ConvertTo-Json -Depth 8)
    if ($answer.state -ne 'done') { exit 1 }
} catch {
    Write-Host "Not done: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
exit 0
