#!/usr/bin/env python3
"""Replay private nested-assembly rows without copying fixtures into the repository.

Prefix measurements are diagnostic only: final mass is not an intermediate oracle.
A prefix bisection requires --oracle with per-row, per-prefix expected body records.
"""
import argparse
import importlib.util
import json
from pathlib import Path
import subprocess

spec = importlib.util.spec_from_file_location('validate', Path(__file__).with_name('validate-run.py'))
validate = importlib.util.module_from_spec(spec)
spec.loader.exec_module(validate)


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('fixtures', type=Path)
    p.add_argument('cli', type=Path)
    p.add_argument('output', type=Path)
    p.add_argument('--oracle', type=Path, help='JSON: row -> prefix length -> expected model (monotone mismatch required)')
    args = p.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    oracle = json.loads(args.oracle.read_text()) if args.oracle else {}
    rows = []
    for line in (args.fixtures / 'summary.txt').read_text().splitlines():
        if 'nested subassembly transform' not in line and 'flexible subassembly cannot' not in line:
            continue
        ident = line.split()[0]
        model = json.loads((args.fixtures / (ident + '.model.json')).read_text())
        source = args.fixtures / (ident + '.solidcraft.json')
        if not source.exists():
            rows.append(dict(id=ident, status='blocked', reason='no emitted command list; re-export with updated emitter'))
            continue
        script = json.loads(source.read_text())
        cache = {}
        def measure(n):
            if n not in cache:
                prefix = args.output / (ident + '.prefix.json')
                prefix.write_text(json.dumps(dict(script, commands=script['commands'][:n])))
                out = args.output / (ident + '.eval.json')
                out.unlink(missing_ok=True)
                result = subprocess.run([str(args.cli), 'eval', str(prefix), '--quiet', '--json-out', str(out)], capture_output=True, text=True)
                cache[n] = json.loads(out.read_text()) if result.returncode == 0 and out.exists() else {'error': result.stderr[-1000:]}
            return cache[n]
        actual = measure(len(script['commands']))
        row = dict(id=ident, match=validate.bodies_match(model, actual), expected=model['bodies'], actual=actual)
        expected = oracle.get(ident, {})
        if expected:
            # Check every prefix oracle: feature histories need not have monotone errors.
            bad = [int(n) for n, m in expected.items() if not validate.bodies_match(m, measure(int(n))) ]
            if bad:
                first = min(bad)
                command = script['commands'][first - 1]
                row.update(first_divergent_prefix=first, cluster=[command['command'], sorted(command.get('params', {}))])
        else:
            row['divergence'] = 'unavailable: final model has no intermediate mass oracle'
        rows.append(row)
    (args.output / 'report.json').write_text(json.dumps(rows, indent=2))
    print(json.dumps({'rows': len(rows), 'blocked': sum(r.get('status') == 'blocked' for r in rows), 'matches': sum(r.get('match', False) for r in rows)}))


if __name__ == '__main__':
    main()
