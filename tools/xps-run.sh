#!/bin/bash
set -euo pipefail
dry=0; resume=0
if [[ ${1:-} == --dry ]]; then dry=1; shift; fi
# --resume: continue an upload that stopped part-way (the folder exists but no part has been exported yet).
if [[ ${1:-} == --resume ]]; then resume=1; shift; fi
[[ $# == 3 ]] || { echo 'usage: xps-run.sh [--dry] <tag> <id-list> <input-dir>'; exit 2; }
tag=$1
[[ $tag =~ ^[A-Za-z0-9_-]+$ ]] || exit 2
root=$(cd "$(dirname "$0")/.." && pwd)
manifest="$root/.lane/ids-$tag.txt"
# Validate the entire set before uploading anything. No paths or ambiguous ids.
python3 - "$2" "$3" "$manifest" "$dry" <<'PY'
import pathlib, re, sys
src, folder, dest, dry = sys.argv[1:]
ids=[]
for line in pathlib.Path(src).read_text().splitlines():
    for token in re.split(r'[\s,]+', line.split('#')[0].strip()):
        if not token: continue
        if not re.fullmatch(r'[A-Za-z0-9_-]+(?:\.(?:ipt|iam))?', token, re.I):
            raise SystemExit('invalid recipe id')
        p=pathlib.Path(folder)/token
        if not p.suffix:
            p=p.with_suffix('.ipt') if p.with_suffix('.ipt').is_file() else p.with_suffix('.iam')
        if not p.is_file(): raise SystemExit('missing input: '+token)
        if p.name not in ids: ids.append(p.name)
if not ids: raise SystemExit('empty fixture set')
if dry == '1': print('Would upload: '+', '.join(ids))
else: pathlib.Path(dest).write_text('\n'.join(ids)+'\n')
PY
base="C:\\FixtureOut\\invexp-$tag"
deploy='C:\Users\Ray\FixtureBuilder\dutchman-inv'
wr=~/builds/fixtures-lead/winbox/wr.sh
# win-put over WinRM times out now and then on this box: try each file up to four times.
put() { local t; for t in 1 2 3 4 5 6 7 8; do win-put --box xps --to "$base" "$1" >/dev/null 2>&1 && return 0; sleep 5; done; echo "upload failed: $(basename "$1")"; exit 4; }
if ((dry)); then
  echo "Would refuse active Inventor/marker or existing output; copy built batch dependencies from $deploy\\src\\addin\\out; upload parts; start hidden interactive task InvExport-$tag."
  exit
fi
if ((resume)); then
  chk=$("$wr" "\$i=@(Get-Process Inventor -EA SilentlyContinue).Count; \$m=Test-Path C:\\FixtureOut\\.active-run.json; \$o=@(Get-ChildItem '$base' -Filter *.model.json -EA SilentlyContinue).Count; \$d=Test-Path '$base'; \"inventor=\$i marker=\$m outputs=\$o dir=\$d\"")
  [[ $chk == *'inventor=0 marker=False outputs=0 dir=True'* ]] || { echo "REFUSED for --resume: $chk"; exit 3; }
  have=$("$wr" "Get-ChildItem '$base' -File | ForEach-Object { \$_.Name + ' ' + \$_.Length }" | tr -d '\r')
else
  chk=$("$wr" "\$i=@(Get-Process Inventor -EA SilentlyContinue).Count; \$m=(Test-Path C:\\FixtureOut\\.active-run.json) -or (Test-Path '$base'); \"inventor=\$i marker=\$m\"")
  [[ $chk == *'inventor=0 marker=False'* ]] || { echo 'REFUSED: active instance, marker or existing output'; exit 3; }
  "$wr" "New-Item -ItemType Directory '$base' | Out-Null; Copy-Item '$deploy\\src\\addin\\out\\*.exe' '$base'; Copy-Item '$deploy\\src\\addin\\out\\*.dll' '$base'"
  have=''
fi
put "$root/tools/xps/run-parts.ps1"
cp "$manifest" "$root/.lane/ids.txt"
put "$root/.lane/ids.txt"
while IFS= read -r name; do
  [[ ${name,,} == *.iam ]] && continue
  grep -qxF "$name $(stat -c%s "$3/$name")" <<< "$have" && continue
  put "$3/$name"
done < "$manifest"
"$wr" "\$a=New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File $base\\run-parts.ps1 -Tag $tag -IdFile $base\\ids.txt'; \$p=New-ScheduledTaskPrincipal -UserId \$env:USERNAME -LogonType Interactive -RunLevel Limited; Register-ScheduledTask -TaskName InvExport-$tag -Action \$a -Principal \$p | Out-Null; Start-ScheduledTask InvExport-$tag"
echo "Watch: win-run xps 'Get-Content C:\\FixtureOut\\run-invexp-$tag.progress'"
