using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace LumeDrive
{
    public sealed class StorageProvisioning
    {
        private readonly string path;
        private readonly HashSet<string> pending;
        public StorageProvisioning(string root){path=Path.Combine(root,"telegram-channel-creation.json");if(!File.Exists(path)&&File.Exists(path+".bak"))throw new InvalidDataException("Histórico de criação em falta.");AtomicFile.ValidatePath(path);if(File.Exists(path)&&new FileInfo(path).Length>16384)throw new InvalidDataException("Histórico de criação inválido.");var values=File.Exists(path)?new JavaScriptSerializer().Deserialize<string[]>(File.ReadAllText(path)):new string[0];if(values==null||values.Length>100||values.Any(x=>string.IsNullOrEmpty(x)||x.Length>30||x.Any(c=>c<'0'||c>'9')))throw new InvalidDataException("Histórico de criação inválido.");pending=new HashSet<string>(values);}
        public bool IsPending(string id){return pending.Contains(id);}
        public void Begin(string id){if(string.IsNullOrEmpty(id)||id.Length>30||id.Any(c=>c<'0'||c>'9'))throw new InvalidDataException("Histórico de criação inválido.");if(pending.Contains(id))return;if(pending.Count>=100)throw new InvalidDataException("Histórico de criação cheio.");pending.Add(id);try{Save();}catch{pending.Remove(id);throw;}}
        public void Complete(string id){if(!pending.Remove(id))return;try{Save();}catch{pending.Add(id);throw;}}
        private void Save(){AtomicFile.Write(path,Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(pending.ToArray())));}
        public async System.Threading.Tasks.Task<StorageChannel> PrepareAsync(string id,Func<string,Dictionary<string,object>,System.Threading.Tasks.Task<Dictionary<string,object>>> call,bool retryUncertain=false)
        {
            var request=new Dictionary<string,object>{{"expectedUserId",id}};
            var found=await call("find-storage",request);
            string state=ProtocolJson.Text(found,"state");
            if(state=="found")
            {
                object raw;if(!found.TryGetValue("storage",out raw)||!(raw is Dictionary<string,object>))throw new InvalidDataException("Canal inválido.");
                return StorageChannel.Parse((Dictionary<string,object>)raw);
            }
            if(state!="missing")throw new InvalidDataException("Canal inválido.");
            if(IsPending(id)&&!retryUncertain)throw new TelegramFailure("STORAGE_CREATION_UNCERTAIN","Não foi possível confirmar a criação do canal.");
            Begin(id);
            try{return StorageChannel.Parse(await call("create-storage",request));}
            catch(TelegramFailure error){if(error.Code.StartsWith("STORAGE_NOT_CREATED_",StringComparison.Ordinal))Complete(id);throw;}
        }
    }
    public sealed class TelegramAccount
    {
        public string Alias {get;set;}
        public SessionSecrets Secrets {get;set;}
        public StorageChannel Storage {get;set;}
        public override string ToString(){return Alias+" · "+Secrets.UserId;}
    }
    public sealed class StorageChannel
    {
        public string Id {get;set;}
        public string AccessHash {get;set;}
        public string Title {get;set;}
        public override string ToString(){return Title+" · "+Id;}
        public static void Validate(StorageChannel value){long id,hash;if(value==null||!long.TryParse(value.Id,out id)||id<=0||value.Id!=id.ToString(System.Globalization.CultureInfo.InvariantCulture)||!long.TryParse(value.AccessHash,out hash)||value.AccessHash!=hash.ToString(System.Globalization.CultureInfo.InvariantCulture)||string.IsNullOrWhiteSpace(value.Title)||value.Title.Length>256)throw new InvalidDataException("Canal inválido.");}
        public static StorageChannel Parse(Dictionary<string,object> value){var result=new StorageChannel{Id=ProtocolJson.Text(value,"id",30),AccessHash=ProtocolJson.Text(value,"accessHash",30),Title=ProtocolJson.Text(value,"title",256)};Validate(result);return result;}
        public Dictionary<string,object> Request(){Validate(this);return new Dictionary<string,object>{{"id",Id},{"accessHash",AccessHash}};}
    }
    public sealed class TelegramAccountVault
    {
        public int Version {get;set;}
        public string SelectedId {get;set;}
        public List<TelegramAccount> Accounts {get;set;}
    }
    // Account removal changes only this local encrypted vault. This owner has no network client.
    public sealed class TelegramAccounts
    {
        private readonly string path;
        private readonly ProtectedSessionStore legacy;
        private TelegramAccountVault vault;
        private readonly bool readOnly;
        private static readonly byte[] entropy=Encoding.UTF8.GetBytes("LumeDrive.Telegram.Accounts.v1");
        private static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=2*1024*1024,RecursionLimit=12};}
        public TelegramAccounts(string root,bool readOnly=false)
        {
            this.readOnly=readOnly;
            path=Path.Combine(root,"telegram-accounts.dpapi");legacy=new ProtectedSessionStore(root);
            if(!File.Exists(path)&&File.Exists(path+".bak"))throw new InvalidDataException("O ficheiro principal de contas está em falta. O backup foi preservado.");
            if(File.Exists(path))
            {
                AtomicFile.ValidatePath(path);if(new FileInfo(path).Length>2*1024*1024)throw new InvalidDataException("Ficheiro de contas demasiado grande.");
                byte[] plain=ProtectedData.Unprotect(File.ReadAllBytes(path),entropy,DataProtectionScope.CurrentUser);
                try{vault=Json().Deserialize<TelegramAccountVault>(Encoding.UTF8.GetString(plain));}catch(ArgumentException){throw new InvalidDataException("Ficheiro de contas inválido.");}finally{Array.Clear(plain,0,plain.Length);}
                Validate(vault);
            }
            else
            {
                if(!legacy.Exists&&File.Exists(Path.Combine(root,"telegram-session.dpapi.bak")))throw new InvalidDataException("A sessão anterior está em falta; o backup foi preservado.");
                vault=new TelegramAccountVault{Version=1,Accounts=new List<TelegramAccount>()};
                if(legacy.Exists){var old=legacy.Load();if(readOnly){vault.Accounts.Add(new TelegramAccount{Secrets=old,Alias=DefaultAlias(old)});vault.SelectedId=old.UserId;Validate(vault);}else SaveAccount(old,null);}
            }
            // Persisted vault is authoritative even after all accounts are removed; never reimport stale sessions.
            if(!readOnly&&File.Exists(path)&&legacy.Exists)legacy.Forget();
        }
        private static string DefaultAlias(SessionSecrets secrets){string label=secrets.DisplayName;return string.IsNullOrWhiteSpace(label)||label.Length>80||label.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)?secrets.UserId:label;}
        private static TelegramAccountVault Copy(TelegramAccountVault value){return Json().Deserialize<TelegramAccountVault>(Json().Serialize(value));}
        private static void Validate(TelegramAccountVault value)
        {
            if(value==null||value.Version!=1||value.Accounts==null||value.Accounts.Count>100)throw new InvalidDataException("Ficheiro de contas inválido.");
            var ids=new HashSet<string>();foreach(var item in value.Accounts){if(item==null)throw new InvalidDataException("Conta inválida.");ProtectedSessionStore.Validate(item.Secrets);CheckAlias(item.Alias);if(item.Storage!=null)StorageChannel.Validate(item.Storage);if(!ids.Add(item.Secrets.UserId))throw new InvalidDataException("Conta duplicada.");}
            if(value.SelectedId!=null&&!ids.Contains(value.SelectedId))throw new InvalidDataException("Conta selecionada inválida.");
        }
        private static void CheckAlias(string value){if(string.IsNullOrWhiteSpace(value)||value.Length>80||value.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format))throw new InvalidDataException("Nome da conta inválido. Usa até 80 caracteres.");}
        public List<TelegramAccount> List(){return Copy(vault).Accounts;}
        public string SelectedId {get{return vault.SelectedId;}}
        public TelegramAccount Get(string id){return List().FirstOrDefault(x=>x.Secrets.UserId==id);}
        private void Commit(TelegramAccountVault next,bool removeSecrets=false)
        {
            if(readOnly)throw new InvalidOperationException("Read-only account snapshot.");
            Validate(next);byte[] plain=Encoding.UTF8.GetBytes(Json().Serialize(next));byte[] encrypted;
            try{encrypted=ProtectedData.Protect(plain,entropy,DataProtectionScope.CurrentUser);}finally{Array.Clear(plain,0,plain.Length);}
            AtomicFile.Write(path,encrypted);vault=next;
            if(removeSecrets){AtomicFile.ValidatePath(path+".bak");File.Copy(path,path+".bak",true);legacy.Forget();}
        }
        public int ImportMissing(TelegramAccounts source)
        {
            var next=Copy(vault);int added=0;
            foreach(var account in source.List())if(!next.Accounts.Any(x=>x.Secrets.UserId==account.Secrets.UserId)){next.Accounts.Add(account);added++;}
            if(next.SelectedId==null&&next.Accounts.Count>0)next.SelectedId=next.Accounts.Any(x=>x.Secrets.UserId==source.SelectedId)?source.SelectedId:next.Accounts[0].Secrets.UserId;
            Commit(next);return added;
        }
        public void SaveAccount(SessionSecrets secrets,string alias)
        {
            ProtectedSessionStore.Validate(secrets);var next=Copy(vault);var item=next.Accounts.FirstOrDefault(x=>x.Secrets.UserId==secrets.UserId);
            if(item==null){string label=alias==null?secrets.DisplayName:alias.Trim();if(alias==null&&(string.IsNullOrWhiteSpace(label)||label.Length>80||label.Any(c=>char.IsControl(c)||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)))label=secrets.UserId;CheckAlias(label);item=new TelegramAccount{Alias=label};next.Accounts.Add(item);}
            else if(alias!=null){CheckAlias(alias.Trim());item.Alias=alias.Trim();}
            item.Secrets=Json().Deserialize<SessionSecrets>(Json().Serialize(secrets));next.SelectedId=secrets.UserId;Commit(next);
        }
        public void Select(string id){if(id!=null&&Get(id)==null)throw new InvalidDataException("Conta inexistente.");var next=Copy(vault);next.SelectedId=id;Commit(next);}
        public void Rename(string id,string alias){CheckAlias(alias.Trim());var next=Copy(vault);var item=next.Accounts.FirstOrDefault(x=>x.Secrets.UserId==id);if(item==null)throw new InvalidDataException("Conta inexistente.");item.Alias=alias.Trim();Commit(next);}
        public void SetStorage(string id,StorageChannel storage){StorageChannel.Validate(storage);var next=Copy(vault);var item=next.Accounts.FirstOrDefault(x=>x.Secrets.UserId==id);if(item==null)throw new InvalidDataException("Conta inexistente.");item.Storage=Json().Deserialize<StorageChannel>(Json().Serialize(storage));Commit(next);}
        public void Remove(string id)
        {
            var next=Copy(vault);if(next.Accounts.RemoveAll(x=>x.Secrets.UserId==id)!=1)throw new InvalidDataException("Conta inexistente.");
            if(next.SelectedId==id)next.SelectedId=next.Accounts.Count==0?null:next.Accounts[0].Secrets.UserId;
            Commit(next,true);
        }
        public TelegramApplicationCredentials ResolveApplication(TelegramApplicationStore application)
        {
            // A registered application takes precedence. Corruption never falls back silently.
            if(application.Exists)return application.Load();
            var selected=Get(SelectedId)??List().FirstOrDefault();
            if(selected==null)return application.Load();
            application.CheckMissingBackup();return new TelegramApplicationCredentials{ApiId=selected.Secrets.ApiId,ApiHash=selected.Secrets.ApiHash.ToLowerInvariant()};
        }
    }
}
