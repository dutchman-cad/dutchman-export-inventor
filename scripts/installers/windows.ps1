param([Parameter(Mandatory)][string]$Version,
      [Parameter(Mandatory)][string]$Payload,
      [Parameter(Mandatory)][string]$Artwork,
      [Parameter(Mandatory)][string]$Output)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$') { throw 'Expected MAJOR.MINOR.PATCH with an optional prerelease suffix.' }
$compiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $compiler)) { throw 'The runner must provide Inno Setup 6.' }
$Payload = (Resolve-Path $Payload).Path
$Artwork = (Resolve-Path $Artwork).Path
# A missing source or rendered picture is fatal, even when the compiler has default artwork.
foreach ($name in @('icon.svg', 'wizard.svg', 'wizard-small.svg')) {
    if (-not (Test-Path "$PSScriptRoot/../../assets/installers/$name")) { throw "Missing artwork source: $name" }
}
foreach ($name in @('installer.ico', 'wizard.bmp', 'wizard@2x.bmp', 'wizard-small.bmp', 'wizard-small@2x.bmp')) {
    if (-not (Test-Path (Join-Path $Artwork $name))) { throw "Missing installer picture: $name" }
}
foreach ($name in @('install.ps1', 'install-layout.json', 'scripts/installers/bootstrap.ps1', 'addin/dutchman-export-inventor.addin.template', 'dutchman-export-inventor.exe')) {
    if (-not (Test-Path (Join-Path $Payload $name))) { throw "Missing setup payload: $name" }
}
$layout = Get-Content "$PSScriptRoot/../install-layout.json" -Raw | ConvertFrom-Json
$relative = $layout.addins.Replace('/', '\').Replace('{version}', 'YEAR')
# Paths are generated from the same layout used by Rust and the source installer.
$defines = @(
    "#define AddinsRelative `"$relative`"",
    "#define SupportFolder `"$($layout.supportFolder)`"",
    "#define StateFolder `"$($layout.stateFolder)`"",
    "#define FirstVersion $($layout.firstVersion)",
    "#define LastVersion $($layout.lastVersion)"
)
$layoutInclude = Join-Path $Artwork 'layout.iss'
$defines | Set-Content $layoutInclude -Encoding UTF8
$uninstallInclude = Join-Path $Artwork 'uninstall-files.iss'
$delete = @($layout.files | ForEach-Object { "Type: files; Name: `"{code:AddinsDir}\$_`"" })
$delete += @($layout.stateFiles | ForEach-Object { "Type: files; Name: `"{code:StateDir}\$_`"" })
$delete += 'Type: dirifempty; Name: "{code:StateDir}"'
$delete | Set-Content $uninstallInclude -Encoding UTF8
$bytes = (Get-ChildItem $Payload -Recurse -File | Measure-Object -Property Length -Sum).Sum
New-Item -ItemType Directory -Force $Output | Out-Null
$numeric = ($Version -split '-')[0]
& $compiler "/DVersion=$Version" "/DNumericVersion=$numeric" "/DPayload=$Payload" `
    "/DArtwork=$Artwork" "/DOutput=$((Resolve-Path $Output).Path)" `
    "/DLayout=$layoutInclude" "/DUninstallFiles=$uninstallInclude" `
    "/DPayloadSize=$bytes" "/DInstalledKiB=$([int][Math]::Ceiling($bytes / 1024) + 2048)" `
    "$PSScriptRoot/windows.iss"
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
