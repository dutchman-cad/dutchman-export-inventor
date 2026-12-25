"""The runner without Inventor: its C# is compiled with stand-ins and run, and its scripts are looked over."""
import os
from pathlib import Path
import re
import shutil
import subprocess

import pytest

RUNNER = Path(__file__).resolve().parents[1]
CORE = RUNNER.parents[1] / "addin" / "core"
SCRIPTS = sorted(RUNNER.glob("*.ps1"))


def dotnet():
    """(dotnet, the compiler, the folder of the runtime), or nothing without a .NET SDK."""
    program = os.environ.get("DOTNET") or shutil.which("dotnet")
    if not program:
        return None
    home = Path(program).resolve().parent
    compilers = sorted(home.glob("sdk/*/Roslyn/bincore/csc.dll"))
    runtimes = sorted(home.glob("shared/Microsoft.NETCore.App/*"))
    return (program, compilers[-1], runtimes[-1]) if compilers and runtimes else None


@pytest.mark.skipif(not dotnet(), reason="no .NET SDK")
def test_the_runner_with_stand_ins(tmp_path):
    program, compiler, runtime = dotnet()
    made = tmp_path / "runner-tests.dll"
    # Everything the installer compiles, as C# 5: the compiler that comes with Windows knows no newer one.
    sources = sorted((RUNNER / "src").glob("*.cs")) + [CORE / "Json.cs", CORE / "DesignFiles.cs", RUNNER / "tests" / "RunnerTests.cs"]
    libraries = [path for path in runtime.glob("*.dll") if not path.name.endswith(".Native.dll")
                 and path.name.startswith(("System.", "Microsoft.CSharp", "Microsoft.Win32.Primitives", "netstandard", "mscorlib"))]
    done = subprocess.run([program, "exec", str(compiler), "-nologo", "-noconfig", "-nostdlib", "-langversion:5", "-target:exe",
                           "-main:RunnerTests", f"-out:{made}", *(f"-r:{path}" for path in libraries), *map(str, sources)],
                          capture_output=True, text=True, timeout=240)
    assert done.returncode == 0, done.stdout[-4000:]
    made.with_suffix(".runtimeconfig.json").write_text(
        '{"runtimeOptions": {"framework": {"name": "Microsoft.NETCore.App", "version": "%s"}}}' % runtime.name, encoding="utf-8")
    done = subprocess.run([program, "exec", str(made)], capture_output=True, text=True, timeout=120)
    assert done.returncode == 0, done.stdout[-4000:] + done.stderr[-2000:]


def test_the_installer_compiles_what_the_test_compiles():
    text = (RUNNER / "install.ps1").read_text(encoding="utf-8")
    assert "src\\*.cs" in text and "'Json.cs', 'DesignFiles.cs'" in text and "/langversion:5" in text


@pytest.mark.parametrize("script", SCRIPTS, ids=lambda path: path.name)
def test_a_script_works_in_powershell_5(script):
    data = script.read_bytes()
    assert data.isascii(), "PowerShell 5.1 reads other letters wrong without a byte-order mark"
    code = "\n".join(line for line in data.decode().splitlines() if not line.lstrip().startswith("#"))
    code = re.sub(r"'[^'\n]*'|\"[^\"\n]*\"", "''", code)
    newer = re.search(r"&&|\|\||\?\?|\?\.|\s\?\s.+\s:\s|-Parallel|-AsHashtable|\$IsWindows|clean\s*\{", code)
    assert not newer, f"only PowerShell 7 knows {newer[0]!r}"
    assert "$ErrorActionPreference = 'Stop'" in data.decode() or "common.ps1" in data.decode()


@pytest.mark.skipif(not (shutil.which("pwsh") or shutil.which("powershell")), reason="no PowerShell")
@pytest.mark.parametrize("script", SCRIPTS, ids=lambda path: path.name)
def test_a_script_can_be_read(script):
    shell = shutil.which("powershell") or shutil.which("pwsh")
    look = ("$errors = $null; $null = [Management.Automation.Language.Parser]::ParseFile($env:SCRIPT, [ref]$null, [ref]$errors); "
            "$errors | ForEach-Object { $_.Message }; exit $errors.Count")
    done = subprocess.run([shell, "-NoProfile", "-Command", look], capture_output=True, text=True, timeout=120,
                          env={**os.environ, "SCRIPT": str(script)})
    assert done.returncode == 0, done.stdout


def test_the_runner_never_saves_a_design_and_only_one_place_ends_inventor():
    sources = {path.name: path.read_text(encoding="utf-8") for path in (RUNNER / "src").glob("*.cs")}
    saves = [name for name, text in sources.items() if re.search(r"\.Save(?:As)?\(", text)]
    assert saves == ["PartBuilder.cs"], "only a new made-up part is saved"
    assert [name for name, text in sources.items() if ".Kill(" in text] == ["Desktop.cs"]
    assert not any("Stop-Process" in script.read_text(encoding="utf-8") for script in SCRIPTS)
