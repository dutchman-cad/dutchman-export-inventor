# Build the add-in on a machine with Inventor 2016 installed (PowerShell 4 and .NET Framework 4 compiler; no SDK needed).
#   powershell -ExecutionPolicy Bypass -File build.ps1 [-Out .\out] [-Test]
param([string]$Out = (Join-Path $PSScriptRoot 'out'), [switch]$Test)
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$interop = 'C:\Program Files\Autodesk\Inventor 2016\Bin\Public Assemblies\Autodesk.Inventor.Interop.dll'
if (-not (Test-Path $csc)) { throw 'csc.exe (.NET Framework 4) not found' }
New-Item -ItemType Directory -Force $Out | Out-Null
$tests = @(Get-ChildItem (Join-Path $PSScriptRoot 'tests') -Filter *.cs | % { $_.FullName })
$core = @(Get-ChildItem (Join-Path $PSScriptRoot 'core') -Filter *.cs | % { $_.FullName })
if ($Test) {
  $exe = Join-Path $Out 'core-tests.exe'
  & $csc /nologo /langversion:5 /target:exe /out:$exe /warn:4 /warnaserror+ /r:Microsoft.CSharp.dll /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll $core (Join-Path $PSScriptRoot 'inventor\StoredBodyTransfer.cs') (Join-Path $PSScriptRoot 'inventor\FlexiblePlacement.cs') (Join-Path $PSScriptRoot 'inventor\CommandIcon.cs') (Join-Path $PSScriptRoot 'inventor\InventorTheme.cs') (Join-Path $PSScriptRoot 'inventor\ReleaseWindow.cs') $tests
  if ($LASTEXITCODE -ne 0) { throw 'tests did not compile' }
  & $exe
  if ($LASTEXITCODE -ne 0) { throw 'unit tests failed' }
  return
}
if (-not (Test-Path $interop)) { throw 'Autodesk.Inventor.Interop.dll for Inventor 2016 not found' }
$stdole = Get-ChildItem 'C:\Windows\assembly' -Recurse -Filter stdole.dll -EA SilentlyContinue | Select -First 1
if (-not $stdole) { $stdole = Get-ChildItem 'C:\Program Files*' -Recurse -Filter stdole.dll -EA SilentlyContinue | Select -First 1 }
$inv = @(Get-ChildItem (Join-Path $PSScriptRoot 'inventor') -Filter *.cs | % { $_.FullName })
$dll = Join-Path $Out 'dutchman-export-inventor.dll'
& $csc /nologo /langversion:5 /target:library /out:$dll /warn:4 "/r:$interop" "/r:$($stdole.FullName)" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.CSharp.dll /r:System.Web.Extensions.dll $core $inv
if ($LASTEXITCODE -ne 0) { throw 'add-in did not compile' }
$exe = Join-Path $Out 'dutchman-export-inventor-batch.exe'
& $csc /nologo /langversion:5 /target:exe /out:$exe /warn:4 "/r:$interop" "/r:$dll" (Join-Path $PSScriptRoot 'batch\Program.cs')
if ($LASTEXITCODE -ne 0) { throw 'batch exe did not compile' }
$addin = (Get-Content (Join-Path $PSScriptRoot 'dutchman-export-inventor.addin.template') -Raw).Replace('@ASSEMBLY@', 'dutchman-export-inventor.dll')
Set-Content -Path (Join-Path $Out 'dutchman-export-inventor.addin') -Value $addin -Encoding UTF8
Write-Output "built $dll"
