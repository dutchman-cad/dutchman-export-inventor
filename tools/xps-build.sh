#!/bin/bash
# xps-build.sh [-Test]: push addin/ to the XPS and build it there with the box's own csc.exe. Prints compiler errors only.
set -euo pipefail
cd "$(dirname "$0")/.."
./tools/xps-push.sh >/dev/null
~/builds/fixtures-lead/winbox/wr.sh 'cd C:\Users\Ray\FixtureBuilder\dutchman-inv\src\addin; $o = (powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 '"$*"' 2>&1 | Out-String); ($o -split "`n" | ? { $_ -match "error|warning|passed|FAIL|built|Location" -and $_ -notmatch "Location of symbol" } | Select -First 60) -join "`n"'
