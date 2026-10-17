from pathlib import Path
import json
root=Path(__file__).resolve().parent
for name in ('rows.txt','translations.tsv'):
    path=root/'localization'/name
    rows=path.read_text(encoding='utf-8-sig').splitlines()
    keys={line.split('\t')[0] for line in rows}
    for line in (root/'localization/progress-rows.txt').read_text(encoding='utf-8').splitlines():
        values=line.split('|')
        assert len(values)==10
        if values[0] not in keys:
            rows.append('\t'.join(values));keys.add(values[0])
    path.write_text('\n'.join(rows)+'\n',encoding='utf-8')
progress={
'pt':'PROGRESSO DO ENVIO\nDurante o upload, a barra mostra a percentagem e os bytes enviados do ficheiro atual. Uma segunda barra mostra o progresso total dos ficheiros selecionados. A preparação e a confirmação no Telegram têm estados próprios. O total só chega a 100% depois de todos os envios serem confirmados; se houver uma interrupção, verifica o estado antes de repetir.',
'en':'UPLOAD PROGRESS\nDuring upload, a bar shows the current file’s percentage and bytes sent. A second bar shows overall progress for the selected files. Preparation and confirmation with Telegram have separate states. The total reaches 100% only after all uploads are confirmed; if interrupted, check their status before retrying.',
'es':'PROGRESO DEL ENVÍO\nDurante el envío, una barra muestra el porcentaje y los bytes enviados del archivo actual. Otra barra muestra el progreso total de los archivos seleccionados. La preparación y la confirmación con Telegram tienen estados propios. El total solo llega al 100% cuando se confirman todos los envíos; si se interrumpe, comprueba el estado antes de repetir.',
'fr':'PROGRESSION DE L’ENVOI\nUne barre affiche le pourcentage et les octets envoyés du fichier actuel. Une seconde affiche la progression globale des fichiers sélectionnés. La préparation et la confirmation avec Telegram ont des états distincts. Le total atteint 100 % après confirmation de tous les envois ; en cas d’interruption, vérifiez leur état avant de réessayer.',
'hi':'अपलोड की प्रगति\nअपलोड के दौरान एक पट्टी वर्तमान फ़ाइल का प्रतिशत और भेजे गए बाइट दिखाती है। दूसरी पट्टी चुनी गई फ़ाइलों की कुल प्रगति दिखाती है। तैयारी और Telegram से पुष्टि की अलग स्थितियाँ हैं। सभी अपलोड की पुष्टि के बाद ही कुल प्रगति 100% होती है। अपलोड रुकने पर दोबारा कोशिश से पहले स्थिति जाँचें।',
'ar':'تقدم الإرسال\nأثناء الإرسال، يعرض شريط النسبة المئوية والبايتات المرسلة للملف الحالي. يعرض شريط ثانٍ التقدم الإجمالي للملفات المحددة. للتجهيز والتأكيد مع Telegram حالتان منفصلتان. لا يصل الإجمالي إلى 100% إلا بعد تأكيد جميع عمليات الإرسال. عند التوقف، تحقق من الحالة قبل إعادة المحاولة.',
'zh':'上传进度\n上传时，进度条显示当前文件的百分比和已发送字节数。第二条进度条显示所选文件的总进度。准备和 Telegram 确认各有独立状态。仅当所有上传均已确认后，总进度才达到 100%。若上传中断，请先检查状态再重试。',
'bn':'আপলোডের অগ্রগতি\nআপলোডের সময় একটি বার বর্তমান ফাইলের শতাংশ ও পাঠানো বাইট দেখায়। দ্বিতীয় বার নির্বাচিত ফাইলগুলির মোট অগ্রগতি দেখায়। প্রস্তুতি ও Telegram-এর নিশ্চিতকরণের পৃথক অবস্থা আছে। সব আপলোড নিশ্চিত হলে তবেই মোট অগ্রগতি 100% হয়। আপলোড বন্ধ হলে আবার চেষ্টা করার আগে অবস্থা দেখুন।',
'ru':'ХОД ОТПРАВКИ\nВо время отправки индикатор показывает процент и количество отправленных байтов текущего файла. Второй индикатор показывает общий прогресс выбранных файлов. Подготовка и подтверждение в Telegram имеют отдельные состояния. Общий прогресс достигает 100% только после подтверждения всех отправок. При прерывании проверьте состояние перед повтором.',
'id':'PROGRES UNGGAHAN\nSaat mengunggah, satu bilah menunjukkan persentase dan byte terkirim untuk file saat ini. Bilah kedua menunjukkan progres keseluruhan file yang dipilih. Persiapan dan konfirmasi Telegram memiliki status tersendiri. Total mencapai 100% hanya setelah semua unggahan dikonfirmasi. Jika terhenti, periksa status sebelum mencoba lagi.'
}
for code,section in progress.items():
    path=root/'documentation'/(code+'.txt')
    text=path.read_text(encoding='utf-8-sig').replace('0.6.1','0.6.2')
    if section not in text:text=text.rstrip()+'\n\n'+section+'\n'
    path.write_text(text,encoding='utf-8')
for name in ('generate-documentation.py','telegram/adapter.cjs','telegram/test/adapter.test.cjs'):
    path=root/name
    path.write_text(path.read_text(encoding='utf-8-sig').replace('0.6.1','0.6.2'),encoding='utf-8')
for name in ('package.json','package-lock.json'):
    path=root/'telegram'/name
    value=json.loads(path.read_text(encoding='utf-8-sig'));value['version']='0.6.2'
    if 'packages' in value:value['packages']['']['version']='0.6.2'
    path.write_text(json.dumps(value,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
path=root/'README.md'
text=path.read_text(encoding='utf-8-sig').replace('Entrega 0.6.1','Entrega 0.6.2')
text=text.replace('\n\n','\n\nO envio mostra progresso real por ficheiro e total ponderado pelos bytes, com fases de preparação, transferência e confirmação. O total fica abaixo de 100% até à confirmação de todos os recibos. As mensagens de progresso usam o protocolo local com validação do pedido, tamanho, ordem e prazo global; nunca contêm caminhos ou credenciais.\n\n',1)
path.write_text(text,encoding='utf-8')
