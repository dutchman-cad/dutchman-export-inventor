#!/bin/bash
# windows-push.sh: send addin/ to the Windows test machine (via win-put) and unpack it to $INV_DEPLOY_DIR\src.
# Needs win-put and win-run; the machine is described by tools/windows/env.sh.
set -euo pipefail
cd "$(dirname "$0")/.."
. tools/windows/env.sh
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
win-put --box "$INV_BOX" --to "$INV_DEPLOY_DIR" "$tmp/addin-src.zip"
wr '
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root="'"$INV_DEPLOY_DIR"'\src"
if (Test-Path $root) { Remove-Item $root -Recurse -Force }
New-Item -ItemType Directory -Force $root | Out-Null
$z=[IO.Compression.ZipFile]::OpenRead("'"$INV_DEPLOY_DIR"'\addin-src.zip")
foreach($e in $z.Entries){ if($e.Name -eq ""){continue}; $t=Join-Path $root ($e.FullName -replace "/","\"); New-Item -ItemType Directory -Force (Split-Path $t) | Out-Null; [IO.Compression.ZipFileExtensions]::ExtractToFile($e,$t,$true) }
$z.Dispose()
"unpacked " + @(Get-ChildItem $root -Recurse -File).Count + " files"'
rm -rf "$tmp"
