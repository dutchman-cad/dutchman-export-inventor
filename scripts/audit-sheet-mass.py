#!/usr/bin/env python3
"""Replay private sheet fixtures without copying them into the repository.

Final measurements cannot serve as intermediate ground truth. Report omitted
source features explicitly rather than inventing a command-list bisection.
"""
import argparse
import json
from pathlib import Path
import subprocess


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('fixtures', type=Path)
    parser.add_argument('cli', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    rows = []
    for path in sorted(args.fixtures.glob('S*.model.json')):
        row = path.name.split('.')[0]
        if not 2 <= int(row[1:3]) <= 13:
            continue
        model = json.loads(path.read_text())
        cached = path.with_name(row + '.eval.json')
        if not cached.exists():
            continue
        old = json.loads(cached.read_text())
        expected = model.get('bodies', [])
        actual = old.get('bodies', [])
        def differs(a, b, key):
            return abs(a[key] - b[key]) > 1e-4 * max(abs(a[key]), 1e-12)
        if len(actual) == len(expected) and not any(
                differs(a, b, k) for a, b in zip(expected, actual)
                for k in ('volume_mm3', 'area_mm2')):
            continue
        output = args.output / (row + '.eval.json')
        result = subprocess.run([str(args.cli), 'eval',
            str(path.with_name(row + '.solidcraft.json')), '--quiet',
            '--json-out', str(output)], capture_output=True, text=True)
        (args.output / (row + '.stderr')).write_text(result.stderr)
        measured = json.loads(output.read_text()) if output.exists() else {}
        omitted = [t for t in model['timeline'] if t['kind'] == 'unsupported'
                   and not t.get('suppressed', False)]
        first = omitted[0] if omitted else None
        rows.append(dict(row=row, exit=result.returncode, expected=expected,
            measured=measured.get('bodies', []),
            cluster=first.get('source_type', first.get('fusion_type')) if first else 'needs diagnosis',
            first_omitted=first))
    (args.output / 'rows.json').write_text(json.dumps(rows, indent=2))
    print('| Cluster | Rows | First omitted source feature |')
    print('|---|---|---|')
    for cluster in sorted({r['cluster'] for r in rows}):
        group = [r for r in rows if r['cluster'] == cluster]
        print('| {} | {} | {} |'.format(cluster, ', '.join(r['row'] for r in group),
            ', '.join(sorted({r['first_omitted']['name'] if r['first_omitted'] else 'unknown' for r in group}))))


if __name__ == '__main__':
    main()
