# Capture the source installer's result for the setup wizard; never open a console or Inventor.
param([Parameter(Mandatory)][string]$Record, [Parameter(Mandatory)][string]$Log, [string]$InventorPath, [string]$PreviousRecord)
$ErrorActionPreference = 'Stop'
$arguments = @('-NoProfile', '-NonInteractive', '-ExecutionPolicy', 'Bypass', '-File',
    (Join-Path $PSScriptRoot '..\install.ps1'), '-Record', $Record)
if ($PreviousRecord) { $arguments += @('-PreviousRecord', $PreviousRecord) }
if ($InventorPath) { $arguments += @('-InventorPath', $InventorPath) }
& powershell.exe @arguments *> $Log
exit $LASTEXITCODE
