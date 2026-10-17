"""Update the ten release guides from their existing translations."""
from pathlib import Path
root = Path(__file__).resolve().parent
codes = 'pt en es fr hi ar zh bn ru id'.split()
rows = {r.split('|')[0]: r.split('|') for r in (root/'localization/rows.txt').read_text(encoding='utf-8-sig').splitlines() if r and not r.startswith('#')}
old = [
'Faz backup com a aplicação fechada e preserva data e as configurações ao atualizar.',
'Back up with the app closed and preserve data and configuration when updating.',
'Haz las copias de seguridad con la aplicación cerrada y conserva data y la configuración al actualizar.',
'Sauvegardez avec l’application fermée et préservez data et la configuration lors des mises à jour.',
'ऐप बंद करके बैकअप लें और अपडेट करते समय data तथा सेटिंग्स बचाकर रखें।',
'انسخ احتياطيًا والتطبيق مغلق، واحتفظ بـ data والإعدادات عند التحديث.',
'请关闭应用后备份，并在更新时保留 data 和配置。',
'অ্যাপ বন্ধ করে ব্যাকআপ নিন এবং আপডেটের সময় data ও কনফিগারেশন সংরক্ষণ করুন।',
'Создавайте резервные копии при закрытом приложении и сохраняйте data и настройки при обновлении.',
'Cadangkan saat aplikasi ditutup dan pertahankan data serta konfigurasi ketika memperbarui.',
]
updates = [
'Ao atualizar, fecha a aplicação e preserva a pasta data e as configurações. O Backup no menu guarda apenas a biblioteca local, sem contas nem configurações.',
'When updating, close the app and preserve the data folder and configuration. Backup in the menu saves only the local library, without accounts or settings.',
'Al actualizar, cierra la aplicación y conserva data y la configuración. La copia del menú guarda solo la biblioteca local, sin cuentas ni ajustes.',
'Lors des mises à jour, fermez l’application et préservez data et la configuration. La sauvegarde du menu contient uniquement la bibliothèque locale, sans comptes ni paramètres.',
'अपडेट के समय ऐप बंद करें और data फ़ोल्डर व सेटिंग्स बचाएँ। मेनू का बैकअप केवल स्थानीय लाइब्रेरी रखता है, खाते या सेटिंग्स नहीं।',
'عند التحديث، أغلق التطبيق واحتفظ بمجلد data والإعدادات. يحفظ النسخ الاحتياطي في القائمة المكتبة المحلية فقط، دون الحسابات أو الإعدادات.',
'更新时请关闭应用并保留 data 文件夹和配置。菜单中的备份仅保存本地资料库，不含账户或设置。',
'আপডেটের সময় অ্যাপ বন্ধ করে data ফোল্ডার ও সেটিংস সংরক্ষণ করুন। মেনুর ব্যাকআপে শুধু স্থানীয় লাইব্রেরি থাকে, অ্যাকাউন্ট বা সেটিংস নয়।',
'При обновлении закройте приложение и сохраните папку data и настройки. Копия из меню содержит только локальную библиотеку, без аккаунтов и настроек.',
'Saat memperbarui, tutup aplikasi dan pertahankan folder data serta konfigurasi. Cadangan dari menu hanya menyimpan pustaka lokal, tanpa akun atau pengaturan.',
]
notes = [
'O inglês é o idioma inicial nas novas instalações; uma escolha anterior é preservada. O backup é manual: escolhe Backup no menu, depois criar ou restaurar, e seleciona o ficheiro e a localização. Limite: 100 GiB de conteúdo e 10000 elementos no total da biblioteca restaurada. A restauração precisa de espaço livre para duas cópias do conteúdo. Para incluir ficheiros do Telegram, descarrega-os primeiro para a biblioteca. Se o canal não puder ser criado ou houver dúvida sobre uma tentativa anterior, escolhe um canal privado existente; a aplicação não repete automaticamente a criação.',
'English is the default for new installations; a saved language is preserved. Backup is manual: choose Backup in the menu, then create or restore, and select the file and location. Limit: 100 GiB of content and 10000 total items in the restored library. Restore needs free space for two copies of the content. Download Telegram files to the library first to include them. If channel creation fails or a previous attempt is uncertain, select an existing private channel; the app does not automatically repeat creation.',
'El inglés es el idioma inicial en nuevas instalaciones; se conserva el idioma guardado. La copia es manual: elige Copia de seguridad en el menú, crear o restaurar, y el archivo y ubicación. Límite: 100 GiB y 10000 elementos totales en la biblioteca restaurada. Restaurar requiere espacio para dos copias del contenido. Descarga primero los archivos de Telegram a la biblioteca para incluirlos. Si falla la creación del canal o un intento anterior es incierto, selecciona un canal privado existente; no se repite la creación automáticamente.',
'L’anglais est la langue initiale des nouvelles installations ; la langue enregistrée est conservée. La sauvegarde est manuelle : choisissez Sauvegarde, puis créer ou restaurer, et le fichier et son emplacement. Limite : 100 GiB de contenu et 10000 éléments au total dans la bibliothèque restaurée. La restauration nécessite l’espace pour deux copies du contenu. Téléchargez d’abord les fichiers Telegram dans la bibliothèque pour les inclure. Si la création du canal échoue ou reste incertaine, sélectionnez un canal privé existant ; la création n’est pas répétée automatiquement.',
'नई स्थापना में अंग्रेज़ी डिफ़ॉल्ट है; सहेजी गई भाषा बनी रहती है। बैकअप मैनुअल है: मेनू में बैकअप, फिर बनाएँ या बहाल करें चुनें और फ़ाइल व स्थान चुनें। सीमा: 100 GiB सामग्री और बहाल लाइब्रेरी में कुल 10000 आइटम। बहाली के लिए सामग्री की दो प्रतियों जितनी जगह चाहिए। Telegram फ़ाइलें शामिल करने के लिए पहले लाइब्रेरी में डाउनलोड करें। चैनल बनना विफल हो या पिछला प्रयास अनिश्चित हो, तो मौजूदा निजी चैनल चुनें; ऐप अपने आप दोबारा चैनल नहीं बनाता।',
'الإنجليزية هي اللغة الافتراضية للتثبيت الجديد؛ تُحفظ اللغة المختارة سابقًا. النسخ الاحتياطي يدوي: اختر النسخ الاحتياطي من القائمة ثم الإنشاء أو الاستعادة وحدد الملف والمكان. الحد: 100 GiB من المحتوى و10000 عنصر إجمالًا في المكتبة المستعادة. تتطلب الاستعادة مساحة لنسختين من المحتوى. نزّل ملفات Telegram إلى المكتبة أولًا لتضمينها. إذا فشل إنشاء القناة أو كانت نتيجة محاولة سابقة غير مؤكدة، اختر قناة خاصة موجودة؛ لا يكرر التطبيق الإنشاء تلقائيًا.',
'新安装默认使用英语，已保存的语言选择会保留。备份由你手动操作：在菜单中选择备份，再选择创建或恢复，并选择文件及保存位置。限制：100 GiB 内容，恢复后的资料库总计不超过 10000 个项目。恢复需要可容纳两份内容的空闲空间。若要包含 Telegram 文件，请先下载到资料库。若频道创建失败或此前操作结果不确定，请选择现有私密频道；应用不会自动重复创建。',
'নতুন ইনস্টলেশনে ইংরেজি ডিফল্ট; সেভ করা ভাষা বজায় থাকে। ব্যাকআপ ম্যানুয়াল: মেনু থেকে ব্যাকআপ, তারপর তৈরি বা পুনরুদ্ধার এবং ফাইল ও অবস্থান বেছে নিন। সীমা: 100 GiB সামগ্রী এবং পুনরুদ্ধার করা লাইব্রেরিতে মোট 10000 আইটেম। পুনরুদ্ধারের জন্য সামগ্রীর দুটি কপির সমান খালি জায়গা চাই। Telegram ফাইল অন্তর্ভুক্ত করতে আগে লাইব্রেরিতে ডাউনলোড করুন। চ্যানেল তৈরি ব্যর্থ বা আগের প্রচেষ্টার ফল অনিশ্চিত হলে বিদ্যমান ব্যক্তিগত চ্যানেল বেছে নিন; অ্যাপ নিজে আবার তৈরি করে না।',
'В новых установках по умолчанию используется английский; сохранённый язык не меняется. Копирование ручное: выберите в меню резервную копию, затем создание или восстановление и укажите файл и место. Ограничение: 100 GiB содержимого и 10000 элементов во всей восстановленной библиотеке. Для восстановления нужно место для двух копий содержимого. Сначала скачайте файлы Telegram в библиотеку, чтобы включить их в копию. Если создание канала не удалось или результат предыдущей попытки неизвестен, выберите существующий частный канал; приложение не повторяет создание автоматически.',
'Bahasa Inggris menjadi bawaan instalasi baru; pilihan bahasa tersimpan dipertahankan. Cadangan dibuat manual: pilih Cadangan di menu, lalu buat atau pulihkan, dan pilih berkas serta lokasinya. Batas: 100 GiB konten dan total 10000 item di pustaka hasil pemulihan. Pemulihan memerlukan ruang untuk dua salinan konten. Unduh berkas Telegram ke pustaka terlebih dahulu untuk menyertakannya. Jika pembuatan kanal gagal atau hasil sebelumnya tidak pasti, pilih kanal privat yang ada; aplikasi tidak mengulangi pembuatan secara otomatis.',
]
channel = 'Se não houver destino guardado, a aplicação procura ou cria um canal privado Lume Drive após autenticação. Podes escolher outro canal privado.'
for i,code in enumerate(codes):
    p = root/'documentation'/f'{code}.txt'
    s = p.read_text(encoding='utf-8-sig').replace('0.3.1','0.4.0')
    assert old[i] in s
    s = s.replace(old[i],updates[i])
    lines = s.splitlines()
    index = next(n for n,line in enumerate(lines) if line.startswith('4. '))
    lines[index] = '4. '+rows[channel][i]
    s = '\n'.join(lines)+'\n\n'+rows['Backup local'][i].upper()+'\n'
    for key in ['Cria uma cópia quando quiseres e escolhe onde guardar. Não há backups automáticos.','Inclui os ficheiros da biblioteca local, as pastas, os favoritos, o arquivo e o lixo. Não inclui sessões Telegram nem ficheiros que existam apenas no canal. O ZIP não é encriptado.','Restaurar numa nova pasta? Os ficheiros atuais e as contas Telegram serão preservados.']:
        s += rows[key][i]+'\n\n'
    p.write_text(s+notes[i]+'\n',encoding='utf-8-sig')
print('Updated ten release guides.')
