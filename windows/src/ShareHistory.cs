using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace LumeDrive
{
    public sealed class ShareTarget
    {
        public string Key {get;set;}
        public string Title {get;set;}
        public override string ToString(){return Title+" · "+Key;}
    }
    public sealed class ShareRecord
    {
        public string Id {get;set;}
        public string Source {get;set;}
        public bool Pending {get;set;}
    }
    public sealed class ShareHistory
    {
        private readonly string path;
        private readonly List<ShareRecord> entries;
        public ShareHistory(string root)
        {
            path=Path.Combine(root,"telegram-shares.json");AtomicFile.ValidatePath(path);
            if(!File.Exists(path)&&File.Exists(path+".bak"))throw new IOException("Histórico de partilha em falta.");
            if(File.Exists(path)&&new FileInfo(path).Length>1024*1024)throw new IOException("Histórico de partilha inválido.");
            entries=File.Exists(path)?new JavaScriptSerializer().Deserialize<List<ShareRecord>>(File.ReadAllText(path)):new List<ShareRecord>();
            if(entries==null||entries.Count>1000||entries.Any(x=>x==null||!ProtectedSessionStore.IsHex(x.Id,32)||string.IsNullOrEmpty(x.Source)||x.Source.Length>250)||entries.Select(x=>x.Id).Distinct().Count()!=entries.Count)throw new IOException("Histórico de partilha inválido.");
        }
        public ShareRecord Begin(string account,RemoteFile file,string target,bool confirmedRetry)
        {
            string source=account+"/"+file.ChannelId+"/"+file.MessageId+"/"+file.UploadId+"/"+target;
            if(!confirmedRetry&&entries.Any(x=>x.Source==source&&x.Pending))throw new TelegramFailure("SHARE_UNCERTAIN","Resultado da partilha incerto. Confirma na conversa de destino antes de repetir.");
            if(entries.Count>=1000)throw new IOException("Histórico de partilha cheio.");
            var acknowledged=confirmedRetry?entries.Where(x=>x.Source==source&&x.Pending).ToList():new List<ShareRecord>();
            foreach(var old in acknowledged)old.Pending=false;
            var entry=new ShareRecord{Id=Guid.NewGuid().ToString("N"),Source=source,Pending=true};entries.Add(entry);try{Save();}catch{entries.Remove(entry);foreach(var old in acknowledged)old.Pending=true;throw;}return entry;
        }
        public void Complete(ShareRecord entry){entry.Pending=false;try{Save();}catch{entry.Pending=true;throw;}}
        private void Save(){AtomicFile.Write(path,Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(entries)));}
    }
}
