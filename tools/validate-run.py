#!/usr/bin/env python3
"""Replay exported parts; preserve the coverage report schema."""
import argparse
import datetime
import math
import json
from pathlib import Path
import subprocess


def bodies_match(model, evaluated, tolerance=1e-4):
    """Compare bodies sorted by volume (the order SolidCraft and Inventor list bodies in may differ). A model read before
    one-entry-per-solid has a single whole-part entry named Part, and an assembly's model has a single whole-assembly entry
    (Inventor's mass properties of the .iam): then compare SolidCraft's totals, over every component body, with it."""
    keys = ('volume_mm3', 'area_mm2')
    expected = sorted(model.get('bodies', []), key=lambda b: b['volume_mm3'])
    actual = sorted(evaluated.get('bodies', []), key=lambda b: b['volume_mm3'])
    whole = expected[0].get('name') == 'Part' or 'assembly' in model if len(expected) == 1 else False
    if whole and len(actual) > 1:
        if 'assembly' in model and not assembly_centre_matches(expected[0], actual, tolerance):
            return False  # totals of volume and area do not see a misplaced component; the centre of mass does
        actual = [{k: sum(b[k] for b in actual) for k in keys}]
    if not expected or len(expected) != len(actual):
        return False
    return all(math.isclose(e[k], a[k], rel_tol=tolerance, abs_tol=1e-9) for e, a in zip(expected, actual) for k in keys)


def assembly_centre_matches(entry, actual, tolerance):
    """The volume-weighted centre of mass of SolidCraft's component bodies against the assembly's, relative to the
    assembly's range box diagonal. Without a centre on either side the placement is unchecked, which is not a match."""
    centre, box = entry.get('center_of_mass_mm'), entry.get('range_box_mm') or {}
    volume = sum(b['volume_mm3'] for b in actual)
    if not centre or not volume or any(not b.get('center_of_mass') for b in actual):
        return False
    built = [sum(b['volume_mm3'] * b['center_of_mass'][k] for b in actual) / volume for k in range(3)]
    diagonal = math.dist(box['min'], box['max']) if box.get('min') and box.get('max') else 1.0
    return math.dist(centre, built) <= tolerance * max(diagonal, 1e-9)


def eval_bodies(cli, script, out):
    """SolidCraft's own bodies for the script (volume and area per body)."""
    try:
        subprocess.run([str(cli), 'eval', str(script), '--json-out', str(out), '--quiet'], capture_output=True, text=True, timeout=900)
        return json.loads(out.read_text())
    except (OSError, ValueError, subprocess.SubprocessError):
        return {}  # no second look: the exporter's own result stands


def validate(folder, exporter, cli, run):
    rows = []
    ids = (folder / 'ids.txt').read_text().splitlines()
    for name in ids:
        ident = Path(name).stem
        warning = ''
        result, reason = 'error', ''
        try:
            status = json.loads((folder / (ident + '.status.json')).read_text())
            if status['exit_code'] != 0:
                raise ValueError('export failed: ' + str(status['exit_code']))
            model = folder / (ident + '.model.json')
            script = folder / (ident + '.solidcraft.json')
            # The model was read on the box; the script is emitted here by the same exporter commit.
            e = subprocess.run([str(exporter), 'emit', str(model), '-o', str(script)],
                               capture_output=True, text=True, timeout=300)
            warning = next((s[len('warning:'):].strip() for s in e.stderr.splitlines()
                            if s.startswith('warning:')), '')
            if e.returncode:
                raise ValueError('emit failed: ' + e.stderr.strip()[:500])
            # The exporter's own check: builds the script in SolidCraft and compares every body with the model.
            p = subprocess.run([str(exporter), 'validate', str(model),
                                str(script), '--solidcraft-cli', str(cli)],
                               capture_output=True, text=True, timeout=900)
            try:
                report = json.loads(p.stdout)
            except ValueError:
                raise ValueError('replay error: ' + (p.stderr.strip() or p.stdout.strip())[:500])
            problems = [str(x) for x in report.get('problems') or []]
            failed = next((x for x in problems if x.startswith('solidcraft-cli eval failed')), None)
            if report.get('ok') is not True and failed:
                # A replay with a failed step built only part of the model: that is an error naming the step, never a mass
                # mismatch (12-11: 39 of 42 'silent' assembly mismatches were a revolve or extrude that never built).
                raise ValueError('replay failed: ' + failed[len('solidcraft-cli eval failed'):].lstrip(': ').removeprefix('error: ')[:400])
            result = 'match' if report.get('ok') is True else 'mismatch'
            reason = '' if result == 'match' else 'mass properties differ' + (': ' + '; '.join(problems)[:300] if problems else '')
            if result == 'mismatch':
                # Second look, per body sorted by volume (or totals against an older whole-part entry).
                evaluated = eval_bodies(cli, script, folder / (ident + '.eval.json'))
                m = json.loads(model.read_text())
                if bodies_match(m, evaluated):
                    how = 'assembly totals match' if 'assembly' in m else 'bodies match per body by volume'
                    result, reason = 'match', how + ' (validate: ' + '; '.join(report.get('problems', []))[:200] + ')'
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
