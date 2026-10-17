using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LumeDrive
{
    public sealed class TelegramFailure : Exception
    {
        public string Code { get; private set; }
        public TelegramFailure(string code, string message) : base(message) { Code = code; }
    }
    public static class ProtocolJson
    {
        public static string Write(object value) { return new JavaScriptSerializer { MaxJsonLength = 131072, RecursionLimit = 20 }.Serialize(value); }
        public static Dictionary<string,object> Read(string text)
        {
            if (text == null || text.Length > 131072) throw new InvalidDataException("Resposta Telegram excede o limite local.");
            Dictionary<string,object> value;try {value = new JavaScriptSerializer { MaxJsonLength = 131072, RecursionLimit = 20 }.DeserializeObject(text) as Dictionary<string,object>;}catch(ArgumentException){throw new InvalidDataException("Resposta JSON inválida; conteúdo omitido.");}
            if (value == null) throw new InvalidDataException("Resposta Telegram inválida."); return value;
        }
        public static string Text(Dictionary<string,object> value, string key, int max = 4096)
        { object result; if (!value.TryGetValue(key,out result) || !(result is string) || ((string)result).Length > max) throw new InvalidDataException("Campo inválido: " + key); return (string)result; }
        public static long Integer(Dictionary<string,object> value, string key)
        { object result; long number; if (!value.TryGetValue(key,out result) || !long.TryParse(Convert.ToString(result,System.Globalization.CultureInfo.InvariantCulture),out number)) throw new InvalidDataException("Número inválido: " + key); return number; }
        public static bool Flag(Dictionary<string,object> value, string key) { object result; if (!value.TryGetValue(key,out result) || !(result is bool)) throw new InvalidDataException("Estado inválido: " + key); return (bool)result; }
    }
    public sealed class UploadProgress
    {
        public string Phase {get;private set;}
        public long SentBytes {get;private set;}
        public long TotalBytes {get;private set;}
        public static UploadProgress Parse(Dictionary<string,object> frame,long expected)
        {
            var value=new UploadProgress{Phase=ProtocolJson.Text(frame,"phase",20),SentBytes=ProtocolJson.Integer(frame,"sentBytes"),TotalBytes=ProtocolJson.Integer(frame,"totalBytes")};
            if(!new[]{"preparing","uploading","confirming"}.Contains(value.Phase)||value.TotalBytes!=expected||expected<0||expected>LibraryStore.MaxTelegramDownloadBytes||value.SentBytes<0||value.SentBytes>expected)throw new InvalidDataException("Progresso inválido.");return value;
        }
    }
    public sealed class TelegramBridge : IDisposable
    {
        private readonly string libraryRoot;
        private readonly string baseDirectory;
        private readonly SemaphoreSlim gate = new SemaphoreSlim(1,1);
        private Process process;
        private int sequence;
        private bool disposed;
        private int generation;
        public TelegramBridge(string root,string applicationDirectory = null) { libraryRoot = Path.GetFullPath(root);baseDirectory=applicationDirectory??AppDomain.CurrentDomain.BaseDirectory; }
        public bool IsRunning { get { return process!=null&&!process.HasExited; } }
        private void Start()
        {
            if (disposed) throw new ObjectDisposedException("TelegramBridge");
            if (process != null && !process.HasExited) return;
            if (process != null) { process.Dispose(); process = null; }
            string runtimePath = Path.Combine(baseDirectory,"telegram","runtime.json");
            if(File.Exists(runtimePath)&&new FileInfo(runtimePath).Length>16384)throw new InvalidDataException("Configuração do componente demasiado grande.");
            string node = ResolveRuntime(baseDirectory,File.Exists(runtimePath) ? ProtocolJson.Text(ProtocolJson.Read(File.ReadAllText(runtimePath)),"nodePath") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"nodejs","node.exe"));
            string script = Path.Combine(baseDirectory,"telegram","bridge.cjs");
            if (!Path.IsPathRooted(node) || !File.Exists(node) || !File.Exists(script)) throw new TelegramFailure("RUNTIME_MISSING","O componente Telegram precisa de Node.js e das dependências locais. Consulta as instruções da aplicação.");
            if (!Directory.Exists(Path.Combine(baseDirectory,"telegram","node_modules","teleproto"))) throw new TelegramFailure("DEPENDENCY_MISSING","Falta a biblioteca Telegram. Executa a preparação descrita nas instruções.");
            var start = new ProcessStartInfo(node,Quote(script) + " --library-root " + Quote(libraryRoot)) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = new UTF8Encoding(false), StandardErrorEncoding = new UTF8Encoding(false), WorkingDirectory = Path.GetDirectoryName(script) };
            var candidate = new Process { StartInfo = start };
            try { candidate.Start(); } catch { candidate.Dispose(); throw; }
            process = candidate;
            // Never retain child diagnostics: authorization/session material belongs only to the private protocol.
            process.StandardError.BaseStream.CopyToAsync(Stream.Null);
        }
        public static string ResolveRuntime(string directory,string configured)
        {
            if(string.IsNullOrWhiteSpace(configured))throw new InvalidDataException("Caminho do componente inválido.");
            if(Path.IsPathRooted(configured)){if(!configured.StartsWith("\\\\",StringComparison.Ordinal)&&configured.Length>=3&&configured[1]==':'&&(configured[2]=='\\'||configured[2]=='/'))return Path.GetFullPath(configured);throw new InvalidDataException("Caminho do componente inválido.");}
            string root=Path.GetFullPath(directory).TrimEnd('\\','/')+Path.DirectorySeparatorChar;
            string resolved=Path.GetFullPath(Path.Combine(root,configured));
            if(configured.Contains(":")||!resolved.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("O componente deve permanecer na pasta da aplicação.");
            return resolved;
        }
        private static string Quote(string value) { if (value.IndexOf('"') >= 0) throw new InvalidDataException("Caminho inválido."); return "\"" + value.TrimEnd('\\') + "\""; }
        public async Task<Dictionary<string,object>> CallAsync(string operation, Dictionary<string,object> values = null, int timeoutMs = 60000,Action<UploadProgress> progress=null)
        {
            await gate.WaitAsync();
            try
            {
                Start(); int startedGeneration=generation;string id = (++sequence).ToString(System.Globalization.CultureInfo.InvariantCulture);
                var request = values == null ? new Dictionary<string,object>() : new Dictionary<string,object>(values); request["id"] = id; request["op"] = operation;
                string json = ProtocolJson.Write(request); if (Encoding.UTF8.GetByteCount(json) > 65536) throw new InvalidDataException("Pedido demasiado grande.");
                byte[] input = new UTF8Encoding(false).GetBytes(json + "\n"); await process.StandardInput.BaseStream.WriteAsync(input,0,input.Length); await process.StandardInput.BaseStream.FlushAsync();
                var ownedProcess = process;
                var deadline=Task.Delay(timeoutMs);Dictionary<string,object> frame;int progressFrames=0,lastPhase=-1;long lastBytes=0;
                while(true)
                {
                    if(deadline.IsCompleted){Stop();throw new TelegramFailure("TIMEOUT","A operação excedeu o tempo de espera. Um envio pode ter chegado ao Telegram; verifica antes de repetir.");}
                    Task<string> response=Task.Run(()=>ReadBoundedLine(ownedProcess.StandardOutput));
                    if(await Task.WhenAny(response,deadline)!=response){Stop();throw new TelegramFailure("TIMEOUT","A operação excedeu o tempo de espera. Um envio pode ter chegado ao Telegram; verifica antes de repetir.");}
                    frame=ProtocolJson.Read(await response);if(startedGeneration!=generation)throw new TelegramFailure("CANCELED","Operação interrompida.");
                    if(ProtocolJson.Text(frame,"id",64)!=id)throw new InvalidDataException("Resposta fora de sequência.");
                    if(!frame.ContainsKey("event"))break;
                    if(operation!="upload"||ProtocolJson.Text(frame,"event",32)!="upload-progress"||++progressFrames>10000)throw new InvalidDataException("Progresso inválido.");
                    var update=UploadProgress.Parse(frame,ProtocolJson.Integer(request,"size"));int phase=Array.IndexOf(new[]{"preparing","uploading","confirming"},update.Phase);
                    if(phase<lastPhase||phase==lastPhase&&update.SentBytes<lastBytes)throw new InvalidDataException("Progresso inválido.");lastPhase=phase;lastBytes=update.SentBytes;if(progress!=null)progress(update);
                    if(startedGeneration!=generation)throw new TelegramFailure("CANCELED","Operação interrompida.");
                }
                if (!ProtocolJson.Flag(frame,"ok"))
                {
                    object error; if (!frame.TryGetValue("error",out error) || !(error is Dictionary<string,object>)) throw new InvalidDataException("Erro Telegram inválido.");
                    var fault = (Dictionary<string,object>)error; throw new TelegramFailure(ProtocolJson.Text(fault,"code",128),ProtocolJson.Text(fault,"message",1024));
                }
                object result; if (!frame.TryGetValue("result",out result) || !(result is Dictionary<string,object>)) throw new InvalidDataException("Resultado Telegram inválido."); return (Dictionary<string,object>)result;
            }
            catch(InvalidDataException) {Stop();throw;}
            catch(IOException) {Stop();throw;}
            finally { gate.Release(); }
        }
        private static string ReadBoundedLine(StreamReader reader)
        {
            var line = new StringBuilder();
            while (line.Length <= 131072) { int c = reader.Read(); if (c < 0) throw new EndOfStreamException("A ligação local ao Telegram foi encerrada."); if (c == '\n') return line.ToString(); if (c != '\r') line.Append((char)c); }
            throw new InvalidDataException("Resposta Telegram demasiado grande.");
        }
        private void Stop()
        {
            if (process == null) return;
            if (!process.HasExited) { process.Kill(); if (!process.WaitForExit(5000)) throw new IOException("O processo Telegram ainda não terminou; a sua referência foi preservada."); }
            process.Dispose(); process = null;
        }
        public void Cancel() {generation++;Stop();}
        public void Dispose() { Cancel(); disposed = true; }
    }
    public sealed class TelegramApplicationCredentials
    {
        public int ApiId {get;set;}
        public string ApiHash {get;set;}
    }
    public sealed class TelegramApplicationStore
    {
        private readonly string path;
        private readonly Func<Stream> bundledRegistration;
        private static readonly byte[] entropy=Encoding.UTF8.GetBytes("LumeDrive.Telegram.Application.v1");
        public TelegramApplicationStore(string applicationDirectory,Func<Stream> registration=null){path=Path.Combine(applicationDirectory,"telegram","application.dpapi");bundledRegistration=registration??(()=>System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("LumeDrive.Telegram.Application.json"));}
        public bool Exists {get{if(File.Exists(path))return true;using(var stream=bundledRegistration())return stream!=null;}}
        private static void Validate(TelegramApplicationCredentials value)
        {if(value==null||value.ApiId<=0||!ProtectedSessionStore.IsHex(value.ApiHash,32))throw new InvalidDataException("Configuração interna da aplicação inválida.");}
        public void Save(TelegramApplicationCredentials value)
        {
            Validate(value);byte[] plain=Encoding.UTF8.GetBytes(ProtocolJson.Write(new TelegramApplicationCredentials{ApiId=value.ApiId,ApiHash=value.ApiHash.ToLowerInvariant()}));
            try{AtomicFile.Write(path,ProtectedData.Protect(plain,entropy,DataProtectionScope.CurrentUser));}finally{Array.Clear(plain,0,plain.Length);}
        }
        public TelegramApplicationCredentials Load()
        {
            AtomicFile.ValidatePath(path);
            if(!File.Exists(path))
            {
                CheckMissingBackup();
                using(var stream=bundledRegistration())
                {
                    if(stream==null)throw new InvalidOperationException("Esta cópia do Lume Drive ainda precisa de configuração pelo responsável da aplicação. O início de sessão será feito com o teu telefone quando essa preparação estiver concluída.");
                    using(var buffer=new MemoryStream()){byte[] chunk=new byte[1024];int count;while((count=stream.Read(chunk,0,chunk.Length))>0){if(buffer.Length+count>16384)throw new InvalidDataException("Configuração interna da aplicação inválida.");buffer.Write(chunk,0,count);}byte[] bytes=buffer.ToArray();try{return Parse(bytes);}finally{Array.Clear(bytes,0,bytes.Length);}}
                }
            }
            if(new FileInfo(path).Length>16384)throw new InvalidDataException("Configuração interna da aplicação inválida.");
            byte[] plain=ProtectedData.Unprotect(File.ReadAllBytes(path),entropy,DataProtectionScope.CurrentUser);
            try{return Parse(plain);}finally{Array.Clear(plain,0,plain.Length);}
        }
        private static TelegramApplicationCredentials Parse(byte[] bytes){var raw=ProtocolJson.Read(Encoding.UTF8.GetString(bytes));long id=ProtocolJson.Integer(raw,"ApiId");if(id<=0||id>int.MaxValue)throw new InvalidDataException("Configuração interna da aplicação inválida.");var value=new TelegramApplicationCredentials{ApiId=(int)id,ApiHash=ProtocolJson.Text(raw,"ApiHash",32)};Validate(value);value.ApiHash=value.ApiHash.ToLowerInvariant();return value;}
        public TelegramApplicationCredentials Resolve(ProtectedSessionStore sessions)
        {
            if(Exists)return Load();
            if(File.Exists(path+".bak"))throw new InvalidDataException("A configuração principal da aplicação está em falta; o backup foi preservado para recuperação.");
            if(sessions.Exists){var saved=sessions.Load();return new TelegramApplicationCredentials{ApiId=saved.ApiId,ApiHash=saved.ApiHash.ToLowerInvariant()};}
            return Load();
        }
        public void CheckMissingBackup(){if(!File.Exists(path)&&File.Exists(path+".bak"))throw new InvalidDataException("A configuração principal da aplicação está em falta; o backup foi preservado para recuperação.");}
    }
    public sealed class SessionSecrets
    {
        public int ApiId { get; set; }
        public string ApiHash { get; set; }
        public string Session { get; set; }
        public string UserId { get; set; }
        public string DisplayName { get; set; }
    }
    public sealed class ProtectedSessionStore
    {
        private readonly string path;
        private static readonly byte[] entropy = Encoding.UTF8.GetBytes("LumeDrive.Telegram.v1");
        public ProtectedSessionStore(string root) { path = Path.Combine(root,"telegram-session.dpapi"); }
        public bool Exists { get { return File.Exists(path); } }
        public void Save(SessionSecrets secrets)
        {
            Validate(secrets); byte[] plain = Encoding.UTF8.GetBytes(ProtocolJson.Write(secrets));
            try { AtomicFile.Write(path,ProtectedData.Protect(plain,entropy,DataProtectionScope.CurrentUser)); }
            finally { Array.Clear(plain,0,plain.Length); }
        }
        public SessionSecrets Load()
        {
            AtomicFile.ValidatePath(path);
            if (new FileInfo(path).Length > 65536) throw new InvalidDataException("Sessão guardada inválida.");
            byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(path),entropy,DataProtectionScope.CurrentUser);
            try { SessionSecrets value;try{value = new JavaScriptSerializer().Deserialize<SessionSecrets>(Encoding.UTF8.GetString(plain));}catch(ArgumentException){throw new InvalidDataException("Sessão guardada inválida; conteúdo omitido.");} Validate(value); return value; }
            finally { Array.Clear(plain,0,plain.Length); }
        }
        public static void Validate(SessionSecrets value)
        {
            if (value == null || value.ApiId <= 0 || !IsHex(value.ApiHash,32) || string.IsNullOrEmpty(value.Session) || value.Session.Length > 8192 || string.IsNullOrEmpty(value.UserId) || value.UserId.Any(c => c < '0' || c > '9') || value.DisplayName == null || value.DisplayName.Length > 256) throw new InvalidDataException("Dados de sessão inválidos.");
        }
        public static bool IsHex(string value,int size) { return value != null && value.Length == size && value.All(c => c >= '0' && c <= '9' || c >= 'a' && c <= 'f' || c >= 'A' && c <= 'F'); }
        public void Forget() { File.Delete(path); File.Delete(path + ".bak"); }
    }
    public static class AtomicFile
    {
        public static void ValidatePath(string path)
        {string current=Path.GetFullPath(path);while(!string.IsNullOrEmpty(current)){if((File.Exists(current)||Directory.Exists(current))&&(File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ligações simbólicas não são permitidas nos dados da aplicação.");current=Path.GetDirectoryName(current);}}
        public static void Write(string destination, byte[] bytes)
        {
            ValidatePath(destination);ValidatePath(destination+".bak");
            string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { using(var output = new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None)) { output.Write(bytes,0,bytes.Length); output.Flush(true); } if(File.Exists(destination)) File.Replace(temporary,destination,destination + ".bak"); else File.Move(temporary,destination); }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
    public sealed class TransferRecord
    {
        public string UploadId { get; set; }
        public string AccountId { get; set; }
        public string ChannelId { get; set; }
        public string LocalItemId { get; set; }
        public string Name { get; set; }
        public long Size { get; set; }
        public string Sha256 { get; set; }
        public string State { get; set; }
        public long MessageId { get; set; }
    }
    public sealed class TransferJournal
    {
        private readonly string path;
        private List<TransferRecord> records;
        public TransferJournal(string root)
        {
            path = Path.Combine(root,"telegram-transfers.json"); records = new List<TransferRecord>();
            if(!File.Exists(path)&&File.Exists(path+".bak"))throw new InvalidDataException("O histórico principal de envios está em falta. Preserva o backup e recupera o histórico antes de novos envios.");
            if (File.Exists(path))
            {
                AtomicFile.ValidatePath(path);
                if(new FileInfo(path).Length > 4*1024*1024) throw new InvalidDataException("Registo de envios demasiado grande.");
                records = new JavaScriptSerializer { MaxJsonLength=4*1024*1024 }.Deserialize<List<TransferRecord>>(File.ReadAllText(path));
                if(records == null || records.Count > 1000) throw new InvalidDataException("Registo de envios inválido.");
                var ids = new HashSet<string>();
                foreach(var record in records) { long channel; if(record != null && record.ChannelId != null && (!long.TryParse(record.ChannelId,out channel) || channel<=0 || record.ChannelId!=channel.ToString(System.Globalization.CultureInfo.InvariantCulture)))throw new InvalidDataException("Canal inválido no histórico."); if(record == null || !ProtectedSessionStore.IsHex(record.UploadId,32) || !ids.Add(record.UploadId) || !ProtectedSessionStore.IsHex(record.LocalItemId,32) || !ProtectedSessionStore.IsHex(record.Sha256,64) || record.Name == null || record.Size < 0 || record.AccountId == null || record.AccountId.Length == 0 || record.AccountId.Any(c=>c<'0'||c>'9') || !new[]{"sending","uncertain","confirmed","not-sent"}.Contains(record.State) || record.State == "confirmed" && record.MessageId <= 0) throw new InvalidDataException("Registo de envios inválido."); if(record.State=="sending") record.State="uncertain"; }
            }
        }
        public TransferRecord Begin(string accountId,LibraryItem item,string channelId)
        {
            EnsureCanBegin(accountId,new[]{item},channelId);
            var record = new TransferRecord { UploadId=Guid.NewGuid().ToString("N"),AccountId=accountId,ChannelId=channelId,LocalItemId=item.Id,Name=item.Name,Size=item.Size,Sha256=item.Sha256,State="sending" };
            records.Add(record); try { Save(); } catch { records.Remove(record); throw; } return record;
        }
        public void EnsureCanBegin(string accountId,IEnumerable<LibraryItem> batch,string channelId)
        {
            var files=batch.ToList();long numeric;if(!long.TryParse(channelId,out numeric)||numeric<=0)throw new InvalidDataException("Canal inválido.");
            if(files.Count!=files.Select(x=>x.Id).Distinct().Count())throw new InvalidDataException("Destino indisponível.");
            if(files.Any(item=>records.Any(x=>x.AccountId==accountId&&x.ChannelId==channelId&&x.LocalItemId==item.Id&&(x.State=="sending"||x.State=="uncertain"))))throw new InvalidOperationException("Existe um envio com resultado incerto para este ficheiro. Atualiza a lista do Telegram para o verificar; não será repetido automaticamente.");
            if(files.Count>1000-records.Count)throw new InvalidOperationException("O histórico local atingiu 1000 envios. Preserva-o antes de continuar.");
        }
        public void Uncertain(TransferRecord record) { Set(record,"uncertain",0); }
        public void NotSent(TransferRecord record) { Set(record,"not-sent",0); }
        public void Confirm(TransferRecord record,long messageId) { if(messageId<=0) throw new InvalidDataException("Recibo Telegram inválido."); Set(record,"confirmed",messageId); }
        private void Set(TransferRecord record,string state,long messageId) { var oldState=record.State; var oldMessage=record.MessageId; record.State=state;record.MessageId=messageId;try { Save(); } catch { record.State=oldState;record.MessageId=oldMessage;throw; } }
        public void Reconcile(string accountId,IEnumerable<RemoteFile> remote)
        { foreach(var file in remote) { var record=records.FirstOrDefault(x=>x.AccountId==accountId && x.ChannelId==file.ChannelId && x.UploadId==file.UploadId && (x.State=="sending"||x.State=="uncertain")); if(record!=null && record.Sha256==file.Sha256 && record.Size==file.Size && record.Name==file.Name) Confirm(record,file.MessageId); } }
        public int UncertainCount(string accountId,string channelId=null) { return records.Count(x=>x.AccountId==accountId && (channelId==null||x.ChannelId==channelId) && (x.State=="sending"||x.State=="uncertain")); }
        private void Save() { AtomicFile.Write(path,Encoding.UTF8.GetBytes(new JavaScriptSerializer {MaxJsonLength=4*1024*1024}.Serialize(records))); }
    }
    public sealed class RemoteFile
    {
        public long MessageId {get;set;}
        public string ChannelId {get;set;}
        public string UploadId {get;set;}
        public string Name {get;set;}
        public long Size {get;set;}
        public string Sha256 {get;set;}
        public override string ToString() { return Name + "  ·  " + (Size/1024.0).ToString("0.0") + " KB"; }
        public static RemoteFile Parse(Dictionary<string,object> value)
        { var item=new RemoteFile { MessageId=ProtocolJson.Integer(value,"messageId"),ChannelId=ProtocolJson.Text(value,"channelId",30),UploadId=ProtocolJson.Text(value,"uploadId",32),Name=ProtocolJson.Text(value,"name",400),Size=ProtocolJson.Integer(value,"size"),Sha256=ProtocolJson.Text(value,"sha256",64) };long channel;if(!long.TryParse(item.ChannelId,out channel)||channel<=0||item.MessageId<=0 || item.MessageId>int.MaxValue || !ProtectedSessionStore.IsHex(item.UploadId,32) || !ProtectedSessionStore.IsHex(item.Sha256,64) || item.Size<0 || item.Size>512L*1024*1024 || item.Name.Length==0 || Encoding.UTF8.GetByteCount(item.Name)>400) throw new InvalidDataException("Documento remoto inválido.");return item; }
    }
    public sealed class PendingDownload
    {
        public string StagingName {get;set;}
        public string Name {get;set;}
        public long Size {get;set;}
        public string Sha256 {get;set;}
        public string AccountId {get;set;}
        public bool Ready {get;set;}
    }
    public sealed class DownloadJournal
    {
        private readonly string path;
        private readonly List<PendingDownload> records;
        public bool PersistencePending {get;private set;}
        public DownloadJournal(string root)
        {
            path=Path.Combine(root,"telegram-downloads.json");records=new List<PendingDownload>();
            if(!File.Exists(path)&&File.Exists(path+".bak"))throw new InvalidDataException("O registo principal dos downloads está em falta. Preserva o backup antes de continuar.");
            if(File.Exists(path)){AtomicFile.ValidatePath(path);if(new FileInfo(path).Length>4*1024*1024)throw new InvalidDataException("Registo de downloads demasiado grande.");records=new JavaScriptSerializer{MaxJsonLength=4*1024*1024}.Deserialize<List<PendingDownload>>(File.ReadAllText(path));if(records==null||records.Count>1000)throw new InvalidDataException("Registo de downloads inválido.");var names=new HashSet<string>();foreach(var value in records){Validate(value);if(!names.Add(value.StagingName))throw new InvalidDataException("Download duplicado.");}}
        }
        public List<PendingDownload> Pending {get{return records.ToList();}}
        private static void Validate(PendingDownload value)
        {if(value==null||value.StagingName==null||value.StagingName.Length!=36||!value.StagingName.EndsWith(".bin",StringComparison.Ordinal)||!ProtectedSessionStore.IsHex(value.StagingName.Substring(0,32),32)||value.StagingName!=value.StagingName.ToLowerInvariant()||value.Name==null||value.Name.Length>400||!ProtectedSessionStore.IsHex(value.Sha256,64)||value.Size<0||value.Size>512L*1024*1024||string.IsNullOrEmpty(value.AccountId)||value.AccountId.Any(c=>c<'0'||c>'9'))throw new InvalidDataException("Registo de download inválido.");}
        public PendingDownload Register(string stagingName,RemoteFile file,string accountId)
        {var record=new PendingDownload{StagingName=stagingName,Name=file.Name,Size=file.Size,Sha256=file.Sha256,AccountId=accountId,Ready=false};Validate(record);if(records.Count>=1000||records.Any(x=>x.StagingName==stagingName))throw new InvalidDataException("Não foi possível registar mais downloads pendentes.");records.Add(record);Save();return record;}
        public void MarkReady(PendingDownload record){record.Ready=true;try{Save();}catch{record.Ready=false;throw;}}
        public void Complete(PendingDownload record){int index=records.IndexOf(record);if(index<0)throw new InvalidOperationException("Download não registado.");records.RemoveAt(index);try{Save();}catch{records.Insert(index,record);throw;}}
        public void Flush(){Save();}
        private void Save(){PersistencePending=true;AtomicFile.Write(path,Encoding.UTF8.GetBytes(new JavaScriptSerializer{MaxJsonLength=4*1024*1024}.Serialize(records)));PersistencePending=false;}
    }
}
