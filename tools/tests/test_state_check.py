"""The state check: off unless asked for, and a fixed set that windows-run.sh accepts."""
from pathlib import Path
import re
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[2]
IDS = ROOT / 'tools/windows/state-check-ids.txt'


class StateCheckTests(unittest.TestCase):
    def test_switch_is_off_by_default(self):
        runner = (ROOT / 'tools/windows/run-parts.ps1').read_text()
        self.assertIn('[switch]$CheckState', runner)
        self.assertIn("if ($CheckState) { $batchArgs += ' --check-state' }", runner)
        batch = (ROOT / 'addin/batch/Program.cs').read_text()
        self.assertIn('checkState = false', batch)
        self.assertIn('checkState ? StateCheck.Run(', batch)
        # Users never reach it: neither the button nor the automation object knows the check.
        self.assertNotIn('StateCheck', (ROOT / 'addin/inventor/StandardAddInServer.cs').read_text())
        # The switch reaches the scheduled task only through its own variable.
        self.assertIn('\\"$check\'; ', (ROOT / 'tools/windows-run.sh').read_text())

    def test_fixed_set_is_a_valid_id_list(self):
        ids = [token for line in IDS.read_text().splitlines() for token in line.split('#')[0].split()]
        self.assertEqual(len(ids), len(set(ids)))
        for token in ids:
            self.assertRegex(token, r'^[A-Z][0-9]{2}[a-z]$')
        with tempfile.TemporaryDirectory() as directory:
            for token in ids:
                (Path(directory) / (token + '.ipt')).write_text('part')
            result = subprocess.run(
                ['bash', str(ROOT / 'tools/windows-run.sh'), '--dry', '--check-state', 'test', str(IDS), directory],
                env={'PATH': '/usr/bin:/bin', 'INV_BOX': 'test', 'INV_DEPLOY_DIR': 'C:\\deploy', 'INV_GUARD_DIR': 'C:\\guard'},
                capture_output=True, text=True)
            self.assertEqual(result.returncode, 0, result.stderr)
            listed = re.search(r'Would upload: (.*)', result.stdout).group(1).split(', ')
            self.assertEqual(listed, [token + '.ipt' for token in ids])


if __name__ == '__main__':
    unittest.main()
