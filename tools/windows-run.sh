#!/bin/bash
# windows-run.sh [--dry] [--resume] [--inputs-from <earlier tag>] [--check-state] <tag> <id-list> <input-dir>: export a set of parts with the batch tool on the Windows
# test machine (described by tools/windows/env.sh). See tools/WINDOWS-RUN.md.
set -euo pipefail
dry=0; resume=0
if [[ ${1:-} == --dry ]]; then dry=1; shift; fi
# --resume: continue an upload that stopped part-way (the folder exists but no part has been exported yet).
if [[ ${1:-} == --resume ]]; then resume=1; shift; fi
# --inputs-from <earlier tag>: copy the parts on the machine from that run's folder (only files whose size matches the local
# input), then upload only what is missing or different. Saves the upload when a new exporter head re-runs the same set.
from=''
if [[ ${1:-} == --inputs-from ]]; then from=${2:-}; shift 2 || true; [[ $from =~ ^[A-Za-z0-9_-]+$ ]] || { echo 'bad --inputs-from tag'; exit 2; }; fi
# --check-state: developer check, off by default. Also writes <id>.state.json per design (docs/state-check.md).
check=''
if [[ ${1:-} == --check-state ]]; then check=' -CheckState'; shift; fi
[[ $# == 3 ]] || { echo 'usage: windows-run.sh [--dry] [--resume] [--inputs-from <earlier tag>] [--check-state] <tag> <id-list> <input-dir>'; exit 2; }
tag=$1
[[ $tag =~ ^[A-Za-z0-9_-]+$ ]] || exit 2
root=$(cd "$(dirname "$0")/.." && pwd)
work=$(mktemp -d); trap 'rm -rf "$work"' EXIT
manifest="$work/ids-$tag.txt"
# Validate the entire set before uploading anything. No paths or ambiguous ids.
python3 -I - "$2" "$3" "$manifest" "$dry" <<'PY'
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
. "$root/tools/windows/env.sh"
deploy=$INV_DEPLOY_DIR
# win-put over WinRM times out now and then: try each archive up to eight times.
put() { local t; for t in 1 2 3 4 5 6 7 8; do win-put --box "$INV_BOX" --to "$base" "$1" >/dev/null 2>&1 && return 0; sleep 5; done; echo "upload failed: $(basename "$1")"; exit 4; }
if ((dry)); then
  echo "Would refuse active Inventor/marker or existing output; copy built batch dependencies from $deploy\\src\\addin\\out; upload parts, ids.txt and run-parts.ps1 in ZIP_DEFLATED archives of at most 200 MB; unpack and verify counts and sizes; start hidden interactive task InvExport-$tag."
  if [[ -n $check ]]; then echo 'Would check that each export leaves its design unchanged (one .state.json per design).'; fi
  exit
fi
if ((resume)); then
  chk=$(wr "\$i=@(Get-Process Inventor -EA SilentlyContinue).Count; \$m=Test-Path C:\\FixtureOut\\.active-run.json; \$o=@(Get-ChildItem '$base' -Filter *.model.json -EA SilentlyContinue).Count; \$d=Test-Path '$base'; \"inventor=\$i marker=\$m outputs=\$o dir=\$d\"")
  [[ $chk == *'inventor=0 marker=False outputs=0 dir=True'* ]] || { echo "REFUSED for --resume: $chk"; exit 3; }
  have=$(wr "Get-ChildItem '$base' -File | ForEach-Object { \$_.Name + ' ' + \$_.Length }" | tr -d '\r')
else
  chk=$(wr "\$i=@(Get-Process Inventor -EA SilentlyContinue).Count; \$m=(Test-Path C:\\FixtureOut\\.active-run.json) -or (Test-Path '$base'); \"inventor=\$i marker=\$m\"")
  [[ $chk == *'inventor=0 marker=False'* ]] || { echo 'REFUSED: active instance, marker or existing output'; exit 3; }
  wr "New-Item -ItemType Directory '$base' | Out-Null; Set-Content -Path '$base\\.ignore' -Value 'exporter test run, not builder output'; Copy-Item '$deploy\\src\\addin\\out\\*.exe' '$base'; Copy-Item '$deploy\\src\\addin\\out\\*.dll' '$base'"
  have=''
  if [[ -n $from ]]; then
    # top-level parts and assemblies, plus each iPart factory's member folder (<factory>\\<factory>-NN.ipt): assemblies reference the member
    wr "\$s='C:\\FixtureOut\\invexp-$from'; if (Test-Path \$s) { Get-ChildItem \$s -File | Where-Object { \$_.Extension -in '.ipt','.iam' } | Copy-Item -Destination '$base'; Get-ChildItem \$s -Directory | Where-Object { \$_.Name -match '^[A-Za-z0-9_-]+\$' -and @(Get-ChildItem \$_.FullName -Filter *.ipt).Count } | Copy-Item -Destination '$base' -Recurse }" >/dev/null
    have=$(wr "Get-ChildItem '$base' -File | ForEach-Object { \$_.Name + ' ' + \$_.Length }" | tr -d '\r')
  fi
fi
printf '%s\n' "$have" > "$work/have.txt"
python3 -I "$root/tools/run_archives.py" "$manifest" "$3" "$work/have.txt" "$root/tools/windows/run-parts.ps1" "$work" > "$work/archives.txt"
while IFS= read -r archive; do
  put "$archive"
  archive_name=$(basename "$archive")
  result=$(wr "\$ErrorActionPreference='Stop'; Add-Type -AssemblyName System.IO.Compression.FileSystem; \$z=[IO.Compression.ZipFile]::OpenRead('$base\\$archive_name'); try { \$count=0; foreach (\$e in \$z.Entries) { \$r=\$e.FullName.Replace('/','\\'); if (\$r -match '\.\.' -or [IO.Path]::IsPathRooted(\$r)) { throw 'bad archive entry' }; \$t=Join-Path '$base' \$r; \$dir=Split-Path \$t; if (-not (Test-Path -LiteralPath \$dir)) { New-Item -ItemType Directory \$dir | Out-Null }; [IO.Compression.ZipFileExtensions]::ExtractToFile(\$e,\$t,\$true); if ((Get-Item -LiteralPath \$t).Length -ne \$e.Length) { throw 'unpacked size mismatch' }; \$count++ }; if (\$count -ne \$z.Entries.Count) { throw 'unpacked count mismatch' } } finally { \$z.Dispose() }; Remove-Item -LiteralPath '$base\\$archive_name'; 'ARCHIVE-OK'")
  [[ $result == *'ARCHIVE-OK'* ]] || { echo 'archive verification failed'; exit 4; }
done < "$work/archives.txt"
put "$work/expected.txt"
result=$(wr "\$ErrorActionPreference='Stop'; \$n=0; foreach (\$l in Get-Content -LiteralPath '$base\\expected.txt') { if (-not \$l) { continue }; \$p=\$l.Split([char]9); \$f=Get-Item -LiteralPath (Join-Path '$base' \$p[0]); if (\$f.Length -ne [long]\$p[1]) { throw ('input size mismatch: ' + \$p[0]) }; \$n++ }; Remove-Item -LiteralPath '$base\\expected.txt'; 'INPUTS-OK ' + \$n")
[[ $result == *'INPUTS-OK'* ]] || { echo 'input verification failed'; exit 4; }
wr "\$a=New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File $base\\run-parts.ps1 -Tag $tag -IdFile $base\\ids.txt -GuardDir \"$INV_GUARD_DIR\"$check'; \$p=New-ScheduledTaskPrincipal -UserId \$env:USERNAME -LogonType Interactive -RunLevel Limited; Register-ScheduledTask -TaskName InvExport-$tag -Action \$a -Principal \$p | Out-Null; Start-ScheduledTask InvExport-$tag"
echo "Watch: win-run $INV_BOX 'Get-Content C:\\FixtureOut\\run-invexp-$tag.progress'"
