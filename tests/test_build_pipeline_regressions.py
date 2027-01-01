from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]


def test_static_verifier_ignores_generated_obj_sources(tmp_path):
    for cache in [ROOT / '.pytest_cache', ROOT / 'tests' / '__pycache__']:
        if cache.exists():
            import shutil
            shutil.rmtree(cache)
    generated_dir = ROOT / 'src' / 'InsightKeyHaven.Core' / 'obj' / 'regression-test'
    generated_dir.mkdir(parents=True, exist_ok=True)
    generated_file = generated_dir / 'Generated.GlobalUsings.g.cs'
    generated_file.write_text('global using System.Net.Http;\n', encoding='utf-8')
    try:
        result = subprocess.run(
            [sys.executable, str(ROOT / 'scripts' / 'verify_structure.py')],
            cwd=ROOT,
            text=True,
            capture_output=True,
            check=False,
        )
    finally:
        generated_file.unlink(missing_ok=True)
        try:
            generated_dir.rmdir()
            generated_dir.parent.rmdir()
        except OSError:
            pass

    assert result.returncode == 0, result.stdout + result.stderr


def test_build_script_checks_native_exit_codes():
    script = (ROOT / 'scripts' / 'Build-And-Test.ps1').read_text(encoding='utf-8-sig')
    assert '$LASTEXITCODE' in script
    assert 'throw' in script


def test_build_analyzer_exceptions_are_narrow_and_documented():
    aes = (ROOT / 'src' / 'InsightKeyHaven.Security' / 'Cryptography' / 'AesGcmCipher.cs').read_text(encoding='utf-8')
    argon = (ROOT / 'src' / 'InsightKeyHaven.Security' / 'Cryptography' / 'Argon2idKeyDeriver.cs').read_text(encoding='utf-8')
    assert 'CA1822' in aes and 'dependency injection' in aes.lower()
    assert 'CA1822' in argon and 'dependency injection' in argon.lower()


def test_test_method_names_do_not_trigger_ca1707():
    offenders = []
    for path in (ROOT / 'tests').rglob('*.cs'):
        if any(part in {'bin', 'obj'} for part in path.parts):
            continue
        for line in path.read_text(encoding='utf-8').splitlines():
            stripped = line.strip()
            if stripped.startswith('public ') and '(' in stripped:
                name = stripped.split('(', 1)[0].split()[-1]
                if '_' in name:
                    offenders.append(f'{path.relative_to(ROOT)}::{name}')
    assert not offenders, '\n'.join(offenders)


def test_source_audit_does_not_hash_its_own_generated_output():
    script = (ROOT / 'scripts' / 'audit_source.py').read_text(encoding='utf-8-sig')
    assert "SOURCE_AUDIT.json" in script
    assert "excluded_files" in script
