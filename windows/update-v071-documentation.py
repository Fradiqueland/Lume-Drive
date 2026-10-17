from pathlib import Path
import json
root=Path(__file__).resolve().parent
row='Adicionar conta Telegram|Add Telegram account|Añadir cuenta de Telegram|Ajouter un compte Telegram|Telegram खाता जोड़ें|إضافة حساب Telegram|添加 Telegram 账户|Telegram অ্যাকাউন্ট যোগ করুন|Добавить аккаунт Telegram|Tambah akun Telegram'.split('|')
for name in ('rows.txt','translations.tsv'):
    path=root/'localization'/name;text=path.read_text(encoding='utf-8-sig')
    if row[0] not in {s.split('\t')[0] for s in text.splitlines()}:text=text.rstrip()+'\n'+'\t'.join(row)+'\n'
    path.write_text(text,encoding='utf-8')
notes={
'pt':'0.7.1: O menu + Novo inclui Adicionar conta Telegram e abre diretamente o formulário de telefone, sem ligação automática. O tema escuro é o predefinido nas novas utilizações; uma escolha de tema já guardada é preservada.',
'en':'0.7.1: The + New menu includes Add Telegram account and opens the phone form directly, without connecting automatically. Dark is the default theme for new profiles; an existing saved theme choice is preserved.',
'es':'0.7.1: El menú + Nuevo incluye Añadir cuenta de Telegram y abre el formulario de teléfono sin conexión automática. El tema oscuro es el predeterminado para perfiles nuevos; se conserva una elección de tema guardada.',
'fr':'0.7.1 : Le menu + Nouveau inclut Ajouter un compte Telegram et ouvre le formulaire de téléphone sans connexion automatique. Le thème sombre est le choix initial des nouveaux profils ; un choix enregistré est conservé.',
'hi':'0.7.1: + नया मेनू में Telegram खाता जोड़ें विकल्प सीधे फ़ोन फ़ॉर्म खोलता है, बिना अपने-आप कनेक्ट हुए। नए प्रोफ़ाइल में गहरा थीम डिफ़ॉल्ट है; पहले से सहेजा गया थीम बना रहता है।',
'ar':'0.7.1: تتضمن قائمة + جديد إضافة حساب Telegram وتفتح نموذج الهاتف مباشرة دون اتصال تلقائي. المظهر الداكن هو الافتراضي للملفات الشخصية الجديدة؛ يُحفظ اختيار المظهر السابق.',
'zh':'0.7.1：+ 新建菜单包含添加 Telegram 账户，直接打开手机号表单，不会自动连接。新配置默认使用深色主题；保留已有的主题选择。',
'bn':'0.7.1: + নতুন মেনুতে Telegram অ্যাকাউন্ট যোগ করুন সরাসরি ফোনের ফর্ম খোলে, স্বয়ংক্রিয় সংযোগ ছাড়াই। নতুন প্রোফাইলে গাঢ় থিম ডিফল্ট; আগের সংরক্ষিত থিম বজায় থাকে।',
'ru':'0.7.1: Меню + Создать содержит пункт Добавить аккаунт Telegram и открывает форму телефона без автоматического подключения. Для новых профилей по умолчанию используется тёмная тема; сохранённый выбор сохраняется.',
'id':'0.7.1: Menu + Baru menyertakan Tambah akun Telegram dan langsung membuka formulir telepon tanpa koneksi otomatis. Tema gelap menjadi bawaan untuk profil baru; pilihan tema yang sudah tersimpan tetap dipertahankan.'}
for code,note in notes.items():
    path=root/'documentation'/(code+'.txt');text=path.read_text(encoding='utf-8-sig');title,body=text.split('\n',1);path.write_text(title.replace('0.7.0','0.7.1')+'\n\n'+note+'\n'+body,encoding='utf-8')
for name in ('generate-documentation.py','telegram/adapter.cjs','telegram/test/adapter.test.cjs','src/SettingsWindow.cs'):
    path=root/name;path.write_text(path.read_text(encoding='utf-8-sig').replace('0.7.0','0.7.1'),encoding='utf-8')
for name in ('package.json','package-lock.json'):
    path=root/'telegram'/name;value=json.loads(path.read_text(encoding='utf-8-sig'));value['version']='0.7.1'
    if 'packages' in value:value['packages']['']['version']='0.7.1'
    path.write_text(json.dumps(value,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
path=root/'README.md';path.write_text('## Interface 0.7.1\n\n'+notes['pt']+'\n\n'+path.read_text(encoding='utf-8-sig'),encoding='utf-8')
