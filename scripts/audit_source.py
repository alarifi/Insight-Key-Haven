from pathlib import Path
import hashlib, re, json
ROOT = Path(__file__).resolve().parents[1]
exts = {'.cs','.xaml','.csproj','.props','.json','.md','.ps1','.sln'}
excluded={'.git','bin','obj','.pytest_cache','__pycache__'}
excluded_files={'docs/SOURCE_AUDIT.json'}
files = [
    p for p in ROOT.rglob('*')
    if p.is_file()
    and p.suffix.lower() in exts
    and str(p.relative_to(ROOT)).replace('\\', '/') not in excluded_files
    and not any(part in excluded for part in p.relative_to(ROOT).parts)
]
report=[]
for p in sorted(files):
    data=p.read_bytes()
    text=data.decode('utf-8-sig', errors='replace')
    report.append({
        'file': str(p.relative_to(ROOT)),
        'lines': len(text.splitlines()),
        'bytes': len(data),
        'sha256': hashlib.sha256(data).hexdigest(),
        'todo_fixme': bool(re.search(r'\b(TODO|FIXME|TBD)\b', text, re.I)),
        'http_ref': bool(re.search(r'https?://', text, re.I)),
    })
print(json.dumps({'file_count':len(report),'files':report}, ensure_ascii=False, indent=2))
