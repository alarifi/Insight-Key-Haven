from pathlib import Path
from pygments import lex
from pygments.lexers.dotnet import CSharpLexer
from pygments.token import Token
import re, sys, json

ROOT = Path(__file__).resolve().parents[1]
errors=[]
results=[]
EXCLUDED_PARTS={'.git','bin','obj','.pytest_cache','__pycache__'}

def authored(path: Path) -> bool:
    return not any(part in EXCLUDED_PARTS for part in path.relative_to(ROOT).parts)

# Rough syntax structure check using C# lexer: ignore comments/strings, balance (),[],{}
pairs={')':'(',']':'[','}':'{'}
opens=set(pairs.values())
for path in [p for p in sorted((ROOT/'src').rglob('*.cs')) + sorted((ROOT/'tests').rglob('*.cs')) if authored(p)]:
    text=path.read_text(encoding='utf-8')
    stack=[]
    token_errors=[]
    for tok, value in lex(text, CSharpLexer()):
        if tok in Token.Comment or tok in Token.Literal.String or tok in Token.Literal.Char:
            continue
        for ch in value:
            if ch in opens: stack.append(ch)
            elif ch in pairs:
                if not stack or stack[-1]!=pairs[ch]:
                    token_errors.append(f'unmatched {ch}')
                else: stack.pop()
    if stack: token_errors.append(f'unclosed delimiters: {stack[-10:]}')
    if token_errors:
        errors.append(f'{path.relative_to(ROOT)}: ' + '; '.join(token_errors))
    results.append((str(path.relative_to(ROOT)), len(text.splitlines())))

# Ensure all XAML image resources exist (pack URI /Assets/...)
for xaml in [p for p in (ROOT/'src/InsightKeyHaven.App.Wpf').rglob('*.xaml') if authored(p)]:
    text=xaml.read_text(encoding='utf-8')
    for m in re.finditer(r'Source="/Assets/([^"]+)"', text):
        rel='Assets/'+m.group(1)
        if not (ROOT/'src/InsightKeyHaven.App.Wpf'/rel).exists():
            errors.append(f'Missing XAML image asset: {rel} referenced by {xaml.relative_to(ROOT)}')

# Project references must resolve
for proj in [p for p in ROOT.rglob('*.csproj') if authored(p)]:
    text=proj.read_text(encoding='utf-8')
    for m in re.finditer(r'<ProjectReference Include="([^"]+)"', text):
        ref=(proj.parent / m.group(1).replace('\\','/')).resolve()
        if not ref.exists(): errors.append(f'Broken ProjectReference from {proj.relative_to(ROOT)} -> {m.group(1)}')

# Explicit test safety expectations
security_tests='\n'.join(p.read_text(encoding='utf-8') for p in (ROOT/'tests/InsightKeyHaven.Security.Tests').rglob('*.cs'))
for phrase in ['WrongKey','CiphertextTamper','TagTamper','UniqueNonce','WrongPassword','TamperedWrappedKey','DoesNotPersistMasterPassword','LockRemovesAccessibleVaultKey','ExcessiveArgonMemory','UnexpectedAlgorithm']:
    if phrase not in security_tests:
        errors.append(f'Missing expected security test marker: {phrase}')

# Metadata validation must happen before untrusted KDF parameters are used.
bootstrap=(ROOT/'src/InsightKeyHaven.Security/Vault/VaultBootstrapService.cs').read_text(encoding='utf-8')
if 'VaultMetadataValidator.Validate(metadata);' not in bootstrap:
    errors.append('Vault metadata is not validated before unlock KDF use.')

# Scan shipping text for obvious placeholder/demo secrets only.
# Real user secret markers are intentionally NOT embedded in this repository or audit script.
placeholder_secret_patterns = [
    r'(?i)password\s*[:=]\s*(password|changeme|secret123)',
    r'(?i)api[_ -]?key\s*[:=]\s*(test|demo|sample)',
]
for path in ROOT.rglob('*'):
    if not path.is_file() or not authored(path) or path.suffix.lower() not in {'.cs','.xaml','.xml','.json','.props','.csproj','.md','.ps1','.sln','.txt'}:
        continue
    text=path.read_text(encoding='utf-8-sig', errors='replace')
    for pattern in placeholder_secret_patterns:
        if re.search(pattern, text):
            errors.append(f'Placeholder/demo secret pattern found in {path.relative_to(ROOT)}: {pattern}')

if errors:
    print('DEEP STATIC AUDIT: FAIL')
    for e in errors: print(' -',e)
    sys.exit(1)

print('DEEP STATIC AUDIT: PASS')
print(f'C# files lexer-checked: {len(results)}')
print(f'C# source/test lines scanned: {sum(n for _,n in results)}')
