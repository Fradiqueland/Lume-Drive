using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LumeDrive
{
    public static class UploadBatch
    {
        public static List<LibraryItem> Select(IEnumerable<LibraryItem> catalog,IEnumerable<string> selectedIds)
        {
            var all=catalog.ToDictionary(x=>x.Id);var children=all.Values.ToLookup(x=>x.ParentId??"");var seen=new HashSet<string>();var files=new List<LibraryItem>();var queue=new Queue<string>(selectedIds??Enumerable.Empty<string>());
            while(queue.Count>0)
            {
                string id=queue.Dequeue();if(!seen.Add(id))continue;LibraryItem item;if(!all.TryGetValue(id,out item))throw new InvalidDataException("Destino indisponível.");if(item.Trashed)continue;
                if(item.Kind=="file")files.Add(item);else foreach(var child in children[id])queue.Enqueue(child.Id);
            }
            return files.OrderBy(x=>PathFrom(all,x),StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        public static string DisplayPath(IEnumerable<LibraryItem> catalog,LibraryItem item)
        {
            return PathFrom(catalog.ToDictionary(x=>x.Id),item);
        }
        public static Dictionary<string,string> DisplayPaths(IEnumerable<LibraryItem> catalog,IEnumerable<LibraryItem> files)
        {
            var all=catalog.ToDictionary(x=>x.Id);return files.ToDictionary(x=>x.Id,x=>PathFrom(all,x));
        }
        private static string PathFrom(Dictionary<string,LibraryItem> all,LibraryItem item)
        {
            var parts=new List<string>{item.Name};string parent=item.ParentId;
            while(parent!=null){var folder=all[parent];parts.Insert(0,folder.Name);parent=folder.ParentId;}return string.Join(" / ",parts);
        }
        public static async Task SendAsync(LibraryStore store,TransferJournal journal,string account,StorageChannel destination,List<LibraryItem> files,
            Func<Dictionary<string,object>,Task<Dictionary<string,object>>> transmit,Func<bool> canContinue,Action<LibraryItem,int> progress,Action<LibraryItem> confirmed)
        {
            if(files.Count==0)throw new InvalidOperationException("Seleciona um ficheiro da biblioteca.");
            journal.EnsureCanBegin(account,files,destination.Id);
            // Validate every source before the first network publication. No batch starts on reopening.
            await Task.Run(()=>{foreach(var file in files){if(file.Size>LibraryStore.MaxTelegramDownloadBytes)throw new InvalidOperationException("Esta versão permite transferências até 512 MiB por ficheiro.");if(Encoding.UTF8.GetByteCount(file.Name)>400)throw new InvalidOperationException("O nome excede os 400 bytes permitidos nos metadados desta integração.");store.GetContentPath(file.Id);}});
            int index=0;
            foreach(var file in files)
            {
                if(!canContinue())throw new OperationCanceledException();progress(file,++index);var record=journal.Begin(account,file,destination.Id);
                try
                {
                    var result=await transmit(new Dictionary<string,object>{{"uploadId",record.UploadId},{"name",record.Name},{"size",record.Size},{"sha256",record.Sha256},{"blobName",file.BlobName},{"linkedId",file.SourcePath==null?null:file.Id},{"expectedUserId",account},{"storage",destination.Request()}});
                    if(ProtocolJson.Text(result,"channelId",30)!=destination.Id||ProtocolJson.Text(result,"uploadId",32)!=record.UploadId||ProtocolJson.Text(result,"sha256",64)!=record.Sha256||ProtocolJson.Integer(result,"size")!=record.Size)throw new InvalidDataException("O recibo não corresponde ao ficheiro enviado.");
                    journal.Confirm(record,ProtocolJson.Integer(result,"messageId"));
                }
                catch(Exception ex)
                {
                    var failure=ex as TelegramFailure;if(failure!=null&&failure.Code=="UPLOAD_NOT_SENT")journal.NotSent(record);else journal.Uncertain(record);
                    throw new TelegramFailure(record.State=="not-sent"?"UPLOAD_NOT_SENT":"TRANSFER_FAILED",record.State=="not-sent"?"O documento não foi publicado. Podes tentar novamente.":"Resultado do envio incerto. Verifica o histórico antes de repetir.");
                }
                confirmed(file);
            }
        }
    }
}
