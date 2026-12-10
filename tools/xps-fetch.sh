#!/bin/bash
set -euo pipefail
[[ $# == 2 && $1 =~ ^[A-Za-z0-9_-]+$ ]] || exit 2
mkdir -p "$2"
wr=~/builds/fixtures-lead/winbox/wr.sh
base="C:\\FixtureOut\\invexp-$1"
files=$("$wr" "Get-ChildItem '$base' -File | Where-Object { \$_.Name -match '^[A-Za-z0-9_.-]+$' -and \$_.Extension -in '.json','.script','.log','.txt','.stderr','.alert' } | ForEach-Object { \$_.Name }")
while IFS= read -r file; do
  file=${file%$'\r'}
  [[ $file =~ ^[A-Za-z0-9_.-]+$ ]] || continue
  size=$("$wr" "(Get-Item '$base\\$file').Length" | tr -d '\r\n ')
  [[ $size =~ ^[0-9]+$ ]] || exit 3
  : > "$2/$file"
  for ((off=0;off<size;off+=240000)); do
    b=$("$wr" "\$f=[IO.File]::OpenRead('$base\\$file'); try { \$f.Seek($off,0)|Out-Null; \$n=[Math]::Min(240000,\$f.Length-$off); \$buf=New-Object byte[] \$n; \$read=\$f.Read(\$buf,0,\$n); [Convert]::ToBase64String(\$buf,0,\$read) } finally { \$f.Close() }")
    printf '%s' "$b" | tr -d '\r\n ' | base64 -d >> "$2/$file"
  done
  [[ $(stat -c%s "$2/$file") == "$size" ]] || exit 3
done <<< "$files"
