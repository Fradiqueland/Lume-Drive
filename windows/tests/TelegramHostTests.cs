using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using LumeDrive;

internal static class TelegramHostTests
{
    private static int checks;
    private static void Check(bool value,string name) { if(!value)throw new Exception(name);checks++; }
    private static void Reject(Action action,string name) { bool failed=false;try{action();}catch{failed=true;}Check(failed,name); }
    private static string DirectoryAt(string root,string name) {string path=Path.Combine(root,name);Directory.CreateDirectory(path);return path;}
    private static void Secrets(string root)
    {
        var store=new ProtectedSessionStore(root);
        var secret=new SessionSecrets{ApiId=123,ApiHash=new string('a',32),Session="SYNTHETIC_SESSION_NEVER_VALID",UserId="123456",DisplayName="Teste offline"};
        store.Save(secret);Check(store.Load().Session==secret.Session,"DPAPI round trip");
        string path=Path.Combine(root,"telegram-session.dpapi");
        Check(!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains(secret.Session),"Session not stored in plaintext");
        secret.DisplayName="Teste 2";store.Save(secret);Check(File.Exists(path+".bak")&&store.Load().DisplayName=="Teste 2","Encrypted backup and replacement");
        byte[] valid=File.ReadAllBytes(path);File.WriteAllText(path,"corrupt");Reject(()=>store.Load(),"Corrupt session rejected");Check(File.ReadAllText(path)=="corrupt","Corrupt session preserved");File.WriteAllBytes(path,valid);
        store.Forget();Check(!File.Exists(path)&&!File.Exists(path+".bak"),"Forget removes current and backup");
    }
    private static void ApplicationConfiguration(string root)
    {
        DirectoryAt(root,"telegram");var config=new TelegramApplicationStore(root);var sessions=new ProtectedSessionStore(root);
        Reject(()=>config.Resolve(sessions),"Phone login fails closed without app registration");
        sessions.Save(new SessionSecrets{ApiId=123,ApiHash=new string('a',32),Session="SYNTHETIC",UserId="123",DisplayName="Offline"});
        Check(config.Resolve(sessions).ApiId==123,"Existing session supports phone login without retyping app credentials");
        var identity=new TelegramApplicationCredentials{ApiId=456,ApiHash=new string('B',32)};config.Save(identity);
        Check(config.Load().ApiHash==new string('b',32)&&config.Resolve(sessions).ApiId==456,"Configured application owns new login identity");
        string path=Path.Combine(root,"telegram/application.dpapi");Check(!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains(new string('b',32)),"Application identity protected at rest");
        config.Save(identity);Check(File.Exists(path+".bak"),"Application config replacement preserves encrypted backup");
        Reject(()=>config.Save(new TelegramApplicationCredentials{ApiId=0,ApiHash="bad"}),"Invalid application config cannot replace working identity");
        Check(config.Load().ApiId==456,"Previous app configuration preserved after invalid update");
        File.WriteAllText(path,"damaged");Reject(()=>config.Resolve(sessions),"Corrupt app configuration does not silently switch to session identity");
        File.Delete(path);Reject(()=>config.Resolve(sessions),"Missing main application config with backup fails closed");
    }
    private static void MultipleAccounts(string root)
    {
        var first=new SessionSecrets{ApiId=123,ApiHash=new string('a',32),Session="SYNTHETIC_ACCOUNT_ONE",UserId="111",DisplayName="Antonio"};
        var second=new SessionSecrets{ApiId=456,ApiHash=new string('b',32),Session="SYNTHETIC_ACCOUNT_TWO",UserId="222",DisplayName="Work"};
        var old=new ProtectedSessionStore(root);old.Save(first);var accounts=new TelegramAccounts(root);
        Check(accounts.List().Count==1&&accounts.SelectedId=="111"&&!old.Exists,"Legacy session migrated after durable vault write");
        accounts.SaveAccount(second,"Trabalho");accounts.Rename("111","Pessoal 日本語");accounts.Select("111");
        accounts=new TelegramAccounts(root);Check(accounts.List().Count==2&&accounts.SelectedId=="111"&&accounts.Get("111").Alias=="Pessoal 日本語","Multiple sessions, aliases and selection survive restart");
        Check(accounts.Get("111").Secrets.ApiId==123&&accounts.Get("222").Secrets.ApiId==456,"Application credentials remain scoped to each account");
        accounts.SetStorage("111",new StorageChannel{Id="777",AccessHash="888",Title="Pessoal"});accounts.SetStorage("222",new StorageChannel{Id="999",AccessHash="-100",Title="Trabalho"});
        accounts=new TelegramAccounts(root);Check(accounts.Get("111").Storage.Id=="777"&&accounts.Get("222").Storage.Id=="999","Dedicated channel persisted independently per account");
        var snapshot=accounts.Get("111");snapshot.Storage.Id="999";Check(accounts.Get("111").Storage.Id=="777","Destination snapshot cannot alter persisted account");
        Reject(()=>accounts.SetStorage("missing",snapshot.Storage),"Destination cannot be assigned to unknown account");
        Reject(()=>accounts.SetStorage("111",new StorageChannel{Id="0777",AccessHash="888",Title="Invalid"}),"Noncanonical destination identity rejected");
        var detached=accounts.Get("111");detached.Secrets.Session="tampered";Check(accounts.Get("111").Secrets.Session==first.Session,"Caller cannot mutate vault through a snapshot");
        first.Session="SYNTHETIC_REFRESHED";accounts.SaveAccount(first,null);Check(accounts.List().Count==2&&accounts.Get("111").Alias=="Pessoal 日本語","Relogin updates same identity without duplicate or lost alias");
        Check(accounts.Get("111").Storage.Id=="777","Relogin preserves channel choice");
        Reject(()=>accounts.Rename("111",new string('x',81)),"Long alias rejected without truncation");Reject(()=>accounts.Rename("111","bad\u202Ename"),"Directional control in account alias rejected");
        Reject(()=>accounts.Select("missing"),"Unknown account selection rejected");
        string path=Path.Combine(root,"telegram-accounts.dpapi");Check(!Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains("SYNTHETIC"),"Multi-account sessions encrypted on disk");
        using(var held=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))Reject(()=>accounts.Rename("111","Lost"),"Failed rename preserves previous vault");
        Check(accounts.Get("111").Alias=="Pessoal 日本語"&&new TelegramAccounts(root).Get("111").Alias=="Pessoal 日本語","Failed update preserves memory and disk identity");
        string content=Path.Combine(root,"keep-file.bin");File.WriteAllText(content,"PRESERVE_FILES");
        accounts.Remove("111");accounts=new TelegramAccounts(root);Check(accounts.List().Count==1&&accounts.Get("222").Secrets.Session==second.Session&&accounts.SelectedId=="222","Remove one account preserves other authentication");
        Check(File.ReadAllText(content)=="PRESERVE_FILES","Removing authentication never deletes local file content");
        var entropy=Encoding.UTF8.GetBytes("LumeDrive.Telegram.Accounts.v1");string backup=Encoding.UTF8.GetString(System.Security.Cryptography.ProtectedData.Unprotect(File.ReadAllBytes(path+".bak"),entropy,System.Security.Cryptography.DataProtectionScope.CurrentUser));
        Check(!backup.Contains("SYNTHETIC_REFRESHED")&&backup.Contains(second.Session),"Removed session excluded from encrypted backup");
        accounts.Remove("222");Check(new TelegramAccounts(root).List().Count==0&&!old.Exists,"Removing last account does not resurrect legacy session");
        Reject(()=>accounts.Remove("222"),"Repeated removal cannot target another account");
        File.Delete(path);Reject(()=>new TelegramAccounts(root),"Missing account main with backup fails closed");
    }
    private static void BundledApplication(string root)
    {
        DirectoryAt(root,"telegram");
        Func<Stream> bundled=()=>new MemoryStream(Encoding.UTF8.GetBytes(ProtocolJson.Write(new TelegramApplicationCredentials{ApiId=789,ApiHash=new string('C',32)})));
        var config=new TelegramApplicationStore(root,bundled);var accounts=new TelegramAccounts(root);
        Check(config.Exists&&config.Load().ApiId==789&&config.Load().ApiHash==new string('c',32),"Bundled registration loads on clean installation without DPAPI");
        Check(accounts.ResolveApplication(config).ApiId==789&&accounts.List().Count==0,"New users share application registration without sharing accounts");
        Check(!File.Exists(Path.Combine(root,"telegram/application.dpapi"))&&!File.Exists(Path.Combine(root,"ConfigureTelegram.exe")),"No local configuration or setup executable needed");
        config.Save(new TelegramApplicationCredentials{ApiId=456,ApiHash=new string('a',32)});
        Check(config.Load().ApiId==456,"Explicit local registration takes precedence over bundled registration");
        config.Save(new TelegramApplicationCredentials{ApiId=456,ApiHash=new string('a',32)});
        string path=Path.Combine(root,"telegram/application.dpapi");File.WriteAllText(path,"damaged");Reject(()=>config.Load(),"Corrupt override never silently falls back to bundled identity");File.Delete(path);Reject(()=>config.Load(),"Missing override with backup never silently falls back to bundled identity");
        string clean=DirectoryAt(root,"clean");
        Reject(()=>new TelegramApplicationStore(clean,()=>new MemoryStream(new byte[16385])).Load(),"Oversized embedded registration rejected");
        Reject(()=>new TelegramApplicationStore(clean,()=>new MemoryStream(Encoding.UTF8.GetBytes("{}"))).Load(),"Malformed embedded registration rejected");
        Check(TelegramBridge.ResolveRuntime(root,"runtime/node.exe")==Path.GetFullPath(Path.Combine(root,"runtime/node.exe")),"Bundled runtime resolved independently of working directory");
        Reject(()=>TelegramBridge.ResolveRuntime(root,"../outside/node.exe"),"Relative runtime cannot escape application directory");
        Reject(()=>TelegramBridge.ResolveRuntime(root,"C:node.exe"),"Drive-relative runtime rejected");
        Reject(()=>TelegramBridge.ResolveRuntime(root,"\\node.exe"),"Root-relative runtime rejected");
    }
    private static void Translations(string root)
    {
        L.Initialize(root);Check(L.Code=="en","English default on new installation");L.Set("pt");L.Initialize(root);Check(L.Code=="pt","Existing Portuguese preference retained");Check(L.Languages.Length==10,"Ten requested languages available");
        foreach(var language in L.Languages){L.Set(language.Code);foreach(string key in L.Keys){string result=L.T(key);Check(!string.IsNullOrWhiteSpace(result),"Nonempty translation "+language.Code);var expected=System.Text.RegularExpressions.Regex.Matches(key,@"\{\d+\}").Cast<System.Text.RegularExpressions.Match>().Select(x=>x.Value).OrderBy(x=>x).ToArray();var actual=System.Text.RegularExpressions.Regex.Matches(result,@"\{\d+\}").Cast<System.Text.RegularExpressions.Match>().Select(x=>x.Value).OrderBy(x=>x).ToArray();Check(expected.SequenceEqual(actual),"Format placeholders preserved "+language.Code);}
            Check(L.T("Criado por Antonio Fradique").Contains("Antonio Fradique"),"Author identity preserved "+language.Code);
        }
        L.Set("ar");L.Initialize(root);Check(L.Code=="ar","Language selection persists");Reject(()=>L.Set("unsupported"),"Unsupported language rejected");Check(L.Code=="ar","Invalid selection does not change language");L.Set("pt");
    }
    private static void Provisioning(string root)
    {
        var protocol=new StorageProvisioning(DirectoryAt(root,"protocol"));
        var missing=new System.Collections.Generic.Dictionary<string,object>{{"state","missing"}};
        var channel=new System.Collections.Generic.Dictionary<string,object>{{"id","777"},{"accessHash","888"},{"title","Lume Drive"}};
        var found=new System.Collections.Generic.Dictionary<string,object>{{"state","found"},{"storage",channel}};
        int creates=0;
        Func<string,System.Collections.Generic.Dictionary<string,object>,System.Threading.Tasks.Task<System.Collections.Generic.Dictionary<string,object>>> success=(op,request)=>{
            Check((string)request["expectedUserId"]=="123","Provisioning bound to authenticated account");
            if(op=="find-storage")return System.Threading.Tasks.Task.FromResult(missing);
            Check(op=="create-storage"&&new StorageProvisioning(Path.Combine(root,"protocol")).IsPending("123"),"Durable intent exists immediately before create");creates++;return System.Threading.Tasks.Task.FromResult(channel);
        };
        Reject(()=>protocol.PrepareAsync("123",(op,r)=>{throw new TelegramFailure("OPERATION_FAILED","synthetic discovery error");}).GetAwaiter().GetResult(),"Discovery failure surfaced");
        Check(!protocol.IsPending("123"),"Discovery failure does not block later automatic creation");
        Reject(()=>protocol.PrepareAsync("123",(op,r)=>{if(op=="find-storage")return System.Threading.Tasks.Task.FromResult(missing);throw new TelegramFailure("STORAGE_NOT_CREATED_TTL_PERIOD_INVALID","rejected");}).GetAwaiter().GetResult(),"Definite rejection surfaced");
        Check(!new StorageProvisioning(Path.Combine(root,"protocol")).IsPending("123"),"Definite rejection clears intent");
        Check(protocol.PrepareAsync("123",success).GetAwaiter().GetResult().Title=="Lume Drive"&&creates==1,"Automatic creation succeeds after discovery or rejection failure");
        Check(protocol.IsPending("123"),"Intent retained until destination is durably saved");
        Reject(()=>protocol.PrepareAsync("123",success).GetAwaiter().GetResult(),"Uncertain creation is not repeated");Check(creates==1,"No duplicate create after uncertainty");
        Check(protocol.PrepareAsync("123",(op,r)=>{Check(op=="find-storage","Recovery only discovers");return System.Threading.Tasks.Task.FromResult(found);}).GetAwaiter().GetResult().Id=="777","Interrupted creation recovered by discovery");
        protocol.Complete("123");Check(!protocol.IsPending("123"),"Saved selection completes setup");
        protocol.Begin("123");Check(protocol.PrepareAsync("123",success,true).GetAwaiter().GetResult().Id=="777"&&creates==2,"User-confirmed recovery can retry only after discovery");protocol.Complete("123");
        var pending=new StorageProvisioning(root);Check(!pending.IsPending("123"),"New account can provision");pending.Begin("123");Check(new StorageProvisioning(root).IsPending("123"),"Intent survives interrupted creation");Check(!pending.IsPending("456"),"Intent scoped to account");pending.Begin("123");pending.Begin("456");pending.Complete("123");Check(!new StorageProvisioning(root).IsPending("123")&&new StorageProvisioning(root).IsPending("456"),"Completion preserves other intents");Reject(()=>pending.Begin("../bad"),"Invalid account rejected");string path=Path.Combine(root,"telegram-channel-creation.json");File.Delete(path);Reject(()=>new StorageProvisioning(root),"Missing intent with backup fails closed");File.WriteAllText(path,"{}");Reject(()=>new StorageProvisioning(root),"Corrupt intent fails closed");
    }
    private static void Journals(string root)
    {
        var item=new LibraryItem{Id=new string('b',32),Name="ação.txt",Size=7,Sha256=new string('c',64)};
        var journal=new TransferJournal(root);var record=journal.Begin("123",item,"777");
        var reopened=new TransferJournal(root);Check(reopened.UncertainCount("123")==1,"Interrupted send remains uncertain after restart");
        Reject(()=>reopened.Begin("123",item,"777"),"Uncertain send blocks duplicate");
        var remote=new RemoteFile{MessageId=44,ChannelId="777",UploadId=record.UploadId,Name=item.Name,Size=item.Size,Sha256=item.Sha256};
        reopened.Reconcile("456",new[]{remote});Check(reopened.UncertainCount("123")==1,"Other account cannot confirm send");
        remote.ChannelId="999";reopened.Reconcile("123",new[]{remote});Check(reopened.UncertainCount("123","777")==1,"Same receipt in another channel cannot confirm send");remote.ChannelId="777";
        remote.Size++;reopened.Reconcile("123",new[]{remote});Check(reopened.UncertainCount("123")==1,"Mismatched receipt cannot confirm send");
        remote.Size--;reopened.Reconcile("123",new[]{remote});Check(reopened.UncertainCount("123")==0,"Exact receipt reconciles send");
        var next=reopened.Begin("123",item,"777");reopened.NotSent(next);var retry=reopened.Begin("123",item,"777");Check(retry.UploadId!=next.UploadId,"Explicit retry allowed only after not-sent result");
        reopened.Begin("456",item,"777");Check(reopened.UncertainCount("456")==1,"Account-scoped send state");
        string path=Path.Combine(root,"telegram-transfers.json");File.Delete(path);Reject(()=>new TransferJournal(root),"Missing main with backup fails closed");
        var downloads=new DownloadJournal(root);string stage=Guid.NewGuid().ToString("N")+".bin";
        var pending=downloads.Register(stage,remote,"123");Check(!new DownloadJournal(root).Pending.Single().Ready,"Download starts quarantined durably");
        downloads.MarkReady(pending);Check(new DownloadJournal(root).Pending.Single().Ready,"Validated download ready after reopen");
        Reject(()=>downloads.Register("../outside.bin",remote,"123"),"Download traversal rejected");
        downloads.Complete(pending);Check(new DownloadJournal(root).Pending.Count==0,"Successful local import record removed");
        File.Delete(Path.Combine(root,"telegram-downloads.json"));Reject(()=>new DownloadJournal(root),"Missing download main with backup fails closed");
    }
    private static void Names(string root)
    {
        var raw=new Dictionary<string,object>{{"messageId",1},{"channelId","777"},{"uploadId",new string('a',32)},{"name","remote:name.txt"},{"size",0},{"sha256",new string('b',64)}};
        var remote=RemoteFile.Parse(raw);Check(remote.Name=="remote:name.txt","Listing preserves remote name");
        using(var store=new LibraryStore(root)){Reject(()=>store.ValidateNewRootName(remote.Name),"Windows-invalid name rejected at local boundary");}
        raw["name"]=new string('x',300);Check(RemoteFile.Parse(raw).Name.Length==300,"Long metadata does not break pagination");
        raw["name"]=new string('é',201);Reject(()=>RemoteFile.Parse(raw),"Metadata UTF8 byte bound");
        Reject(()=>ProtocolJson.Read("{secret: malformed"),"Malformed private protocol rejected");
    }
    private static void Recovery(string root)
    {
        byte[] bytes=Encoding.UTF8.GetBytes("offline recovery");string hash;using(var sha=System.Security.Cryptography.SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        string name=Guid.NewGuid().ToString("N")+".bin",stage=DirectoryAt(root,"telegram-staging"),journalPath=Path.Combine(root,"telegram-downloads.json");
        var remote=new RemoteFile{Name="recovery.txt",Size=bytes.Length,Sha256=hash};
        var journal=new DownloadJournal(root);
        Directory.CreateDirectory(journalPath);
        Reject(()=>journal.Register(name,remote,"123"),"Registration persistence failure reported");
        Check(journal.Pending.Count==1&&journal.PersistencePending,"Failed persistence retains owned download in memory");
        Directory.Delete(journalPath);journal.Flush();Check(!journal.PersistencePending&&new DownloadJournal(root).Pending.Count==1,"Pending ownership can be persisted after failure");
        var pending=journal.Pending.Single();journal.MarkReady(pending);File.WriteAllBytes(Path.Combine(stage,name),bytes);
        string importedId;
        using(var store=new LibraryStore(root))
        {
            importedId=store.ImportVerifiedDownload(name,remote.Name,remote.Size,hash).Id;
            using(var locked=new FileStream(journalPath,FileMode.Open,FileAccess.Read,FileShare.Read))Reject(()=>journal.Complete(pending),"History commit failure after import reported");
            Check(journal.Pending.Count==1&&!File.Exists(Path.Combine(stage,name)),"Completed import remains pending on history failure");
        }
        journal=new DownloadJournal(root);pending=journal.Pending.Single();
        using(var store=new LibraryStore(root))
        {
            store.Rename(importedId,"renamed.txt");var completed=store.FindCompletedDownload(pending.StagingName,pending.Size,pending.Sha256);
            Check(completed.Id==importedId&&completed.Name=="renamed.txt","Catalog receipt survives restart and rename");journal.Complete(pending);
            Check(store.Items.Count==1&&new DownloadJournal(root).Pending.Count==0,"Reconciliation completes without duplicate import");
        }
    }
    private static void Bridge(string root,string application)
    {
        using(var bridge=new TelegramBridge(root,application))
        {
            Check(ProtocolJson.Text(bridge.CallAsync("status").GetAwaiter().GetResult(),"state")=="disconnected","Real helper starts offline");
            Reject(()=>bridge.CallAsync("unknown-test-op").GetAwaiter().GetResult(),"Unknown request rejected");
            Check(ProtocolJson.Text(bridge.CallAsync("status").GetAwaiter().GetResult(),"state")=="disconnected","Protocol survives operation failure");
            bridge.Cancel();Check(!bridge.IsRunning,"Owned helper stopped");
            Check(ProtocolJson.Text(bridge.CallAsync("status").GetAwaiter().GetResult(),"state")=="disconnected","Fresh helper after cancellation");
        }
        string fake=DirectoryAt(root,"fake-app"),telegram=DirectoryAt(fake,"telegram");DirectoryAt(telegram,"node_modules/teleproto");
        string configured=ProtocolJson.Text(ProtocolJson.Read(File.ReadAllText(Path.Combine(application,"telegram/runtime.json"))),"nodePath");
        File.WriteAllText(Path.Combine(telegram,"runtime.json"),ProtocolJson.Write(new {nodePath=TelegramBridge.ResolveRuntime(application,configured)}));
        File.Copy(Path.Combine(application,"tests/fixtures/progress-bridge.cjs"),Path.Combine(telegram,"bridge.cjs"));
        using(var bridge=new TelegramBridge(root,fake))
        {
            var result=bridge.CallAsync("pid").GetAwaiter().GetResult();
            using(var owned=Process.GetProcessById((int)ProtocolJson.Integer(result,"pid")))
            {
                try{bridge.CallAsync("hang",null,150).GetAwaiter().GetResult();throw new Exception("Timeout absent");}catch(TelegramFailure error){Check(error.Code=="TIMEOUT","Timeout classified");}
                Check(owned.WaitForExit(5000)&&!bridge.IsRunning,"Timed-out owned process exited");
            }
            Reject(()=>bridge.CallAsync("oversize").GetAwaiter().GetResult(),"Oversized response bounded");Check(!bridge.IsRunning,"Malformed helper stopped");
        }
        using(var bridge=new TelegramBridge(root,fake))
        {
            var events=new List<UploadProgress>();var result=bridge.CallAsync("upload",new Dictionary<string,object>{{"size",100}},60000,events.Add).GetAwaiter().GetResult();Check(events.Count==4&&events[1].SentBytes==42&&events.Last().Phase=="confirming"&&ProtocolJson.Flag(result,"done"),"Progress frames consumed before final response");
            foreach(string mode in new[]{"wrong-id","wrong-size","regress"}){Reject(()=>bridge.CallAsync("upload",new Dictionary<string,object>{{"size",100},{"mode",mode}},60000).GetAwaiter().GetResult(),"Invalid upload progress rejected: "+mode);Check(!bridge.IsRunning,"Invalid progress stops owned helper: "+mode);}
            var watch=Stopwatch.StartNew();try{bridge.CallAsync("upload",new Dictionary<string,object>{{"size",100},{"mode","hang-progress"}},250).GetAwaiter().GetResult();throw new Exception("Missing progress timeout");}catch(TelegramFailure ex){Check(ex.Code=="TIMEOUT"&&watch.ElapsedMilliseconds<5000,"Progress cannot reset the overall deadline");}
            Check(!bridge.IsRunning,"Progress timeout closes helper");
        }
        string invalid=Path.Combine(fake,"invalid.exe");File.WriteAllText(invalid,"not an executable");File.WriteAllText(Path.Combine(telegram,"runtime.json"),ProtocolJson.Write(new {nodePath=invalid}));
        using(var bridge=new TelegramBridge(root,fake)){Reject(()=>bridge.CallAsync("status").GetAwaiter().GetResult(),"Invalid runtime startup reported");Check(!bridge.IsRunning,"Failed startup leaves no unstarted process owner");bridge.Cancel();}
    }
    public static int Main(string[] args)
    {
        string root=Path.Combine(Path.GetTempPath(),"lume-host-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{string application=args.Length==1?Path.GetFullPath(args[0]):Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));Secrets(DirectoryAt(root,"secrets"));ApplicationConfiguration(DirectoryAt(root,"application"));BundledApplication(DirectoryAt(root,"bundled"));MultipleAccounts(DirectoryAt(root,"accounts"));Translations(DirectoryAt(root,"languages"));Provisioning(DirectoryAt(root,"provisioning"));Journals(DirectoryAt(root,"journals"));Names(DirectoryAt(root,"library"));Recovery(DirectoryAt(root,"recovery"));Bridge(DirectoryAt(root,"bridge"),application);Console.WriteLine("PASS "+checks+" host/localization checks; synthetic data, no Telegram connection.");return 0;}
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{Directory.Delete(root,true);}
    }
}
