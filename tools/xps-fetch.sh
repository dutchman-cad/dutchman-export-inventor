#!/bin/bash
# xps-fetch.sh <tag> <local out dir>: zip the run's outputs on the box, pull the zip in chunks, unpack here,
# then remove the run's scheduled task (a task cannot unregister itself while it is still running).
set -euo pipefail
[[ $# == 2 && $1 =~ ^[A-Za-z0-9_-]+$ ]] || { echo 'usage: xps-fetch.sh <tag> <out dir>'; exit 2; }
tag=$1; mkdir -p "$2"
wr=~/builds/fixtures-lead/winbox/wr.sh
base="C:\\FixtureOut\\invexp-$tag"; zip="C:\\FixtureOut\\invexp-$tag-out.zip"; stage="C:\\FixtureOut\\invexp-$tag-out"
"$wr" "if (Test-Path C:\\FixtureOut\\.active-run.json) { 'RUN ACTIVE'; exit }
Remove-Item '$stage','$zip' -Recurse -Force -EA SilentlyContinue; New-Item -ItemType Directory '$stage' | Out-Null
Get-ChildItem '$base' -File | Where-Object { \$_.Name -match '^[A-Za-z0-9_.-]+\$' -and @('.json','.log','.txt','.stderr','.alert') -contains \$_.Extension } | Copy-Item -Destination '$stage'
Add-Type -AssemblyName System.IO.Compression.FileSystem; [IO.Compression.ZipFile]::CreateFromDirectory('$stage','$zip')
Remove-Item '$stage' -Recurse -Force; 'zipped'" | grep -q zipped || { echo 'not fetched: the run is still active or the zip failed'; exit 3; }
size=$("$wr" "(Get-Item '$zip').Length" | tr -d '\r\n ')
[[ $size =~ ^[0-9]+$ ]] || exit 3
tmp=$(mktemp); trap 'rm -f "$tmp"' EXIT
for ((off=0;off<size;off+=1500000)); do
  "$wr" "\$f=[IO.File]::OpenRead('$zip'); try { \$f.Seek($off,0)|Out-Null; \$n=[Math]::Min(1500000,\$f.Length-$off); \$buf=New-Object byte[] \$n; \$read=\$f.Read(\$buf,0,\$n); [Convert]::ToBase64String(\$buf,0,\$read) } finally { \$f.Close() }" | tr -d '\r\n ' | base64 -d >> "$tmp"
done
[[ $(stat -c%s "$tmp") == "$size" ]] || { echo 'size mismatch'; exit 3; }
python3 -I - "$tmp" "$2" <<'PY'
import sys, zipfile, re, os
with zipfile.ZipFile(sys.argv[1]) as z:
    for n in z.namelist():
        if re.fullmatch(r'[A-Za-z0-9_.-]+', n): open(os.path.join(sys.argv[2], n), 'wb').write(z.read(n))
PY
"$wr" "Remove-Item '$zip' -Force; Unregister-ScheduledTask -TaskName 'InvExport-$tag' -Confirm:\$false -EA SilentlyContinue; 'task removed'"
echo "fetched $(ls "$2" | wc -l) files to $2"
