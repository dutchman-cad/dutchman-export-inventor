#!/usr/bin/env python3
"""Replay exported parts; preserve the coverage report schema."""
import argparse
import datetime
import json
from pathlib import Path
import re
import subprocess


def validate(folder, exporter, cli, run):
    rows = []
    ids = (folder / 'ids.txt').read_text().splitlines()
    for name in ids:
        ident = Path(name).stem
        log = folder / (ident + '.log')
        text = log.read_text(errors='replace') if log.exists() else ''
        warning = next((s.strip() for s in text.splitlines()
                        if re.search(r'\bwarn(?:ing)?\b', s, re.I)), '')
        result, reason = 'error', ''
        if name.lower().endswith('.iam'):
            reason = 'assembly: not run by the parts-only exporter'
        else:
            try:
                status = json.loads((folder / (ident + '.status.json')).read_text())
                if status['exit_code'] != 0:
                    raise ValueError('export failed: ' + str(status['exit_code']))
                (folder / (ident + '.model.json')).stat()
                # The exporter's own check: builds the script in SolidCraft and compares every body with the model.
                p = subprocess.run([str(exporter), 'validate', str(folder / (ident + '.model.json')),
                                    str(folder / (ident + '.script')), '--solidcraft-cli', str(cli)],
                                   capture_output=True, text=True, timeout=900)
                try:
                    report = json.loads(p.stdout)
                except ValueError:
                    raise ValueError('replay error: ' + (p.stderr.strip() or p.stdout.strip())[:500])
                result = 'match' if report.get('ok') is True else 'mismatch'
                reason = '' if result == 'match' else 'mass properties differ'
            except (OSError, ValueError, KeyError, TypeError, subprocess.TimeoutExpired) as exc:
                reason = str(exc)
        silent = result == 'mismatch' and not warning
        reason += ('; ' if reason else '') + 'export_warning=' + json.dumps(warning) + '; silent=' + str(silent).lower()
        rows.append(dict(id=ident, result=result, first_failing_feature='', reason=reason))
    return dict(program='inventor', exporter='dutchman-export-inventor', run=run,
                date=datetime.date.today().isoformat(), source='fixture set',
                tolerance='1e-4 relative, volume and area', results=rows)


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('folder', type=Path)
    p.add_argument('exporter', type=Path, help='the dutchman-export-inventor binary (its validate command)')
    p.add_argument('cli', type=Path)
    p.add_argument('--run', required=True)
    p.add_argument('-o', required=True, type=Path)
    a = p.parse_args()
    a.o.write_text(json.dumps(validate(a.folder, a.exporter.resolve(), a.cli.resolve(), a.run), indent=2) + '\n')
