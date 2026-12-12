#!/usr/bin/env python3
"""Compare 0.62 selected-feature mirrors with explicitly reflected operations.

Usage: python3 scripts/check-inventor-mirror-replay.py CLI OUTPUT_DIRECTORY
All generated scripts and measurements stay in OUTPUT_DIRECTORY.
"""
import copy
import json
from pathlib import Path
import subprocess
import sys

cli, output = sys.argv[1:]
output = Path(output)
output.mkdir(parents=True, exist_ok=True)
root = Path(__file__).resolve().parents[1]


def evaluate(name, script):
    path = output / (name + '.json')
    path.write_text(json.dumps(script))
    result = output / (name + '-result.json')
    subprocess.run([cli, 'eval', str(path), '--json-out', str(result)],
                   check=True, capture_output=True, text=True)
    return json.loads(result.read_text())['total']


for kind in ('hole', 'fillet'):
    script = json.loads((root / 'tests/golden' / ('mirror_' + kind + '.solidcraft.json')).read_text())
    explicit = copy.deepcopy(script)
    operation = copy.deepcopy(explicit['commands'][-2])
    operation['params']['name'] += 'Reflected'
    if kind == 'hole':
        operation['params']['position'] = [10, 15, 10]
    else:
        operation['params']['edges'] = [[40, 0, 5]]
    explicit['commands'][-1] = operation
    mirrored = evaluate(kind + '-mirror', script)
    reflected = evaluate(kind + '-explicit', explicit)
    assert abs(mirrored['volume_mm3'] - reflected['volume_mm3']) < 1e-7, kind
    assert mirrored['faces'] == reflected['faces'], kind
    print(kind, 'PASS', mirrored['volume_mm3'], 'mm3', mirrored['faces'], 'faces')

script = json.loads((root / 'tests/golden/sheet_flange_reverse.solidcraft.json').read_text())
script['commands'].append({'command': 'solid.mirror', 'params': {
    'features': ['Flange1'], 'plane': {'origin': [0, 15, 0], 'normal': [0, 1, 0]}}})
path = output / 'flange-refusal.json'
path.write_text(json.dumps(script))
run = subprocess.run([cli, 'eval', str(path)], capture_output=True, text=True)
assert run.returncode != 0 and 'Flange1 cannot be patterned or mirrored yet' in run.stderr
print('flange PASS: named downstream refusal')
