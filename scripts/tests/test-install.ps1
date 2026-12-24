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
    'public class SyntheticInterop {}' | Set-Content (Join-Path $fixture 'interop.cs')
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
    & $csc /nologo /target:library "/out:$assemblies\Autodesk.Inventor.Interop.dll" (Join-Path $fixture 'interop.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Synthetic interop compilation failed' }
    'public class SyntheticCore {}' | Set-Content (Join-Path $root 'addin\core\Core.cs')
    'public class SyntheticAddin {}' | Set-Content (Join-Path $root 'addin\inventor\Addin.cs')
    'class Program { static void Main() {} }' | Set-Content (Join-Path $root 'addin\batch\Program.cs')
    '<Addin><Assembly>placeholder</Assembly></Addin>' | Set-Content (Join-Path $root 'addin\dutchman-export-inventor.addin.template')
    'synthetic module' | Set-Content (Join-Path $root 'module.exe')
    $dest = Join-Path $env:APPDATA 'Autodesk\Inventor 2022\Addins\DutchmanExport'
    $said = & powershell -ExecutionPolicy Bypass -File "$root\install.ps1" -InventorPath $inventor 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0 -or $said -notmatch 'Installed add-in and batch exporter' -or $said -match 'Replaced the earlier') {
        throw "First install failed: $said"
    }
    'old preview file' | Set-Content (Join-Path $dest 'obsolete.txt')
    'updated module' | Set-Content (Join-Path $root 'module.exe')
    $said = & powershell -ExecutionPolicy Bypass -File "$root\install.ps1" -InventorPath $inventor 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0 -or $said -notmatch 'Replaced the earlier add-in' -or $said -match 'Installed add-in') {
        throw "Replacement failed: $said"
    }
    if (Test-Path (Join-Path $dest 'obsolete.txt')) { throw 'Replacement left an obsolete file behind' }
    if ((Get-Content (Join-Path $dest 'module.exe') -Raw).Trim() -ne 'updated module') { throw 'Module was not replaced' }
    foreach ($file in @('dutchman-export-inventor.dll', 'dutchman-export-inventor-batch.exe', 'dutchman-export-inventor.addin')) {
        if (-not (Test-Path (Join-Path $dest $file))) { throw "Missing installed file: $file" }
    }
    # With no path given, 2022 is chosen although the untested 2026 is installed next to it.
    $programs = Join-Path $fixture 'programs'
    New-Item -ItemType Directory -Force (Join-Path $programs 'Autodesk\Inventor 2026') | Out-Null
    Copy-Item $inventor (Join-Path $programs 'Autodesk') -Recurse
    # Windows gives a new process its own ProgramFiles, so it is set inside that process.
    $run = "`$env:ProgramFiles = '$programs'; & '$root\install.ps1'; exit `$LASTEXITCODE"
    $said = & powershell -ExecutionPolicy Bypass -Command $run 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0 -or $said -notmatch 'Replaced the earlier add-in') { throw "Automatic choice failed: $said" }
    if (Test-Path (Join-Path $env:APPDATA 'Autodesk\Inventor 2026')) { throw 'The installer chose Inventor 2026 over Inventor 2022' }
    # A folder without the program is what an uninstalled version left behind. Then 2026 is chosen, and stops for lack of its library.
    New-Item -ItemType Directory -Force (Join-Path $programs 'Autodesk\Inventor 2026\Bin') | Out-Null
    'synthetic program' | Set-Content (Join-Path $programs 'Autodesk\Inventor 2026\Bin\Inventor.exe')
    $said = & powershell -ExecutionPolicy Bypass -Command $run 2>&1 | Out-String
    if ($LASTEXITCODE -eq 0) { throw "The installer went on without Inventor's library: $said" }
    if ($said -notmatch 'Inventor 2026 is untested') { throw "A leftover folder was chosen over an installed Inventor: $said" }
    # That refusal was expected, and its exit code must not become this script's.
    $global:LASTEXITCODE = 0
    Write-Output 'First install, clean replacement, and automatic choice passed.'
} finally {
    $env:APPDATA = $originalAppData
    Remove-Item $fixture -Recurse -Force
}
