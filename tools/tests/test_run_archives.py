import importlib.util
import os
from pathlib import Path
import subprocess
import tempfile
import unittest
import zipfile

ROOT = Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location('archives', ROOT / 'tools/run_archives.py')
archives = importlib.util.module_from_spec(spec)
spec.loader.exec_module(archives)


class ArchiveTests(unittest.TestCase):
    def test_an_ipart_factory_sends_its_member_folder(self):
        with tempfile.TemporaryDirectory() as directory:
            p = Path(directory)
            for name in ('A26a.iam', 'A26a-block.ipt', 'runner'):
                (p / name).write_bytes(b'part')
            (p / 'A26a-block').mkdir()
            (p / 'A26a-block' / 'A26a-block-02.ipt').write_bytes(b'member')
            paths, expected = archives.build(['A26a.iam', 'A26a-block.ipt'], p, {}, p / 'runner', p)
            with zipfile.ZipFile(paths[0]) as z:
                self.assertIn('A26a-block/A26a-block-02.ipt', z.namelist())
                self.assertEqual(z.read('A26a-block/A26a-block-02.ipt'), b'member')
                # the member is sent, never listed as a recipe to export
                self.assertNotIn(b'A26a-block-02', z.read('ids.txt'))
            self.assertIn(('A26a-block/A26a-block-02.ipt', 6), expected)

    def test_selection(self):
        with tempfile.TemporaryDirectory() as directory:
            p = Path(directory)
            for name in ('a.ipt', 'b.ipt', 'c.ipt', 'assembly.iam', 'runner'):
                (p / name).write_bytes(b'part')
            paths, expected = archives.build(
                ['a.ipt', 'b.ipt', 'c.ipt', 'assembly.iam'], p,
                {'a.ipt': 4, 'b.ipt': 3}, p / 'runner', p)
            self.assertEqual(len(paths), 1)
            with zipfile.ZipFile(paths[0]) as z:
                self.assertEqual(set(z.namelist()),
                                 {'b.ipt', 'c.ipt', 'assembly.iam', 'ids.txt', 'run-parts.ps1'})
                self.assertIn(b'assembly.iam', z.read('ids.txt'))
                self.assertEqual(z.read('b.ipt'), b'part')
                self.assertTrue(all(e.compress_type == zipfile.ZIP_DEFLATED for e in z.infolist()))
            self.assertIn(('a.ipt', 4), expected)
            self.assertIn(('assembly.iam', 4), expected)

    def test_split(self):
        with tempfile.TemporaryDirectory() as directory:
            p = Path(directory)
            ids = ['a.ipt', 'b.ipt', 'c.ipt']
            for name in ids:
                (p / name).write_bytes(os.urandom(600))
            (p / 'runner').write_text('runner')
            paths, _ = archives.build(ids, p, {}, p / 'runner', p, limit=1000)
            self.assertGreater(len(paths), 1)
            names = []
            for path in paths:
                self.assertLessEqual(path.stat().st_size, 1000)
                with zipfile.ZipFile(path) as z:
                    names.extend(z.namelist())
            self.assertCountEqual(names, ids + ['ids.txt', 'run-parts.ps1'])
            with self.assertRaises(ValueError):
                archives.build(ids, p, {}, p / 'runner', p, limit=100)

    def test_dry(self):
        with tempfile.TemporaryDirectory() as directory:
            p = Path(directory)
            (p / 'ids').write_text('a')
            (p / 'a.ipt').write_text('part')
            for name in ('win-put', 'win-run'):
                fake = p / name
                fake.write_text('#!/bin/sh\necho called >> "$CALLS"\nexit 1\n')
                fake.chmod(0o755)
            env = dict(os.environ, PATH=str(p) + os.pathsep + os.environ['PATH'],
                       CALLS=str(p / 'calls'), INV_BOX='test', INV_DEPLOY_DIR='C:\\deploy',
                       INV_GUARD_DIR='C:\\guard', INV_WINRUN='')
            for flags in ([], ['--resume'], ['--inputs-from', 'earlier']):
                result = subprocess.run(
                    ['bash', str(ROOT / 'tools/windows-run.sh'), '--dry',
                     *flags, 'test', str(p / 'ids'), str(p)],
                    env=env, capture_output=True, text=True)
                self.assertEqual(result.returncode, 0, result.stderr)
                self.assertIn('200 MB', result.stdout)
                self.assertIn('verify counts and sizes', result.stdout)
                self.assertNotIn('.state.json', result.stdout)
            result = subprocess.run(
                ['bash', str(ROOT / 'tools/windows-run.sh'), '--dry', '--check-state',
                 'test', str(p / 'ids'), str(p)],
                env=env, capture_output=True, text=True)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertIn('.state.json', result.stdout)
            self.assertFalse((p / 'calls').exists())
