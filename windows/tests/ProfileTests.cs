using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using LumeDrive;

internal static class ProfileTests
{
    static int checks;
    static void Check(bool condition,string label){if(!condition)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
    static void Reject(Action action,string label){bool failed=false;try{action();}catch{failed=true;}Check(failed,label);}
    static string Folder(string root,string name){string path=Path.Combine(root,name);Directory.CreateDirectory(path);return path;}
    static SessionSecrets Session(string id){return new SessionSecrets{ApiId=123,ApiHash=new string('a',32),Session="SYNTHETIC_PROFILE_"+id,UserId=id,DisplayName="Demo "+id};}
    static void Upgrade(string root)
    {
        string old=Folder(root,"old-app"),source=Folder(old,"data"),profile=Path.Combine(root,"persistent-profile");
        var accounts=new TelegramAccounts(source);accounts.SaveAccount(Session("111"),"Personal 日本語");accounts.SaveAccount(Session("222"),"Work");accounts.SetStorage("111",new StorageChannel{Id="777",AccessHash="888",Title="Lume Drive"});accounts.Select("111");new StorageProvisioning(source).Begin("222");
        File.WriteAllText(Path.Combine(source,"local-file.txt"),"preserve local library");byte[] original=File.ReadAllBytes(Path.Combine(source,"telegram-accounts.dpapi"));
        using(var store=new LibraryStore(source))using(var held=new PersistentProfile(profile))
        {
            Reject(()=>new PersistentProfile(profile),"Concurrent application version cannot acquire the same profile");
            held.ImportLocalIfNew(source);var migrated=new TelegramAccounts(profile);
            Check(migrated.List().Count==2&&migrated.SelectedId=="111","Multiple accounts and selection migrate together");
            Check(migrated.Get("111").Alias=="Personal 日本語"&&migrated.Get("111").Storage.Id=="777","Aliases and chosen private channel survive upgrade");
            Check(migrated.Get("111").Secrets.Session==Session("111").Session&&migrated.Get("222").Secrets.ApiHash==Session("222").ApiHash,"Authentication and application identity preserved");
            Check(new StorageProvisioning(profile).IsPending("222"),"Uncertain channel creation preserved across versions");
            Check(File.ReadAllBytes(Path.Combine(source,"telegram-accounts.dpapi")).SequenceEqual(original)&&File.Exists(Path.Combine(source,"local-file.txt")),"Old sessions and library are untouched by migration");
            Check(!File.Exists(Path.Combine(profile,"local-file.txt"))&&!Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(profile,"telegram-accounts.dpapi"))).Contains("SYNTHETIC"),"Only encrypted profile copied; local library stays separate");
            held.ImportLocalIfNew(source);Check(new TelegramAccounts(profile).List().Count==2,"Repeated startup does not duplicate accounts");
            migrated.Remove("111");migrated.Remove("222");held.ImportLocalIfNew(source);Check(new TelegramAccounts(profile).List().Count==0,"Removed accounts never return automatically from old data");
            Check(PersistentProfile.ImportAccounts(source,profile,true)==2,"Explicit recovery can import an old profile on request");
        }
        // This entire directory is a generated fixture underneath the temporary test root.
        Check(Path.GetFullPath(old).StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Deletion fixture stays inside test root");Directory.Delete(old,true);
        using(var next=new PersistentProfile(profile))Check(new TelegramAccounts(next.Root).Get("111").Secrets.Session==Session("111").Session,"Deleting previous application folder does not remove authentication");
        Check(PersistentProfile.DefaultRoot==Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LumeDrive","profile"),"Production profile path does not depend on executable location");
    }
    static void Recovery(string root)
    {
        string source=Folder(root,"source"),target=Folder(root,"target");var old=new TelegramAccounts(source);old.SaveAccount(Session("111"),"Old");old.SaveAccount(Session("222"),"Other");
        var current=new TelegramAccounts(target);var fresh=Session("111");fresh.Session="SYNTHETIC_NEWER_SESSION";current.SaveAccount(fresh,"Newer alias");
        using(var profile=new PersistentProfile(target))
        {
            using(var sourceStore=new LibraryStore(source))Reject(()=>PersistentProfile.ImportAccounts(source,target),"Recovery refuses a previous version that is still running");
            Check(PersistentProfile.ImportAccounts(source,target)==1,"Manual recovery adds only missing accounts");current=new TelegramAccounts(target);
            Check(current.Get("111").Secrets.Session==fresh.Session&&current.Get("111").Alias=="Newer alias"&&current.SelectedId=="111","Recovery never replaces a current session, alias or selection");
            Reject(()=>PersistentProfile.ImportAccounts(target,target),"Cannot recover profile into itself");
            byte[] before=File.ReadAllBytes(Path.Combine(target,"telegram-accounts.dpapi"));File.WriteAllText(Path.Combine(source,"telegram-accounts.dpapi"),"corrupt");Reject(()=>PersistentProfile.ImportAccounts(source,target),"Invalid source vault cannot replace current accounts");Check(before.SequenceEqual(File.ReadAllBytes(Path.Combine(target,"telegram-accounts.dpapi"))),"Failed recovery leaves current vault byte-identical");
            File.Delete(Path.Combine(source,"telegram-accounts.dpapi"));Reject(()=>PersistentProfile.ImportAccounts(source,target),"Missing primary with backup is not imported silently");
        }
        string legacy=Folder(root,"legacy"),legacyTarget=Folder(root,"legacy-target");var session=new ProtectedSessionStore(legacy);session.Save(Session("333"));var readOnly=new TelegramAccounts(legacy,true);Check(readOnly.List().Count==1&&session.Exists&&!File.Exists(Path.Combine(legacy,"telegram-accounts.dpapi")),"Legacy read-only snapshot does not migrate or remove source files");Reject(()=>readOnly.Select("333"),"Read-only source snapshot cannot write");
        using(var profile=new PersistentProfile(legacyTarget)){Check(PersistentProfile.ImportAccounts(legacy,legacyTarget)==1&&session.Exists,"Single-session legacy recovery leaves source session intact");}
        string broken=Folder(root,"broken-pending"),clean=Folder(root,"clean");new TelegramAccounts(broken).SaveAccount(Session("444"),"Uncertain");File.WriteAllText(Path.Combine(broken,"telegram-channel-creation.json"),"bad");using(var profile=new PersistentProfile(clean)){Reject(()=>PersistentProfile.ImportAccounts(broken,clean),"Invalid channel intent prevents publishing imported accounts");Check(!File.Exists(Path.Combine(clean,"telegram-accounts.dpapi")),"Failed intent validation publishes no session");}
        string partial=Folder(root,"partial"),partialTarget=Folder(root,"partial-target");new TelegramAccounts(partial).SaveAccount(Session("555"),"Pending");new StorageProvisioning(partial).Begin("555");new TelegramAccounts(partialTarget).Select(null);
        using(var profile=new PersistentProfile(partialTarget))
        {
            using(var held=new FileStream(Path.Combine(partialTarget,"telegram-accounts.dpapi"),FileMode.Open,FileAccess.Read,FileShare.Read))Reject(()=>PersistentProfile.ImportAccounts(partial,partialTarget),"Failed atomic vault write reports incomplete recovery");
            Check(new TelegramAccounts(partialTarget).List().Count==0&&new StorageProvisioning(partialTarget).IsPending("555"),"Interrupted import retains conservative creation intent without publishing accounts");
            Check(PersistentProfile.ImportAccounts(partial,partialTarget)==1&&new StorageProvisioning(partialTarget).IsPending("555"),"Explicit retry after interrupted import preserves uncertainty");
        }
    }
    static void Interface(string root,string output)
    {
        string library=Folder(root,"library"),profile=Folder(root,"profile");new TelegramAccounts(profile).SaveAccount(Session("666"),"Saved account");L.Initialize(library);var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        using(var held=new PersistentProfile(profile))using(var store=new LibraryStore(library))
        {
            var controller=new MainController(store,null,profile);var owner=controller.Window;owner.ShowInTaskbar=false;owner.ShowActivated=false;owner.WindowStartupLocation=WindowStartupLocation.Manual;owner.Left=-5000;owner.Top=-5000;owner.Show();Exception failure=null;
            owner.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{var window=owner.OwnedWindows.OfType<TelegramWindow>().Single();try{var flags=BindingFlags.NonPublic|BindingFlags.Instance;var picker=(ComboBox)typeof(TelegramWindow).GetField("accountPicker",flags).GetValue(window);var helper=(TelegramBridge)typeof(TelegramWindow).GetField("bridge",flags).GetValue(window);Check(picker.Items.Count==1&&((TelegramAccount)picker.SelectedItem).Secrets.UserId=="666","Application opens Telegram with persistent account despite empty portable library");Check(!helper.IsRunning,"Opening saved profile does not start Telegram automatically");if(output!=null){Directory.CreateDirectory(output);window.CaptureOffline(Path.Combine(output,"persistent-accounts.png"));}}catch(Exception e){failure=e;}finally{window.Close();}}));
            typeof(MainController).GetMethod("OpenTelegram",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(controller,null);owner.Close();if(failure!=null)throw failure;
            Check(!PersistentProfile.HasAccountFiles(library),"Production UI does not write sessions into portable library");
        }
        app.Shutdown();
    }
    [STAThread] static int Main(string[] args)
    {
        string root=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"lume-profile-tests-"+Guid.NewGuid().ToString("N")));Directory.CreateDirectory(root);
        try{Upgrade(Folder(root,"upgrade"));Recovery(Folder(root,"recovery"));Interface(Folder(root,"ui"),args.Length==1?Path.GetFullPath(args[0]):null);Console.WriteLine("PASS "+checks+" persistent profile checks; synthetic sessions, no Telegram connection.");return 0;}
        catch(Exception e){Console.Error.WriteLine(e.GetType().Name+": "+e.Message);return 1;}
        finally{if(root.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase))Directory.Delete(root,true);}
    }
}
