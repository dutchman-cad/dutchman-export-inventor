#!/bin/bash
# xps-smoke.sh [script.ps1] [tag]: run a smoke script on the XPS as an interactive one-shot task (the way winbox's
# start-xps-run.sh does), after checking that no Inventor is running and no run marker is active. Starts nothing otherwise.
set -euo pipefail
cd "$(dirname "$0")/.."
script=${1:-tools/xps/smoke-load.ps1}; tag=${2:-invexp-A}
WR=~/builds/fixtures-lead/winbox/wr.sh
chk=$($WR '$i=@(Get-Process Inventor -EA SilentlyContinue).Count; $m=Test-Path C:\FixtureOut\.active-run.json; "inventor=$i marker=$m"')
echo "$chk"
case "$chk" in *"inventor=0 marker=False"*) ;; *) echo "REFUSED: Inventor running or a run is active"; exit 3;; esac
win-put --box xps --to 'C:\Users\Ray\FixtureBuilder\dutchman-inv' "$script" tools/xps/allow-addin.ps1
n=$(basename "$script")
# the unsigned add-in prompt: click Allow for our own pid and our add-in only
$WR "Remove-Item C:\\Users\\Ray\\FixtureBuilder\\dutchman-inv\\allow-addin.log -EA SilentlyContinue; \$a=New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File C:\\Users\\Ray\\FixtureBuilder\\dutchman-inv\\allow-addin.ps1 -Minutes 12'; \$p=New-ScheduledTaskPrincipal -UserId Ray -LogonType Interactive -RunLevel Limited; Register-ScheduledTask -TaskName DutchmanInv-allow -Action \$a -Principal \$p -Force | Out-Null; Start-ScheduledTask DutchmanInv-allow; 'allow-addin started'"
$WR "\$a=New-ScheduledTaskAction -Execute powershell.exe -Argument '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File C:\\Users\\Ray\\FixtureBuilder\\dutchman-inv\\$n -Tag $tag'; \$p=New-ScheduledTaskPrincipal -UserId Ray -LogonType Interactive -RunLevel Limited; Register-ScheduledTask -TaskName DutchmanInv-$tag -Action \$a -Principal \$p -Force | Out-Null; Start-ScheduledTask DutchmanInv-$tag; 'started DutchmanInv-$tag'"
