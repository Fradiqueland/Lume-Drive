using System;
using System.IO;
using System.Linq;

namespace LumeDrive
{
    // One Windows user owns the encrypted profile across all application versions.
    // Constructors in offline tests receive isolated roots and never use DefaultRoot.
    public sealed class PersistentProfile : IDisposable
    {
        private FileStream profileLock;
        public string Root {get;private set;}
        public static string DefaultRoot {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LumeDrive","profile");}}
        public PersistentProfile(string root)
        {
            Root=Path.GetFullPath(root);AtomicFile.ValidatePath(Root);Directory.CreateDirectory(Root);
            string path=Path.Combine(Root,"profile.lock");AtomicFile.ValidatePath(path);
            try{profileLock=new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
            catch(IOException){throw new IOException("Fecha as outras janelas do Lume Drive antes de abrir esta versão.");}
        }
        public static bool HasAccountFiles(string root)
        {return new[]{"telegram-accounts.dpapi","telegram-accounts.dpapi.bak","telegram-session.dpapi","telegram-session.dpapi.bak"}.Any(name=>File.Exists(Path.Combine(root,name)));}
        public void ImportLocalIfNew(string libraryRoot)
        {
            if(HasAccountFiles(Root)||!HasAccountFiles(libraryRoot))return;
            ImportAccounts(libraryRoot,Root,true);
        }
        public static int ImportAccounts(string source,string destination,bool sourceAlreadyLocked=false)
        {
            source=Path.GetFullPath(source);destination=Path.GetFullPath(destination);AtomicFile.ValidatePath(source);AtomicFile.ValidatePath(destination);
            if(string.Equals(source.TrimEnd('\\'),destination.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)||!HasAccountFiles(source))throw new IOException("Escolhe a pasta da versão anterior ou a respetiva pasta data.");
            FileStream held=null;
            try
            {
                string sourceLock=Path.Combine(source,"library.lock");AtomicFile.ValidatePath(sourceLock);
                if(!sourceAlreadyLocked&&File.Exists(sourceLock))held=new FileStream(sourceLock,FileMode.Open,FileAccess.Read,FileShare.None);
                var previous=new TelegramAccounts(source,true);var current=new TelegramAccounts(destination);
                var pending=new StorageProvisioning(source);var target=new StorageProvisioning(destination);
                var added=previous.List().Where(x=>current.Get(x.Secrets.UserId)==null).ToList();
                if(current.List().Count+added.Count>100)throw new IOException("Ficheiro de contas demasiado grande.");
                // Conservatively preserve unresolved channel creation before publishing sessions.
                // A crash between writes cannot trigger automatic duplicate channel creation.
                foreach(var account in added)if(pending.IsPending(account.Secrets.UserId))target.Begin(account.Secrets.UserId);
                return current.ImportMissing(previous);
            }
            finally{if(held!=null)held.Dispose();}
        }
        public void Dispose(){if(profileLock!=null){profileLock.Dispose();profileLock=null;}}
    }
}
