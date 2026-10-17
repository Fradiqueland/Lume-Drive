"""Build offline HTML and text indexes from the ten UTF-8 documentation sources."""
from pathlib import Path
import html

root = Path(__file__).resolve().parent
languages = [
    ('pt', 'Português (Portugal)', 'Idioma', 'Abre LEIA-ME.html ou ajuda/pt.txt.'),
    ('en', 'English', 'Language', 'Open LEIA-ME.html or ajuda/en.txt.'),
    ('es', 'Español', 'Idioma', 'Abre LEIA-ME.html o ajuda/es.txt.'),
    ('fr', 'Français', 'Langue', 'Ouvrez LEIA-ME.html ou ajuda/fr.txt.'),
    ('hi', 'हिन्दी', 'भाषा', 'LEIA-ME.html या ajuda/hi.txt खोलें।'),
    ('ar', 'العربية', 'اللغة', 'افتح LEIA-ME.html أو ajuda/ar.txt.'),
    ('zh', '简体中文', '语言', '打开 LEIA-ME.html 或 ajuda/zh.txt。'),
    ('bn', 'বাংলা', 'ভাষা', 'LEIA-ME.html অথবা ajuda/bn.txt খুলুন।'),
    ('ru', 'Русский', 'Язык', 'Откройте LEIA-ME.html или ajuda/ru.txt.'),
    ('id', 'Bahasa Indonesia', 'Bahasa', 'Buka LEIA-ME.html atau ajuda/id.txt.'),
]
index = ['Lume Drive 0.7.2', '']
options, articles = [], []
for code, name, label, instruction in languages:
    source = root / 'documentation' / (code + '.txt')
    text = source.read_text(encoding='utf-8-sig')
    assert '\ufffd' not in text and '512 MiB' in text and 'https://AntonioFradique.net' in text
    index.append(f'{code.upper()} — {name}\n{instruction}\n')
    options.append(f'<option value="{code}" data-label="{html.escape(label)}">{code.upper()} · {html.escape(name)}</option>')
    title, body = text.split('\n', 1)
    direction = 'rtl' if code == 'ar' else 'ltr'
    html_lang = {'pt': 'pt-PT', 'zh': 'zh-Hans'}.get(code, code)
    # Plain source text is escaped first; only the fixed author URL becomes an external link.
    content = html.escape(body).replace('https://AntonioFradique.net', '<a href="https://AntonioFradique.net" target="_blank" rel="noopener noreferrer">https://AntonioFradique.net</a>')
    articles.append(f'<article id="{code}" lang="{html_lang}" dir="{direction}"><h1>{html.escape(title)}</h1><a href="ajuda/{code}.txt" dir="ltr">TXT · {html.escape(name)}</a><div class="text">{content}</div></article>')

document = '''<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Lume Drive · PT EN ES FR HI AR ZH BN RU ID</title>
<style>
*{box-sizing:border-box}body{margin:0;background:#f6f7fb;color:#25283d;font:16px/1.65 "Segoe UI",system-ui,sans-serif}main{max-width:900px;margin:auto;padding:28px 22px}header{display:flex;align-items:center;justify-content:space-between;gap:20px;flex-wrap:wrap;border-bottom:1px solid #ddd9ed;padding-bottom:18px}.brand{font-weight:700;font-size:25px;color:#6954cf}label{display:inline-block;margin-inline-end:10px}select{font:inherit;padding:8px 12px;background:white;color:#25283d;border:1px solid #aaa2c5;border-radius:6px;max-width:100%}article{background:white;border:1px solid #e5e1ef;border-radius:12px;margin-top:24px;padding:24px}h1{font-size:24px;line-height:1.4;margin-top:0}.text{white-space:pre-wrap;overflow-wrap:anywhere;margin-top:18px}a{color:#5942bb}a:focus-visible,select:focus-visible{outline:3px solid #8c7af0;outline-offset:3px}[hidden]{display:none!important}@media print{header{display:none}body{background:white}article{border:none}}
</style></head><body><main><header><div class="brand" dir="ltr">Lume Drive</div><div><label for="language">Idioma / Language</label><select id="language" dir="ltr">OPTIONS</select></div></header>
ARTICLES
</main><script>
const picker=document.getElementById('language');
function show(code){const section=document.getElementById(code);if(!section)return;document.querySelectorAll('article').forEach(item=>item.hidden=item.id!==code);picker.value=code;document.documentElement.lang=section.lang;document.documentElement.dir=section.dir;document.querySelector('label').textContent=picker.selectedOptions[0].dataset.label;}
picker.addEventListener('change',()=>show(picker.value));
show('en');
</script></body></html>
'''.replace('OPTIONS', '\n'.join(options)).replace('ARTICLES', '\n'.join(articles))
(root / 'DISTRIBUTION-README.txt').write_text('\n'.join(index), encoding='utf-8-sig')
(root / 'DISTRIBUTION-README.html').write_text(document, encoding='utf-8')
print('Generated indexes for 10 languages; offline assets only.')
