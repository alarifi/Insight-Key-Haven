"""Focused hygiene/reference checks. Compiler/tests supply syntax and behavior evidence."""
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
EXCLUDED = {"bin", "obj", "node_modules", "__pycache__"}
SECRET_PATTERNS = {
    "private-key": r"-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----",
    "github-token": r"\b(?:gh[pousr]_[A-Za-z0-9]{30,}|github_pat_[A-Za-z0-9_]{40,})\b",
    "provider-token": r"\bsk-(?:proj-)?[A-Za-z0-9_-]{35,}\b",
    "aws-key": r"\bAKIA[0-9A-Z]{16}\b",
}
errors = []
count = 0
for base in (ROOT / "src", ROOT / "tests"):
    for path in sorted(base.rglob("*")):
        if not path.is_file() or EXCLUDED.intersection(path.relative_to(ROOT).parts):
            continue
        if path.suffix.lower() not in {".cs", ".xaml", ".csproj", ".json", ".js", ".cjs", ".html", ".css"}:
            continue
        count += 1
        text = path.read_text(encoding="utf-8-sig")
        for name, pattern in SECRET_PATTERNS.items():
            if re.search(pattern, text):
                errors.append(f"{name} pattern: {path.relative_to(ROOT)} (value omitted)")
        if path.suffix == ".csproj":
            for node in ET.fromstring(text).iter("ProjectReference"):
                target = path.parent / node.attrib["Include"].replace("\\", "/")
                if not target.exists():
                    errors.append(f"Missing ProjectReference: {path.relative_to(ROOT)}")
        if path.suffix == ".xaml":
            ET.fromstring(text)
            for image in re.findall(r'Source="/Assets/([^"?]+)"', text):
                if not (ROOT / "src/InsightKeyHaven.App.Wpf/Assets" / image).exists():
                    errors.append(f"Missing image {image}: {path.relative_to(ROOT)}")

for required in ("README.md", "README_AR.md", "SECURITY.md", "CONTRIBUTING.md", "global.json", "InsightKeyHaven.sln"):
    if not (ROOT / required).exists():
        errors.append(f"Missing repository document: {required}")

if errors:
    print("SOURCE HYGIENE: FAIL")
    print("\n".join(errors))
    sys.exit(1)
print(f"SOURCE HYGIENE: PASS ({count} source/test files; references/resources and selected credential patterns)")
print("This check does not prove absence of every secret or certify application security.")
