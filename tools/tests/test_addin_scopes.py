"""Catch local-name clashes in the add-in (CS0136, CS0128) without Inventor.

CI has no Inventor interop, so addin/inventor is never compiled there. This compiles it with Roslyn as C# 5
against empty stand-in types: every other error is expected, but a clash of local names still shows.
"""
import os
import re
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MISSING = re.compile(r"error (?:CS0246|CS0234|CS1069): (?:The type or namespace name|The type name) '(\w+)'")
CLASH = re.compile(r"error (?:CS0128|CS0136):.*")
NAMESPACES = {'Inventor', 'stdole', 'Forms'}


def compiler():
    dotnet = os.environ.get('DOTNET') or shutil.which('dotnet')
    if not dotnet:
        return None
    found = sorted(Path(dotnet).resolve().parent.glob('sdk/*/Roslyn/bincore/csc.dll'))
    runtime = sorted(Path(dotnet).resolve().parent.glob('shared/Microsoft.NETCore.App/*'))
    return (dotnet, found[-1], runtime[-1]) if found and runtime else None


def stand_ins(names):
    """One empty class for each missing type, in each namespace the add-in looks in."""
    types = ''.join('public class %s {}\n' % n for n in sorted(names - NAMESPACES))
    return ('namespace Inventor {\n%s}\n'
            'namespace System.Windows.Forms { public class AxHost {} }\n'
            'namespace System.Drawing { public class Image {} }\n'
            'namespace stdole { public class IPictureDisp {} }\n') % types


@unittest.skipUnless(compiler(), 'no .NET SDK')
class AddinScopes(unittest.TestCase):
    def test_no_local_name_clashes(self):
        dotnet, csc, runtime = compiler()
        sources = sorted((ROOT / 'addin' / 'core').glob('*.cs')) + sorted((ROOT / 'addin' / 'inventor').glob('*.cs'))
        refs = [p for p in runtime.glob('*.dll')
                if p.name.startswith(('System.', 'Microsoft.CSharp', 'netstandard', 'mscorlib'))
                and not p.name.endswith('.Native.dll')]
        missing = set()
        with tempfile.TemporaryDirectory() as tmp:
            stubs = Path(tmp) / 'stand-ins.cs'
            for _ in range(5):  # each pass can reach deeper and name more missing types
                stubs.write_text(stand_ins(missing))
                out = subprocess.run(
                    [dotnet, 'exec', str(csc), '-nologo', '-noconfig', '-nostdlib', '-langversion:5',
                     '-target:library', '-out:' + str(Path(tmp) / 'addin.dll')]
                    + ['-r:' + str(p) for p in refs] + [str(p) for p in sources] + [str(stubs)],
                    capture_output=True, text=True, timeout=240).stdout
                new = set(MISSING.findall(out)) - missing - NAMESPACES
                if not new:
                    break
                missing |= new
        # Method bodies are only checked once the declarations resolve.
        self.assertNotRegex(out, r'error CS(0246|0234):', 'stand-ins are incomplete:\n' + out[:2000])
        self.assertEqual([], CLASH.findall(out))


if __name__ == '__main__':
    unittest.main()
