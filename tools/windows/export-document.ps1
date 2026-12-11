# Shared batch entry point for parts and assemblies; never filter .iam out.
param([Parameter(Mandatory=$true)][string]$InputDocument,
      [Parameter(Mandatory=$true)][string]$OutBase,
      [string]$Batch = (Join-Path $PSScriptRoot '..\..\addin\out\dutchman-export-inventor-batch.exe'))
$ErrorActionPreference = 'Stop'
$extension = [IO.Path]::GetExtension($InputDocument).ToLowerInvariant()
if ($extension -notin @('.ipt', '.iam')) { throw "Unsupported document extension: $extension" }
& $Batch $InputDocument $OutBase --emit
if ($LASTEXITCODE -ne 0) { throw "Batch export failed: $LASTEXITCODE ($InputDocument)" }
