#!/bin/bash
# xps-push.sh: send addin/ to the XPS (via win-put) and unpack it to C:\Users\Ray\FixtureBuilder\dutchman-inv\src.
# Needs ~/.local/bin/win-put and ~/builds/fixtures-lead/winbox/wr.sh (the retrying win-run wrapper).
set -euo pipefail
cd "$(dirname "$0")/.."
tmp=$(mktemp -d)
python3 -I - "$tmp/addin-src.zip" <<'PY'
import sys, zipfile, os
with zipfile.ZipFile(sys.argv[1], "w", zipfile.ZIP_DEFLATED) as z:
    for root, _d, files in os.walk("addin"):
        for f in files:
            p = os.path.join(root, f)
            if "/out/" in p or "/obj/" in p or "/bin/" in p: continue
            z.write(p, p)
PY
BOX_DIR='C:\Users\Ray\FixtureBuilder\dutchman-inv'
win-put --box xps --to "$BOX_DIR" "$tmp/addin-src.zip"
~/builds/fixtures-lead/winbox/wr.sh '
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root="C:\Users\Ray\FixtureBuilder\dutchman-inv\src"
if (Test-Path $root) { Remove-Item $root -Recurse -Force }
New-Item -ItemType Directory -Force $root | Out-Null
$z=[IO.Compression.ZipFile]::OpenRead("C:\Users\Ray\FixtureBuilder\dutchman-inv\addin-src.zip")
foreach($e in $z.Entries){ if($e.Name -eq ""){continue}; $t=Join-Path $root ($e.FullName -replace "/","\"); New-Item -ItemType Directory -Force (Split-Path $t) | Out-Null; [IO.Compression.ZipFileExtensions]::ExtractToFile($e,$t,$true) }
$z.Dispose()
"unpacked " + @(Get-ChildItem $root -Recurse -File).Count + " files"'
rm -rf "$tmp"
