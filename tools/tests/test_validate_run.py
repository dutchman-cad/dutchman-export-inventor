import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
ROOT = Path(__file__).resolve().parents[2]
s = importlib.util.spec_from_file_location('v', ROOT/'tools/validate-run.py')
v = importlib.util.module_from_spec(s)
s.loader.exec_module(v)
# A fake exporter: `validate MODEL SCRIPT --solidcraft-cli CLI` prints the script's text as the report ("error" exits 2 with no JSON).
FAKE = '''#!/usr/bin/env python3
import sys
from pathlib import Path
assert sys.argv[1] == "validate" and sys.argv[4] == "--solidcraft-cli", sys.argv
x = Path(sys.argv[3]).read_text()
if x == "error":
    sys.stderr.write("solidcraft-cli eval failed")
    sys.exit(2)
print(x)
sys.exit(0 if '"ok": true' in x else 1)
'''
class ValidationTests(unittest.TestCase):
    def test_set(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)
            exe=p/'exporter'; exe.write_text(FAKE); exe.chmod(0o755)
            cli=p/'cli'; cli.write_text('')
            (p/'ids.txt').write_text('M.ipt\nW.ipt\nS.ipt\nE.ipt\nX.ipt\nA.iam\n')
            for n in 'MWSEX':
                (p/(n+'.model.json')).write_text('{}')
                (p/(n+'.script')).write_text('error' if n=='E' else json.dumps(dict(ok=(n=='M'))))
                (p/(n+'.status.json')).write_text('{"exit_code":%d}' % (3 if n=='X' else 0))
            (p/'W.log').write_text('warning: first\nwarning: second')
            r=v.validate(p,exe,cli,'test')
            self.assertEqual(set(r),set('program exporter run date source tolerance results'.split()))
            rows=r['results']
            self.assertEqual([x['result'] for x in rows],['match','mismatch','mismatch','error','error','error'])
            for x in rows: self.assertEqual(set(x),set('id result first_failing_feature reason'.split()))
            self.assertIn('silent=false',rows[1]['reason'])
            self.assertIn('first',rows[1]['reason']); self.assertNotIn('second',rows[1]['reason'])
            self.assertIn('silent=true',rows[2]['reason'])
            self.assertIn('replay error: solidcraft-cli eval failed',rows[3]['reason'])
            self.assertIn('export failed: 3',rows[4]['reason'])
            self.assertIn('assembly: not run',rows[5]['reason'])
