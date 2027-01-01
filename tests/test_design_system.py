from pathlib import Path
import json, csv
from PIL import Image

ROOT=Path(__file__).resolve().parents[1]
REQUIRED_ICONS=[
'dashboard','web','application','license','serial','document','note','secret','favorite','security','import','export','backup','restore','trash','settings','lock','unlock','search','add','edit','delete','copy','reveal','hide','launch','folder','tag','device','email','user','password','totp','attachment','history','warning','check','more','browser','android'
]
SIZES=[16,20,24,32,48,64,128,256]

def test_required_files_exist():
    for rel in ['design-system.html','design-system.css','tokens.json','DESIGN_SYSTEM_SPEC_AR.md','ICON_MANIFEST.csv','icon-sheet.svg','icon-sheet.png','README.txt']:
        assert (ROOT/rel).exists(), rel

def test_tokens_have_required_groups():
    data=json.loads((ROOT/'tokens.json').read_text(encoding='utf-8'))
    for key in ['colors','typography','spacing','radius','controls','motion','breakpoints']:
        assert key in data, key
    assert data['colors']['primary']=='#4F7CFF'
    assert data['colors']['background']=='#0B1020'

def test_all_svg_icons_exist():
    for name in REQUIRED_ICONS:
        p=ROOT/'icons'/'svg'/f'{name}.svg'
        assert p.exists(), name
        txt=p.read_text(encoding='utf-8')
        assert '<svg' in txt and 'viewBox="0 0 24 24"' in txt

def test_all_png_sizes_are_transparent_and_correct():
    for size in SIZES:
        for name in REQUIRED_ICONS:
            p=ROOT/'icons'/'png'/str(size)/f'{name}.png'
            assert p.exists(), f'{size}/{name}'
            im=Image.open(p)
            assert im.size==(size,size), (p, im.size)
            assert im.mode=='RGBA', (p, im.mode)
            assert im.getextrema()[3][0] == 0, f'no transparent pixels: {p}'

def test_icon_manifest_matches_icons():
    rows=list(csv.DictReader((ROOT/'ICON_MANIFEST.csv').open(encoding='utf-8-sig')))
    assert {r['id'] for r in rows}==set(REQUIRED_ICONS)

def test_html_is_offline_and_documents_states():
    html=(ROOT/'design-system.html').read_text(encoding='utf-8')
    assert 'http://' not in html and 'https://' not in html
    for text in ['Default','Hover','Focus','Selected','Disabled','Loading','Error','Success','RTL','125%','150%']:
        assert text in html, text

def test_css_has_interaction_states():
    css=(ROOT/'design-system.css').read_text(encoding='utf-8')
    for selector in [':hover',':focus-visible',':disabled','.is-loading','.is-error','.is-success','.is-selected']:
        assert selector in css, selector
