# Sourced by tools/windows-*.sh. Describes the Windows test machine; nothing here names a machine or a person.
#   INV_BOX         name of the machine for win-run / win-put (required)
#   INV_DEPLOY_DIR  folder on that machine that holds the exporter source and builds (required), e.g. C:\InvTest\exporter
#   INV_GUARD_DIR   folder on that machine holding the shared CAD-box guard: inv-guard.ps1 and batch-lib.ps1 (required)
#   INV_GUARD_BASE  folder the guard keeps its pid files in (defaults to the parent of INV_GUARD_DIR)
#   INV_WINRUN      optional: a command that runs one PowerShell string on the machine (a retrying wrapper);
#                   without it, `win-run "$INV_BOX"` is used.
: "${INV_BOX:?set INV_BOX to the win-run name of the Windows test machine}"
: "${INV_DEPLOY_DIR:?set INV_DEPLOY_DIR to the exporter folder on the Windows test machine}"
: "${INV_GUARD_DIR:?set INV_GUARD_DIR to the folder with inv-guard.ps1 and batch-lib.ps1 on the Windows test machine}"
INV_GUARD_BASE=${INV_GUARD_BASE:-${INV_GUARD_DIR%\\*}}
wr() { if [[ -n ${INV_WINRUN:-} ]]; then "$INV_WINRUN" "$1"; else win-run "$INV_BOX" "$1"; fi; }
