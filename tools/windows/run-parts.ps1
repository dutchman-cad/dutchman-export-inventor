param([Parameter(Mandatory=$true)][string]$Tag,
      [Parameter(Mandatory=$true)][string]$IdFile,
      [Parameter(Mandatory=$true)][string]$GuardDir, # folder with inv-guard.ps1 and batch-lib.ps1
      [switch]$CheckState) # also write <id>.state.json: did the export leave the design unchanged (docs/state-check.md)
$ErrorActionPreference = 'Stop'
if ($Tag -notmatch '^[A-Za-z0-9_-]+$') { throw 'invalid tag' }
. (Join-Path $GuardDir 'inv-guard.ps1')
. (Join-Path $GuardDir 'batch-lib.ps1')
$out = "C:\FixtureOut\invexp-$Tag"
$marker = 'C:\FixtureOut\.active-run.json'
$progress = "C:\FixtureOut\run-invexp-$Tag.progress"
$script:GuardLog = "$out\run.log"
$script:AllowedRoots = @() # Never auto-adopt a document merely because of its directory.
$list = "$out\run-docs.txt"
$own = $null
$claimed = $false
function Progress($message) {
  # Readers (a poll, the idle watcher) may hold the file open: write with shared access and
  # retry, and never let a progress write stop the run.
  $line = (Get-Date -Format o) + ' ' + $message
  for ($try = 0; $try -lt 5; $try++) {
    try {
      $stream = [IO.File]::Open($progress, [IO.FileMode]::Create, [IO.FileAccess]::Write, [IO.FileShare]::ReadWrite)
      try { $bytes = [Text.Encoding]::UTF8.GetBytes($line); $stream.Write($bytes, 0, $bytes.Length) } finally { $stream.Dispose() }
      return
    } catch { Start-Sleep -Milliseconds 200 }
  }
}
function Check-Documents {
  $names = Get-DocNamesBounded 30
  if ($null -eq $names -or @(Get-ForeignDocs $names $list).Count -gt 0) {
    # Name what stopped the run: an unreadable document list, or the documents not on the run's own list.
    if ($null -eq $names) { GLog 'document list unreadable: not closed' }
    else { GLog ('foreign documents open: ' + ((@(Get-ForeignDocs $names $list) | ForEach-Object { [IO.Path]::GetFileName([string]$_) }) -join ', ') + ': not closed') }
    Set-Content "$out\foreign-docs.alert" 'foreign documents open: not closed'
    throw 'foreign or unreadable documents'
  }
}
function Finish-Batch {
  if ($own) {
    if (-not (Restore-InvOptions $own.App)) { throw 'option restore failed' }
    Check-Documents
    if (-not (Close-OwnInventor $own.App $out $list)) { throw 'guard refused close' }
    if (Get-OwnPid $out) {
      $names = Get-DocNamesBounded 30
      if ($null -eq $names) { throw 'cannot verify documents before stop' }
      if (-not (Stop-OwnInventor $own.App $out $list $names)) { throw 'guard refused stop' }
    }
  }
}
try {
  if (@(Get-RunningInventor).Count -or (Test-Path $marker)) { throw 'active instance or marker' }
  # CreateNew makes the marker claim exclusive, including simultaneous starts.
  $f = [IO.File]::Open($marker, [IO.FileMode]::CreateNew)
  $claimed = $true
  $bytes = [Text.Encoding]::UTF8.GetBytes((@{tag="invexp-$Tag";progress=$progress} | ConvertTo-Json))
  $f.Write($bytes,0,$bytes.Length); $f.Close()
  $ids = @(Get-Content $IdFile | Where-Object { $_ })
  foreach ($name in $ids) {
    if ($name -notmatch '^[A-Za-z0-9_-]+\.(ipt|iam)$') { throw 'invalid recipe' }
  }
  # Parts and assemblies both go through the batch exporter; an assembly's
  # referenced parts must sit beside it in $out.
  $parts = @($ids | Where-Object { $_ -match '\.(ipt|iam)$' })
  $batches = Split-IntoBatches $parts 10
  foreach ($batch in $batches) {
    $gate = Wait-FreeMemory 1200 10 60 $null $null { param($free,$waited) Progress "memory free-mb=$free waited=$waited" }
    if (-not $gate.ok) { throw 'stalled on/after recipe [memory low]' }
    if (@(Get-RunningInventor).Count) { throw 'instance still running' }
    Set-Content $list ''
    $own = Start-OwnInventor $null $out
    if (-not $own) { throw 'cannot start own instance' }
    Save-InvOptions $own.App
    foreach ($name in $batch) {
      Check-Documents
      $id = [IO.Path]::GetFileNameWithoutExtension($name)
      Add-Content $list "$out\$name"
      Progress "recipe=[$id] running"
      $batchArgs = "`"$out\$name`" `"$out\$id`""
      if ($CheckState) { $batchArgs += ' --check-state' }
      $p = Start-Process "$out\dutchman-export-inventor-batch.exe" -ArgumentList $batchArgs -PassThru -WindowStyle Hidden -RedirectStandardOutput "$out\$id.log" -RedirectStandardError "$out\$id.stderr"
      $null = $p.Handle # PowerShell 4: without the cached handle ExitCode stays empty
      $limit = 300; if ($name -match '\.iam$') { $limit = 600 }
      $deadline = (Get-Date).AddSeconds($limit)
      while (-not $p.WaitForExit(1000) -and (Get-Date) -lt $deadline) { Progress "recipe=[$id] running" }
      $code = 124
      if (-not $p.HasExited) { $p.Kill(); $p.WaitForExit() } else { $p.WaitForExit(); $p.Refresh(); $code = $p.ExitCode }
      $tail = @(Get-Content "$out\$id.stderr" -Tail 20) -join "`n"
      Add-Content "$out\$id.log" $tail
      # Parts an assembly loaded by reference are this run's own documents too.
      Get-Content "$out\$id.log" | Where-Object { $_ -like 'refdoc *' } | ForEach-Object { Add-Content $list $_.Substring(7) }
      @{exit_code=$code;stderr_tail=$tail} | ConvertTo-Json | Set-Content "$out\$id.status.json"
      Check-Documents
      Progress "recipe=[$id] exit=$code"
    }
    Finish-Batch
    $own = $null
    Start-Sleep 20
  }
  Progress 'finished'
} catch {
  GLog $_.Exception.Message
  Progress ('finished stopped ' + $_.Exception.Message)
  throw
} finally {
  try { Finish-Batch } finally {
    if ($claimed) { Remove-Item $marker -Force }
    Unregister-ScheduledTask -TaskName "InvExport-$Tag" -Confirm:$false -EA SilentlyContinue
  }
}
