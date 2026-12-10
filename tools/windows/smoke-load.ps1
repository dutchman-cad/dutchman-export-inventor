# Smoke run on the Windows test machine: install the add-in, start OUR OWN Inventor 2016, check the add-in loaded and the ribbon panel exists,
# take a window screenshot, then quit our Inventor and remove the add-in files again.
# Run it as an interactive scheduled task (see tools/windows-smoke.sh); it follows the CAD-box guard rules in inv-guard.ps1:
# refuses when any Inventor is already running, writes the active-run marker, never closes a document it did not open.
# -Work: the exporter folder on this machine; -GuardDir: folder with inv-guard.ps1; -GuardBase: folder the guard keeps its pid files in.
param([string]$Tag = 'invexp-A',
      [Parameter(Mandatory=$true)][string]$Work,
      [Parameter(Mandatory=$true)][string]$GuardDir,
      [Parameter(Mandatory=$true)][string]$GuardBase,
      [string]$Src = '')
if (-not $Src) { $Src = Join-Path $Work 'src\addin\out' }
$base = $GuardBase
$work = $Work
$log = Join-Path $work "run-$Tag.log"
$marker = 'C:\FixtureOut\.active-run.json'
. (Join-Path $GuardDir 'inv-guard.ps1')
$script:GuardLog = $log
function Log($m) { Add-Content -Path $log -Value ("{0} {1}" -f (Get-Date -Format o), $m) }
Set-Content $log ("{0} start" -f (Get-Date -Format o))
if (@(Get-RunningInventor).Count -gt 0) { Log 'Inventor already running (not ours): not started'; return }
if (Test-Path $marker) { Log 'an active-run marker exists: not started'; return }
New-Item -ItemType Directory -Force C:\FixtureOut | Out-Null
$outDir = "C:\FixtureOut\$Tag"
New-Item -ItemType Directory -Force $outDir | Out-Null
$prog = Join-Path $work "run-$Tag.progress"
(@{ name = $Tag; tag = $Tag; started = (Get-Date -Format o); progress = $prog; log = $log } | ConvertTo-Json) | Set-Content $marker
Set-Content $prog ("{0} starting" -f (Get-Date -Format s))
$addins = Join-Path $env:APPDATA 'Autodesk\Inventor 2016\Addins'
$installed = @()
$inv = $null
try {
  foreach ($f in 'dutchman-export-inventor.dll', 'dutchman-export-inventor.addin', 'dutchman-export-inventor-batch.exe') {
    $to = Join-Path $addins $f
    if (Test-Path $to) { Log "refusing to overwrite existing $f"; return }
  }
  foreach ($f in 'dutchman-export-inventor.dll', 'dutchman-export-inventor.addin', 'dutchman-export-inventor-batch.exe') {
    $to = Join-Path $addins $f
    if ($f -like '*.addin') {
      $t = [IO.File]::ReadAllText((Join-Path $Src $f)).Replace('>dutchman-export-inventor.dll<', ">$($addins)\dutchman-export-inventor.dll<")
      [IO.File]::WriteAllText($to, $t, (New-Object Text.UTF8Encoding($false)))
    } else { Copy-Item (Join-Path $Src $f) $to }
    $installed += $to
  }
  Log ("installed: " + ($installed -join ', '))
  $own = Start-OwnInventor $null $base
  $own = @($own | ? { $_ -is [hashtable] }) | Select -First 1   # the guard also prints booleans into the pipeline
  if ($own -eq $null -or $own.App -eq $null) { Log 'Inventor did not start'; return }
  $inv = $own.App
  Log ("Inventor ready, version " + $inv.SoftwareVersion.DisplayVersion)
  # window size 1280x800 and normal state, when the app lets us
  Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public class MV { [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int hh, bool r); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c); }'
  try { [void][MV]::ShowWindow([IntPtr]$inv.MainFrameHWND, 1); [void][MV]::MoveWindow([IntPtr]$inv.MainFrameHWND, 0, 0, 1280, 720, $true) } catch { Log "size: $($_.Exception.Message)" }
  Start-Sleep 5
  # is our add-in there and active?
  $found = $false
  for ($i = 1; $i -le $inv.ApplicationAddIns.Count; $i++) {
    $a = $inv.ApplicationAddIns.Item($i)
    if ($a.ClassIdString -eq '{0668F17C-C1B6-43A8-B6D3-57515F86B50C}') { $found = $true; Log ("add-in found: " + $a.DisplayName + " activated=" + $a.Activated + " loadbehavior=" + $a.LoadBehavior) ; if (-not $a.Activated) { try { $a.Activate(); Log ("after Activate: " + $a.Activated) } catch { Log ("Activate failed: " + $_.Exception.Message) } } }
  }
  if (-not $found) { Log 'add-in NOT listed by Inventor' }
  # a new part of our own, saved under our run folder so the guard knows it is ours
  $tpl = $inv.FileManager.GetTemplateFile(12290)
  $doc = $inv.Documents.Add(12290, $tpl, $true)
  $saveAs = Join-Path $outDir 'smoke.ipt'
  $doc.SaveAs($saveAs, $false)
  Log "part created: $saveAs"
  Update-OwnDocs (Get-OpenDocNames $inv) $null
  try {
    $tab = $inv.UserInterfaceManager.Ribbons.Item('Part').RibbonTabs.Item('id_TabTools')
    $tab.Active = $true
    $panel = $tab.RibbonPanels.Item('dutchman.export.panel')
    Log ("ribbon panel present: " + $panel.DisplayName + " controls=" + $panel.CommandControls.Count + " visible=" + $panel.Visible)
  } catch { Log ("ribbon check failed: " + $_.Exception.Message) }
  Start-Sleep 3
  # screenshot of Inventor's main window
  Add-Type -AssemblyName System.Drawing
  Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public class W32 { [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); }'
  try {
    $h = [IntPtr]$inv.MainFrameHWND
    [void][W32]::SetForegroundWindow($h)
    Start-Sleep 2
    $r = New-Object W32+RECT
    [void][W32]::GetWindowRect($h, [ref]$r)
    $w = $r.R - $r.L; $hh = $r.B - $r.T
    Log "window rect: $($r.L),$($r.T) ${w}x${hh}"
    $bmp = New-Object Drawing.Bitmap $w, $hh
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, (New-Object Drawing.Size $w, $hh))
    $png = Join-Path $work "shot-$Tag.png"
    $bmp.Save($png, [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Log "screenshot: $png"
  } catch { Log ("screenshot failed: " + $_.Exception.Message) }
  Set-Content $prog ("{0} done" -f (Get-Date -Format s))
} finally {
  if ($inv -ne $null) {
    $ok = Close-OwnInventor $inv $base $null $null
    Log ("Inventor closed: $ok")
  }
  if (@(Get-RunningInventor).Count -eq 0) {
    foreach ($f in $installed) { Remove-Item $f -Force -EA SilentlyContinue }
    Log ("add-in files removed: " + ($installed -join ', '))
    Remove-Item $marker -Force -EA SilentlyContinue
  } else { Log 'Inventor still running: add-in files and marker kept' }
  Log 'end'
}
