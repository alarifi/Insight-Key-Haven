from __future__ import annotations
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
errors: list[str] = []
EXCLUDED_PARTS = {'.git', 'bin', 'obj', '.pytest_cache', '__pycache__'}


def is_generated(path: Path) -> bool:
    return any(part in EXCLUDED_PARTS for part in path.relative_to(ROOT).parts)


def source_files(base: Path, pattern: str):
    return [path for path in base.rglob(pattern) if path.is_file() and not is_generated(path)]


required = [
    'InsightKeyHaven.sln',
    'src/InsightKeyHaven.App.Wpf/App.xaml',
    'src/InsightKeyHaven.App.Wpf/MainWindow.xaml',
    'src/InsightKeyHaven.App.Wpf/Views/CreateVaultView.xaml',
    'src/InsightKeyHaven.App.Wpf/Views/UnlockView.xaml',
    'src/InsightKeyHaven.App.Wpf/Views/DashboardView.xaml',
    'src/InsightKeyHaven.Security/Cryptography/AesGcmCipher.cs',
    'src/InsightKeyHaven.Security/Cryptography/Argon2idKeyDeriver.cs',
    'src/InsightKeyHaven.Security/Vault/VaultBootstrapService.cs',
    'src/InsightKeyHaven.Security/Vault/VaultMetadataValidator.cs',
    'src/InsightKeyHaven.Storage/VaultDatabaseInitializer.cs',
    'src/InsightKeyHaven.Storage/EncryptedItemRepository.cs',
]
for rel in required:
    if not (ROOT / rel).is_file():
        errors.append(f'Missing required file: {rel}')

# Obsolete prototype folders must not ship. Transient build/test caches are excluded
# from authored-source checks and are removed by scripts/Clean.ps1 before packaging.
for rel in ('Insight_KeyHaven_UI_Prototype_v2',):
    if (ROOT / rel).exists():
        errors.append(f'Obsolete artifact should not ship: {rel}')

# XML/XAML/csproj parsing. Generated bin/obj files are intentionally excluded.
xml_candidates: list[Path] = []
for pattern in ('**/*.xaml', '**/*.csproj'):
    xml_candidates.extend(path for path in ROOT.glob(pattern) if path.is_file() and not is_generated(path))
xml_candidates.extend([ROOT / 'Directory.Build.props', ROOT / 'Directory.Packages.props'])
for path in xml_candidates:
    if not path.exists():
        continue
    try:
        ET.parse(path)
    except Exception as exc:
        errors.append(f'XML parse failed: {path.relative_to(ROOT)}: {exc}')

# No network dependencies/API surface in authored source. SDK-generated GlobalUsings.g.cs is excluded.
network_patterns = [r'HttpClient', r'WebClient', r'HttpWebRequest', r'WebRequest\.Create', r'System\.Net\.Http']
for path in source_files(ROOT / 'src', '*.cs'):
    text = path.read_text(encoding='utf-8')
    for pat in network_patterns:
        if re.search(pat, text):
            errors.append(f'Network API found in {path.relative_to(ROOT)}: {pat}')

# No secret plaintext columns in the SQLite schema.
schema = (ROOT / 'src/InsightKeyHaven.Storage/VaultDatabaseInitializer.cs').read_text(encoding='utf-8')
for forbidden in ('Password TEXT', 'Serial TEXT', 'SecretValue TEXT', 'TotpSecret TEXT', 'RecoveryCodes TEXT'):
    if forbidden.lower() in schema.lower():
        errors.append(f'Forbidden plaintext SQLite column: {forbidden}')
for expected in ('EncryptedPayload BLOB', 'Nonce BLOB', 'Tag BLOB'):
    if expected not in schema:
        errors.append(f'Missing encrypted storage column: {expected}')

# Security primitives present in authored security source only.
security_text = '\n'.join(path.read_text(encoding='utf-8') for path in source_files(ROOT / 'src/InsightKeyHaven.Security', '*.cs'))
for expected in ('Argon2id', 'AesGcm', 'RandomNumberGenerator', 'CryptographicOperations.ZeroMemory'):
    if expected not in security_text:
        errors.append(f'Missing security primitive/reference: {expected}')

# RTL sidebar position: Dashboard grid must place the sidebar in physical right-hand Grid.Column=1.
xaml = (ROOT / 'src/InsightKeyHaven.App.Wpf/Views/DashboardView.xaml').read_text(encoding='utf-8')
if 'Grid.Column="1" Background="{StaticResource Brush.Sidebar}"' not in xaml:
    errors.append('Dashboard sidebar is not explicitly placed in physical right-hand Grid.Column=1.')
if 'FlowDirection="LeftToRight"' not in xaml or 'FlowDirection="RightToLeft"' not in xaml:
    errors.append('Dashboard must use an LTR physical grid with explicit RTL content/sidebar.')

# No TODO/FIXME placeholders in authored shipping source/tests.
for base in (ROOT / 'src', ROOT / 'tests'):
    for path in source_files(base, '*.*'):
        if path.suffix.lower() not in {'.cs', '.xaml', '.csproj'}:
            continue
        text = path.read_text(encoding='utf-8', errors='ignore')
        if re.search(r'\b(TODO|FIXME|TBD)\b', text, flags=re.I):
            errors.append(f'Placeholder marker in {path.relative_to(ROOT)}')

if errors:
    print('STATIC VERIFICATION: FAIL')
    for item in errors:
        print(' -', item)
    sys.exit(1)

source_cs_count = len(source_files(ROOT / 'src', '*.cs'))
xaml_count = len([path for path in ROOT.rglob('*.xaml') if path.is_file() and not is_generated(path)])
print('STATIC VERIFICATION: PASS')
print(f'Checked {source_cs_count} authored C# source files and {xaml_count} authored XAML files.')
