import importlib.util
from pathlib import Path
import tempfile
import unittest
ROOT = Path(__file__).resolve().parents[2]
s = importlib.util.spec_from_file_location('v', ROOT/'tools/validate-run.py')
v = importlib.util.module_from_spec(s)
s.loader.exec_module(v)
# A fake exporter. The model's text says what happens:
#   emit MODEL -o SCRIPT: "emitfail" exits 1; "warn" prints two warnings; else copies the model to the script.
#   validate MODEL SCRIPT --solidcraft-cli CLI: "replayfail" exits 2 without JSON; "match" prints ok true; else ok false.
FAKE = '''#!/usr/bin/env python3
import sys
from pathlib import Path
cmd = sys.argv[1]
x = Path(sys.argv[2]).read_text()
if cmd == "emit":
    assert sys.argv[3] == "-o"
    if "emitfail" in x:
        sys.stderr.write("error: cannot emit")
        sys.exit(1)
    if "warn" in x:
        sys.stderr.write("warning: first\\nwarning: second\\n")
    Path(sys.argv[4]).write_text(x)
    sys.exit(0)
assert cmd == "validate" and sys.argv[4] == "--solidcraft-cli", sys.argv
assert Path(sys.argv[3]).read_text() == x
if "stepfail" in x:
    print('{"ok": false, "problems": ["solidcraft-cli eval failed: error: step 19 (solid.revolve): unknown profile at [-25.0, 2.5] in Sketch1"]}')
    sys.exit(1)
if "replayfail" in x:
    sys.stderr.write("solidcraft-cli eval failed")
    sys.exit(2)
print('{"ok": %s}' % ("true" if "match" in x else "false"))
sys.exit(0 if "match" in x else 1)
'''
MODELS = dict(M='match', W='warn', S='silent', E='replayfail', F='emitfail', X='match', P='stepfail')
class ValidationTests(unittest.TestCase):
    def test_set(self):
        with tempfile.TemporaryDirectory() as d:
            p = Path(d)
            exe = p/'exporter'; exe.write_text(FAKE); exe.chmod(0o755)
            cli = p/'cli'; cli.write_text('')
            (p/'ids.txt').write_text('M.ipt\nW.ipt\nS.ipt\nE.ipt\nF.ipt\nX.ipt\nA.iam\nP.iam\n')
            for n, text in MODELS.items():
                (p/(n+'.model.json')).write_text(text)
                (p/(n+'.status.json')).write_text('{"exit_code":%d}' % (3 if n == 'X' else 0))
            r = v.validate(p, exe, cli, 'test')
            self.assertEqual(set(r), set('program exporter run date source tolerance results'.split()))
            rows = r['results']
            self.assertEqual([x['id'] for x in rows], list('MWSEFXAP'))
            self.assertEqual([x['result'] for x in rows],
                             ['match', 'mismatch', 'mismatch', 'error', 'error', 'error', 'error', 'error'])
            for x in rows:
                self.assertEqual(set(x), set('id result first_failing_feature reason'.split()))
            self.assertIn('silent=false', rows[0]['reason'])
            self.assertIn('export_warning="first"', rows[1]['reason'])
            self.assertNotIn('second', rows[1]['reason'])
            self.assertIn('silent=false', rows[1]['reason'])
            self.assertIn('silent=true', rows[2]['reason'])
            self.assertIn('replay error: solidcraft-cli eval failed', rows[3]['reason'])
            self.assertIn('emit failed: error: cannot emit', rows[4]['reason'])
            self.assertIn('export failed: 3', rows[5]['reason'])
            self.assertIn('A.status.json', rows[6]['reason'])  # assemblies are validated like parts
            # A replay with a failed step is an error naming the step, never a silent mass mismatch.
            self.assertIn('replay failed: step 19 (solid.revolve): unknown profile', rows[7]['reason'])
            self.assertIn('silent=false', rows[7]['reason'])
            self.assertNotIn('mass properties differ', rows[7]['reason'])


class BodiesMatchTests(unittest.TestCase):
    def setUp(self):
        import importlib.util
        spec = importlib.util.spec_from_file_location('validate_run', Path(__file__).resolve().parents[1] / 'validate-run.py')
        self.v = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(self.v)

    def body(self, volume, area, name='Body'):
        return {'name': name, 'volume_mm3': volume, 'area_mm2': area}

    def test_bodies_in_another_order_match(self):
        model = {'bodies': [self.body(4000, 1600), self.body(2000, 1200)]}
        self.assertTrue(self.v.bodies_match(model, {'bodies': [self.body(2000, 1200), self.body(4000, 1600)]}))

    def test_a_whole_part_entry_is_compared_with_the_totals(self):
        model = {'bodies': [self.body(6000, 2800, 'Part')]}
        self.assertTrue(self.v.bodies_match(model, {'bodies': [self.body(2000, 1200), self.body(4000, 1600)]}))
        self.assertFalse(self.v.bodies_match(model, {'bodies': [self.body(2000, 1200), self.body(3000, 1600)]}))

    def test_a_whole_assembly_entry_is_compared_with_the_totals_of_its_components(self):
        # Inventor reports an assembly's mass properties as one entry named after the .iam; SolidCraft builds one body
        # per component (A01a: 6000 + 62831.85 = 68831.85).
        entry = dict(self.body(6000, 2800, 'A01a.iam'), center_of_mass_mm=[20, 0, 0],
                     range_box_mm={'min': [-10, -10, -10], 'max': [50, 10, 10]})
        model = {'bodies': [entry], 'assembly': {}}
        placed = [dict(self.body(2000, 1200), center_of_mass=[0, 0, 0]), dict(self.body(4000, 1600), center_of_mass=[30, 0, 0])]
        self.assertTrue(self.v.bodies_match(model, {'bodies': placed}))
        self.assertFalse(self.v.bodies_match(model, {'bodies': [placed[0], dict(self.body(3000, 1600), center_of_mass=[30, 0, 0])]}))
        # Same volumes and areas, one component moved: the totals agree, the centre of mass does not.
        moved = [placed[0], dict(self.body(4000, 1600), center_of_mass=[31, 0, 0])]
        self.assertFalse(self.v.bodies_match(model, {'bodies': moved}))
        # No centre of mass to check the placement with: not a match.
        self.assertFalse(self.v.bodies_match({'bodies': [self.body(6000, 2800, 'A01a.iam')], 'assembly': {}}, {'bodies': placed}))
        # A part with one named body is still compared body for body.
        self.assertFalse(self.v.bodies_match({'bodies': [self.body(6000, 2800, 'Solid1')]},
                                             {'bodies': [self.body(2000, 1200), self.body(4000, 1600)]}))

    def test_a_different_body_count_or_size_does_not_match(self):
        model = {'bodies': [self.body(2000, 1200), self.body(4000, 1600)]}
        self.assertFalse(self.v.bodies_match(model, {'bodies': [self.body(6000, 2800)]}))
        self.assertFalse(self.v.bodies_match(model, {'bodies': [self.body(2000, 1200), self.body(4001, 1600)]}))
        self.assertFalse(self.v.bodies_match(model, {}))
