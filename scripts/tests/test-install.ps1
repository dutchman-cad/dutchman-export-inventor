# Windows integration check using only synthetic C# sources, never Autodesk files.
$ErrorActionPreference = 'Stop'
$fixture = Join-Path $env:RUNNER_TEMP ('installer test ' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $fixture | Out-Null
$originalAppData = $env:APPDATA
try {
    $env:APPDATA = Join-Path $fixture 'appdata'
    $root = Join-Path $fixture 'release'
    $inventor = Join-Path $fixture 'Inventor 2022'
    $assemblies = Join-Path $inventor 'Bin\Public Assemblies'
    foreach ($dir in @('addin\core', 'addin\inventor', 'addin\batch')) {
        New-Item -ItemType Directory -Force (Join-Path $root $dir) | Out-Null
    }
    New-Item -ItemType Directory -Force $assemblies | Out-Null
    Copy-Item (Join-Path $PSScriptRoot '..\install.ps1') (Join-Path $root 'install.ps1')
    Copy-Item (Join-Path $PSScriptRoot '..\install-layout.json') (Join-Path $root 'install-layout.json')
    'public class SyntheticInterop {}' | Set-Content (Join-Path $fixture 'interop.cs')
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
    & $csc /nologo /target:library "/out:$assemblies\Autodesk.Inventor.Interop.dll" (Join-Path $fixture 'interop.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Synthetic interop compilation failed' }
    'public class SyntheticCore {}' | Set-Content (Join-Path $root 'addin\core\Core.cs')
    'public class SyntheticAddin {}' | Set-Content (Join-Path $root 'addin\inventor\Addin.cs')
    'class Program { static void Main() {} }' | Set-Content (Join-Path $root 'addin\batch\Program.cs')
    '<Addin><Assembly>placeholder</Assembly></Addin>' | Set-Content (Join-Path $root 'addin\dutchman-export-inventor.addin.template')
    'synthetic module' | Set-Content (Join-Path $root 'dutchman-export-inventor.exe')
    $dest = Join-Path $env:APPDATA 'Autodesk\Inventor 2022\Addins'
    $said = & powershell -ExecutionPolicy Bypass -File "$root\install.ps1" -InventorPath $inventor 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0 -or $said -notmatch 'Installed add-in and batch exporter' -or $said -match 'Replaced the earlier') {
        throw "First install failed: $said"
    }
    $settings = Join-Path $env:APPDATA 'Dutchman\export-inventor-new-version.json'
    $log = Join-Path $env:APPDATA 'Dutchman\export-inventor.log'
    New-Item -ItemType Directory -Force (Split-Path $settings -Parent) | Out-Null
    '{"enabled":false}' | Set-Content $settings
    'earlier export log' | Set-Content $log
    'user export' | Set-Content (Join-Path $dest 'keep.sc')
    'updated module' | Set-Content (Join-Path $root 'dutchman-export-inventor.exe')
    $said = & powershell -ExecutionPolicy Bypass -File "$root\install.ps1" -InventorPath $inventor 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0 -or $said -notmatch 'Replaced the earlier add-in' -or $said -match 'Installed add-in') {
        throw "Replacement failed: $said"
    }
    if ((Get-Content (Join-Path $dest 'keep.sc') -Raw).Trim() -ne 'user export') { throw 'Replacement changed an export' }
    if ((Get-Content (Join-Path $dest 'dutchman-export-inventor.exe') -Raw).Trim() -ne 'updated module') { throw 'Module was not replaced' }
    foreach ($file in @('dutchman-export-inventor.dll', 'dutchman-export-inventor-batch.exe', 'dutchman-export-inventor.addin')) {
        if (-not (Test-Path (Join-Path $dest $file))) { throw "Missing installed file: $file" }
    }
    if ((Get-Content $settings -Raw).Trim() -ne '{"enabled":false}') { throw 'Replacement changed the new-version preference' }
    if ((Get-Content $log -Raw).Trim() -ne 'earlier export log') { throw 'Replacement changed the export log' }
    # A failed compiler must leave every earlier file and manifest byte-for-byte intact.
    $before = @{}
    Get-ChildItem $dest -File | ForEach-Object { $before[$_.Name] = (Get-FileHash $_.FullName).Hash }
    'this is not C#;' | Set-Content (Join-Path $root 'addin\inventor\Addin.cs')
    $said = & powershell -ExecutionPolicy Bypass -File "$root\install.ps1" -InventorPath $inventor 2>&1 | Out-String
    if ($LASTEXITCODE -eq 0 -or $said -notmatch 'Add-in compilation failed') { throw "Expected a clean compiler failure: $said" }
    foreach ($name in $before.Keys) {
        if ((Get-FileHash (Join-Path $dest $name)).Hash -ne $before[$name]) { throw "Failed install changed $name" }
    }
    'public class SyntheticAddin {}' | Set-Content (Join-Path $root 'addin\inventor\Addin.cs')
    # A locked batch program fails after earlier files were backed up; rollback must restore them.
    $locked = [IO.File]::Open((Join-Path $dest 'dutchman-export-inventor-batch.exe'), 'Open', 'Read', 'None')
    try {
        $said = & powershell -ExecutionPolicy Bypass -File "$root\install.ps1" -InventorPath $inventor 2>&1 | Out-String
        if ($LASTEXITCODE -eq 0) { throw 'Install unexpectedly replaced a locked file.' }
    } finally { $locked.Dispose() }
    foreach ($name in $before.Keys) {
        if ((Get-FileHash (Join-Path $dest $name)).Hash -ne $before[$name]) { throw "Rollback changed $name" }
    }
    $global:LASTEXITCODE = 0
    Write-Output 'First install, replacement, compilation refusal, and rollback passed.'
} finally {
    $env:APPDATA = $originalAppData
    Remove-Item $fixture -Recurse -Force
}
