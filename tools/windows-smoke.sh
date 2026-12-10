#!/bin/bash
# windows-smoke.sh [script.ps1] [tag]: run a smoke script on the Windows test machine (tools/windows/env.sh) as an interactive
# one-shot task, after checking that no Inventor is running and no run marker is active. Starts nothing otherwise.
set -euo pipefail
cd "$(dirname "$0")/.."
. tools/windows/env.sh
script=${1:-tools/windows/smoke-load.ps1}; tag=${2:-invexp-A}
chk=$(wr '$i=@(Get-Process Inventor -EA SilentlyContinue).Count; $m=Test-Path C:\FixtureOut\.active-run.json; "inventor=$i marker=$m"')
echo "$chk"
case "$chk" in *"inventor=0 marker=False"*) ;; *) echo "REFUSED: Inventor running or a run is active"; exit 3;; esac
win-put --box "$INV_BOX" --to "$INV_DEPLOY_DIR" "$script" tools/windows/allow-addin.ps1
n=$(basename "$script")
D=$INV_DEPLOY_DIR; G=$INV_GUARD_DIR; B=$INV_GUARD_BASE
# the unsigned add-in prompt: click Allow for our own pid and our add-in only
wr "Remove-Item '$D\\allow-addin.log' -EA SilentlyContinue; \$a=New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"$D\\allow-addin.ps1\" -Minutes 12 -GuardDir \"$G\" -GuardBase \"$B\"'; \$p=New-ScheduledTaskPrincipal -UserId \$env:USERNAME -LogonType Interactive -RunLevel Limited; Register-ScheduledTask -TaskName DutchmanInv-allow -Action \$a -Principal \$p -Force | Out-Null; Start-ScheduledTask DutchmanInv-allow; 'allow-addin started'"
wr "\$a=New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"$D\\$n\" -Tag $tag -Work \"$D\" -GuardDir \"$G\" -GuardBase \"$B\"'; \$p=New-ScheduledTaskPrincipal -UserId \$env:USERNAME -LogonType Interactive -RunLevel Limited; Register-ScheduledTask -TaskName DutchmanInv-$tag -Action \$a -Principal \$p -Force | Out-Null; Start-ScheduledTask DutchmanInv-$tag; 'started DutchmanInv-$tag'"
