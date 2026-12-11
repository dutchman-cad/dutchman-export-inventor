param([string]$Out = 'C:\Users\Ray\FixtureBuilder\dutchman-inv\desktop.png')
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
$b = [Windows.Forms.Screen]::PrimaryScreen.Bounds
$bmp = New-Object Drawing.Bitmap $b.Width, $b.Height
$g = [Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($b.Location, [Drawing.Point]::Empty, $b.Size)
$bmp.Save($Out, [Drawing.Imaging.ImageFormat]::Png)
Set-Content ($Out + '.txt') ("{0} {1}x{2}; windows: " -f (Get-Date -Format o), $b.Width, $b.Height)
Get-Process | ? { $_.MainWindowTitle } | % { Add-Content ($Out + '.txt') ("{0} [{1}] {2}" -f $_.Id, $_.ProcessName, $_.MainWindowTitle) }
