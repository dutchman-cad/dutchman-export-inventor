#!/usr/bin/env python3
"""Check released SolidCraft hem bounds using only a synthetic sheet."""
import argparse
import json
from pathlib import Path
import subprocess

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('cli')
args = parser.parse_args()
root = Path(__file__).resolve().parent.parent
out = root / '.lane' / 'hem-placement'
out.mkdir(parents=True, exist_ok=True)
for gap in (1, 4):
    for flip in (False, True):
        model = json.loads((root / 'tests/golden/sheet_hem.solidcraft.json').read_text())
        model['commands'][-1]['params'].update(length=8, gap=gap, flip=flip)
        path = out / ('gap-%s-flip-%s.json' % (gap, flip))
        path.write_text(json.dumps(model))
        result = path.with_suffix('.result.json')
        subprocess.run([args.cli, 'eval', str(path), '--json-out', str(result), '--quiet'], check=True)
        data = json.loads(result.read_text())
        assert len(data['bodies']) == 1, data.get('errors')
        box = data['bodies'][0]['bbox']
        expected = {'min': [0, -(2 + gap / 2), 0 if flip else -(2 + gap)],
                    'max': [40, 30, 4 + gap if flip else 2]}
        for side in expected:
            assert all(abs(a-b) < 1e-6 for a, b in zip(box[side], expected[side])), (box, expected)
        print('PASS gap=%s flip=%s bbox closed form' % (gap, flip))
