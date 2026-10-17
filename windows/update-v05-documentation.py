from pathlib import Path

root = Path(__file__).resolve().parent
sections = {
'pt': '''VISUALIZAR, GUARDAR E PARTILHAR
Na lista do canal, seleciona um ficheiro e escolhe Visualizar / reproduzir. Primeiro é descarregada e verificada uma cópia temporária completa; não é streaming nem uma importação para a biblioteca. A cópia é apagada ao fechar o visualizador ou no fim da reprodução. Após uma interrupção da aplicação, a limpeza é repetida no arranque seguinte. Se um ficheiro estiver bloqueado, aparece um aviso e a limpeza será tentada novamente.
Guardar cópia permite escolher um local permanente. Essa cópia e os ficheiros guardados na biblioteca não são apagados ao fechar. Um ficheiro existente não é substituído: escolhe outro nome.
Suporta imagens até 20 MiB, PDF até 32 MiB, texto simples (primeiros 200000 caracteres) e áudio/vídeo compatível com os codecs deste Windows. O limite geral continua a ser 512 MiB por ficheiro. Outros formatos podem ser guardados, mas não abertos dentro da aplicação. HTML e código são apresentados como texto, sem execução.
Partilhar no Telegram mostra até 200 conversas e pede confirmação do destinatário. O Telegram envia uma cópia sem download local. As permissões do canal e do destinatário podem impedir a partilha. Se o resultado for incerto, verifica a conversa antes de repetir; a aplicação não reenvia automaticamente. Copiar ligação cria uma ligação à mensagem que só funciona para quem tem acesso ao canal privado.''',
'en': '''VIEW, SAVE AND SHARE
Select a file in the channel list and choose View / play. A complete temporary copy is downloaded and verified first; this is not streaming or an import into the library. The copy is deleted when the viewer closes or playback ends. After an app interruption, cleanup runs again at the next launch. A locked file produces a warning and cleanup will be retried.
Save copy lets you choose a permanent location. That copy and files saved to the library are kept when you close the viewer. Existing files are not overwritten: choose another name.
Supports images up to 20 MiB, PDF up to 32 MiB, plain text (first 200000 characters) and audio/video supported by this Windows installation's codecs. The overall limit remains 512 MiB per file. Other formats can be saved but cannot be opened inside the app. HTML and code are shown as text without execution.
Share on Telegram shows up to 200 chats and asks you to confirm the recipient. Telegram sends a copy without a local download. Channel and recipient permissions may prevent sharing. If delivery is uncertain, check the chat before retrying; the app does not resend automatically. Copy link creates a message link that only works for people with access to the private channel.''',
'es': '''VER, GUARDAR Y COMPARTIR
Selecciona un archivo en la lista del canal y elige Ver / reproducir. Primero se descarga y verifica una copia temporal completa; no es streaming ni una importación a la biblioteca. La copia se elimina al cerrar el visor o terminar la reproducción. Tras una interrupción, la limpieza se repite en el siguiente inicio. Si el archivo está bloqueado, aparece un aviso y se volverá a intentar.
Guardar copia permite elegir una ubicación permanente. Esa copia y los archivos guardados en la biblioteca se conservan al cerrar. No se sobrescriben archivos existentes: elige otro nombre.
Admite imágenes de hasta 20 MiB, PDF de hasta 32 MiB, texto simple (primeros 200000 caracteres) y audio/vídeo compatible con los códecs de este Windows. El límite general sigue siendo 512 MiB por archivo. Otros formatos pueden guardarse, pero no abrirse dentro de la aplicación. HTML y código se muestran como texto, sin ejecutarse.
Compartir en Telegram muestra hasta 200 conversaciones y pide confirmar el destinatario. Telegram envía una copia sin descarga local. Los permisos del canal y del destinatario pueden impedirlo. Si el resultado es incierto, comprueba la conversación antes de repetir; no hay reenvío automático. Copiar enlace crea un enlace al mensaje que solo funciona para quienes tienen acceso al canal privado.''',
'fr': '''AFFICHER, ENREGISTRER ET PARTAGER
Sélectionnez un fichier dans la liste du canal puis Afficher / lire. Une copie temporaire complète est d’abord téléchargée et vérifiée ; il ne s’agit ni de streaming ni d’un import dans la bibliothèque. Elle est supprimée à la fermeture du lecteur ou à la fin de la lecture. Après une interruption, le nettoyage reprend au prochain démarrage. Un fichier verrouillé déclenche un avertissement et une nouvelle tentative de nettoyage.
Enregistrer une copie permet de choisir un emplacement permanent. Cette copie et les fichiers enregistrés dans la bibliothèque sont conservés à la fermeture. Les fichiers existants ne sont pas remplacés : choisissez un autre nom.
Images jusqu’à 20 MiB, PDF jusqu’à 32 MiB, texte brut (200000 premiers caractères) et audio/vidéo pris en charge par les codecs de ce Windows. La limite générale reste de 512 MiB par fichier. Les autres formats peuvent être enregistrés mais pas ouverts dans l’application. HTML et code sont affichés comme texte sans être exécutés.
Partager sur Telegram affiche jusqu’à 200 conversations et demande de confirmer le destinataire. Telegram envoie une copie sans téléchargement local. Les autorisations du canal et du destinataire peuvent empêcher le partage. Si le résultat est incertain, vérifiez la conversation avant de réessayer ; aucun renvoi automatique. Copier le lien crée un lien vers le message, accessible uniquement aux personnes ayant accès au canal privé.''',
'hi': '''देखें, सहेजें और साझा करें
चैनल की सूची में फ़ाइल चुनें और देखें / चलाएँ चुनें। पहले पूरी अस्थायी कॉपी डाउनलोड और सत्यापित होती है; यह स्ट्रीमिंग या लाइब्रेरी में आयात नहीं है। व्यूअर बंद होने या प्लेबैक समाप्त होने पर कॉपी मिटा दी जाती है। ऐप बीच में बंद होने पर अगले आरंभ में सफ़ाई फिर होती है। फ़ाइल लॉक होने पर चेतावनी दिखती है और सफ़ाई दोबारा आज़माई जाती है।
कॉपी सहेजें से स्थायी स्थान चुन सकते हैं। वह कॉपी और लाइब्रेरी में सहेजी फ़ाइलें बंद करने पर बनी रहती हैं। मौजूदा फ़ाइल बदली नहीं जाती: दूसरा नाम चुनें।
20 MiB तक की छवियाँ, 32 MiB तक के PDF, सादा पाठ (पहले 200000 अक्षर), और इस Windows के कोडेक द्वारा समर्थित ऑडियो/वीडियो खुलते हैं। कुल सीमा प्रति फ़ाइल 512 MiB है। अन्य प्रारूप सहेजे जा सकते हैं लेकिन ऐप में खोले नहीं जा सकते। HTML और कोड केवल पाठ के रूप में दिखते हैं, चलते नहीं हैं।
Telegram पर साझा करें में अधिकतम 200 चैट दिखती हैं और प्राप्तकर्ता की पुष्टि माँगी जाती है। Telegram स्थानीय डाउनलोड के बिना कॉपी भेजता है। चैनल या प्राप्तकर्ता की अनुमति साझा करना रोक सकती है। परिणाम अनिश्चित हो तो दोबारा भेजने से पहले चैट जाँचें; ऐप स्वतः दोबारा नहीं भेजता। लिंक कॉपी करें का संदेश लिंक केवल निजी चैनल की पहुँच रखने वालों के लिए काम करता है।''',
'ar': '''العرض والحفظ والمشاركة
اختر ملفًا من قائمة القناة ثم عرض / تشغيل. تُنزّل نسخة مؤقتة كاملة ويُتحقق منها أولًا؛ هذه ليست بثًا مباشرًا ولا استيرادًا إلى المكتبة. تُحذف النسخة عند إغلاق العارض أو انتهاء التشغيل. بعد توقف التطبيق بشكل غير متوقع، تُعاد محاولة التنظيف عند التشغيل التالي. إذا كان الملف مقفلًا، يظهر تنبيه وتُعاد محاولة حذفه.
حفظ نسخة يتيح اختيار مكان دائم. تبقى هذه النسخة والملفات المحفوظة في المكتبة بعد الإغلاق. لا تُستبدل الملفات الموجودة: اختر اسمًا آخر.
يدعم الصور حتى 20 MiB، وPDF حتى 32 MiB، والنص العادي (أول 200000 حرف)، والصوت والفيديو المدعومين ببرامج الترميز في Windows لديك. يبقى الحد العام 512 MiB لكل ملف. يمكن حفظ التنسيقات الأخرى ولكن لا يمكن فتحها داخل التطبيق. يُعرض HTML والكود كنص دون تنفيذ.
المشاركة على Telegram تعرض حتى 200 محادثة وتطلب تأكيد المستلم. يرسل Telegram نسخة دون تنزيل محلي. قد تمنع أذونات القناة أو المستلم المشاركة. إذا كانت النتيجة غير مؤكدة، تحقق من المحادثة قبل إعادة المحاولة؛ لا يعيد التطبيق الإرسال تلقائيًا. نسخ الرابط ينشئ رابطًا للرسالة يعمل فقط لمن لديهم وصول إلى القناة الخاصة.''',
'zh': '''查看、保存与分享
在频道列表中选择文件，然后选择“查看 / 播放”。应用会先下载并校验完整的临时副本；这不是流式播放，也不会导入本地文件库。关闭查看器或播放结束时，临时副本会被删除。如果应用意外中断，下次启动时会再次清理。文件被占用时会显示提示，并重试清理。
“保存副本”可选择永久保存位置。该副本和已存入文件库的文件在关闭后仍会保留。不会覆盖现有文件，请另选名称。
支持最大 20 MiB 的图片、最大 32 MiB 的 PDF、纯文本（前 200000 个字符），以及当前 Windows 编解码器支持的音视频。每个文件的总限制仍为 512 MiB。其他格式可以保存，但无法在应用内打开。HTML 和代码只作为文本显示，不会执行。
“在 Telegram 分享”最多显示 200 个会话，并要求确认接收者。Telegram 会发送副本，无需本地下载。频道或接收者的权限可能阻止分享。如果发送结果不确定，请先检查目标会话再重试；应用不会自动重发。“复制链接”生成的消息链接仅对有权访问该私密频道的人有效。''',
'bn': '''দেখুন, সংরক্ষণ করুন ও শেয়ার করুন
চ্যানেলের তালিকা থেকে ফাইল বেছে দেখুন / চালান নির্বাচন করুন। প্রথমে সম্পূর্ণ অস্থায়ী কপি ডাউনলোড ও যাচাই হয়; এটি স্ট্রিমিং বা লাইব্রেরিতে আমদানি নয়। ভিউয়ার বন্ধ হলে বা প্লেব্যাক শেষ হলে কপি মুছে যায়। অ্যাপ হঠাৎ বন্ধ হলে পরের বার চালুর সময় আবার পরিষ্কার করা হয়। ফাইল লক থাকলে সতর্কতা দেখায় এবং পরিষ্কারের চেষ্টা আবার করা হবে।
কপি সংরক্ষণ থেকে স্থায়ী স্থান বেছে নিতে পারেন। সেই কপি ও লাইব্রেরিতে সংরক্ষিত ফাইল বন্ধ করার পরও থাকে। বিদ্যমান ফাইল বদলানো হয় না: অন্য নাম বেছে নিন।
20 MiB পর্যন্ত ছবি, 32 MiB পর্যন্ত PDF, সাধারণ লেখা (প্রথম 200000 অক্ষর), এবং এই Windows-এর কোডেক সমর্থিত অডিও/ভিডিও খোলা যায়। সাধারণ সীমা প্রতি ফাইল 512 MiB। অন্য ফরম্যাট সংরক্ষণ করা যায়, কিন্তু অ্যাপের ভেতর খোলা যায় না। HTML ও কোড শুধু লেখা হিসেবে দেখানো হয়, চালানো হয় না।
Telegram-এ শেয়ার সর্বোচ্চ 200 কথোপকথন দেখায় এবং প্রাপকের নিশ্চিতকরণ চায়। Telegram স্থানীয় ডাউনলোড ছাড়াই কপি পাঠায়। চ্যানেল বা প্রাপকের অনুমতি শেয়ার আটকাতে পারে। ফল অনিশ্চিত হলে আবার পাঠানোর আগে কথোপকথন দেখুন; অ্যাপ নিজে থেকে আবার পাঠায় না। লিংক কপি করলে পাওয়া বার্তার লিংক শুধু ব্যক্তিগত চ্যানেলের অনুমতিপ্রাপ্তদের জন্য কাজ করে।''',
'ru': '''ПРОСМОТР, СОХРАНЕНИЕ И ОТПРАВКА
Выберите файл в списке канала и нажмите «Просмотр / воспроизведение». Сначала загружается и проверяется полная временная копия; это не потоковое воспроизведение и не импорт в библиотеку. Копия удаляется при закрытии окна просмотра или завершении воспроизведения. После прерывания приложения очистка повторяется при следующем запуске. Если файл заблокирован, появится предупреждение и очистка будет повторена.
«Сохранить копию» позволяет выбрать постоянное место. Эта копия и файлы в библиотеке сохраняются после закрытия. Существующие файлы не перезаписываются: выберите другое имя.
Поддерживаются изображения до 20 MiB, PDF до 32 MiB, обычный текст (первые 200000 символов) и аудио/видео с кодеками, доступными в этой Windows. Общий предел остаётся 512 MiB на файл. Другие форматы можно сохранить, но нельзя открыть в приложении. HTML и код показываются как текст без выполнения.
«Поделиться в Telegram» показывает до 200 чатов и запрашивает подтверждение получателя. Telegram отправляет копию без локальной загрузки. Разрешения канала и получателя могут запретить отправку. Если результат неизвестен, проверьте чат перед повтором; автоматической повторной отправки нет. «Копировать ссылку» создаёт ссылку на сообщение, доступную только участникам с доступом к приватному каналу.''',
'id': '''LIHAT, SIMPAN, DAN BAGIKAN
Pilih file dalam daftar kanal lalu Lihat / putar. Salinan sementara lengkap diunduh dan diverifikasi terlebih dahulu; ini bukan streaming atau impor ke pustaka. Salinan dihapus saat penampil ditutup atau pemutaran selesai. Jika aplikasi terhenti, pembersihan diulang pada peluncuran berikutnya. Jika file terkunci, muncul peringatan dan pembersihan akan dicoba lagi.
Simpan salinan memungkinkan Anda memilih lokasi permanen. Salinan itu dan file yang disimpan di pustaka tetap ada setelah ditutup. File yang sudah ada tidak ditimpa: pilih nama lain.
Mendukung gambar hingga 20 MiB, PDF hingga 32 MiB, teks biasa (200000 karakter pertama), dan audio/video yang didukung codec Windows ini. Batas umum tetap 512 MiB per file. Format lain dapat disimpan tetapi tidak dapat dibuka di dalam aplikasi. HTML dan kode ditampilkan sebagai teks tanpa dijalankan.
Bagikan di Telegram menampilkan hingga 200 percakapan dan meminta konfirmasi penerima. Telegram mengirim salinan tanpa unduhan lokal. Izin kanal dan penerima dapat mencegah pembagian. Jika hasilnya tidak pasti, periksa percakapan sebelum mencoba lagi; aplikasi tidak mengirim ulang secara otomatis. Salin tautan membuat tautan pesan yang hanya berfungsi bagi orang yang memiliki akses ke kanal privat.'''
}
for code, section in sections.items():
    path = root / 'documentation' / (code + '.txt')
    text = path.read_text(encoding='utf-8-sig').replace('0.4.1', '0.5.0')
    heading = section.split('\n', 1)[0]
    if heading in text:
        text = text.split(heading, 1)[0]
    path.write_text(text.rstrip() + '\n\n' + section + '\n', encoding='utf-8')
print('Updated preview and sharing guides in 10 languages.')
