using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using LumeDrive;
internal static class BackupTests
{
    static int checks;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);checks++;}
    static void Reject(Action action,string name){bool rejected=false;try{action();}catch{rejected=true;}Check(rejected,name);}
    static void Damage(string good,string bad,Action<ZipArchive> action){File.Copy(good,bad);using(var zip=ZipFile.Open(bad,ZipArchiveMode.Update))action(zip);}
    public static int Main()
    {
        string root=Path.Combine(Path.GetTempPath(),"lume-backup-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            string backup=Path.Combine(root,"copy.lumebackup.zip"),source=Path.Combine(root,"original.txt");File.WriteAllText(source,"Teste de bytes: 日本語 e ação.");
            using(var library=new LibraryStore(Path.Combine(root,"library")))
            {
                var folder=library.CreateFolder(null,"Documents");library.CreateFolder(folder.Id,"Empty");library.ImportPaths(new[]{source},folder.Id);
                var file=library.Items.Single(x=>x.Kind=="file");library.ToggleFavorite(file.Id);library.SetArchived(file.Id,true);
                var trash=library.CreateFolder(null,"Deleted");library.CreateFolder(trash.Id,"Nested");library.Trash(trash.Id);
                File.WriteAllText(Path.Combine(library.RootPath,"telegram-accounts.dpapi"),"synthetic-session");File.WriteAllText(Path.Combine(library.RootPath,"language.txt"),"pt");
                LocalBackup.Create(library,backup);Check(File.Exists(backup),"Manual archive created");
                using(var zip=ZipFile.OpenRead(backup)){Check(zip.Entries.Count==3,"Only manifest, catalog and one blob");Check(!zip.Entries.Any(x=>x.FullName.Contains("dpapi")||x.FullName.Contains("language")),"Credentials and settings excluded");}
                byte[] before=File.ReadAllBytes(backup);Reject(()=>LocalBackup.Create(library,backup),"No overwrite");Check(File.ReadAllBytes(backup).SequenceEqual(before),"Existing backup preserved");
                Reject(()=>LocalBackup.Create(library,Path.Combine(library.RootPath,"recursive.zip")),"No backup inside library");
                int count=library.Items.Count;Check(LocalBackup.Restore(library,backup,"Restored")==count+1,"Complete additive restore");
                var container=library.Items.Single(x=>x.Name=="Restored");var restoredFile=library.Items.Single(x=>x.Kind=="file"&&x.Id!=file.Id);
                Check(restoredFile.Favorite&&restoredFile.Archived&&restoredFile.DownloadReceipt==null,"Flags retained; transfer receipts excluded");
                Check(File.ReadAllBytes(library.GetContentPath(restoredFile.Id)).SequenceEqual(File.ReadAllBytes(source)),"Exact content restored");
                var restoredFolder=library.Items.Single(x=>x.ParentId==container.Id&&x.Name=="Documents");Check(restoredFile.ParentId==restoredFolder.Id&&library.Items.Any(x=>x.Name=="Empty"&&x.ParentId==restoredFolder.Id),"Hierarchy and empty folder restored");
                var restoredTrash=library.Items.Single(x=>x.ParentId==container.Id&&x.Name=="Deleted");Check(restoredTrash.Trashed&&library.Items.Single(x=>x.ParentId==restoredTrash.Id).TrashRootId==restoredTrash.Id,"Trash identity remapped");
                Check(library.Items.Any(x=>x.Id==file.Id)&&File.ReadAllText(Path.Combine(library.RootPath,"telegram-accounts.dpapi"))=="synthetic-session"&&File.ReadAllText(Path.Combine(library.RootPath,"language.txt"))=="pt","Existing library, session and preference preserved");
                byte[] catalog=File.ReadAllBytes(Path.Combine(library.RootPath,"catalog.json"));int blobs=Directory.GetFiles(Path.Combine(library.RootPath,"blobs")).Length;
                string corrupt=Path.Combine(root,"corrupt.zip");Damage(backup,corrupt,z=>{var entry=z.Entries.Single(x=>x.FullName.StartsWith("blobs/"));string name=entry.FullName;long size=entry.Length;entry.Delete();using(var output=z.CreateEntry(name).Open())output.Write(new byte[(int)size],0,(int)size);});
                Reject(()=>LocalBackup.Restore(library,corrupt,"Corrupt"),"Corrupt content rejected");
                string traversal=Path.Combine(root,"traversal.zip");Damage(backup,traversal,z=>z.CreateEntry("../escape.txt"));Reject(()=>LocalBackup.Restore(library,traversal,"Traversal"),"Traversal entry rejected");
                string duplicate=Path.Combine(root,"duplicate.zip");Damage(backup,duplicate,z=>z.CreateEntry("catalog.json"));Reject(()=>LocalBackup.Restore(library,duplicate,"Duplicate"),"Duplicate entry rejected");
                string missing=Path.Combine(root,"missing.zip");Damage(backup,missing,z=>z.Entries.Single(x=>x.FullName.StartsWith("blobs/")).Delete());Reject(()=>LocalBackup.Restore(library,missing,"Missing"),"Missing blob rejected");
                using(var locked=new FileStream(Path.Combine(library.RootPath,"catalog.json"),FileMode.Open,FileAccess.Read,FileShare.Read))Reject(()=>LocalBackup.Restore(library,backup,"Locked"),"Commit failure rolls back");
                Check(File.ReadAllBytes(Path.Combine(library.RootPath,"catalog.json")).SequenceEqual(catalog)&&Directory.GetFiles(Path.Combine(library.RootPath,"blobs")).Length==blobs,"All failed restores preserve library");
                Check(!Directory.GetDirectories(library.RootPath,"backup-restore-*").Any()&&!Directory.GetDirectories(library.RootPath,"staging-*").Any(),"Owned staging removed");
            }
            using(var empty=new LibraryStore(Path.Combine(root,"empty"))){string archive=Path.Combine(root,"empty.zip");LocalBackup.Create(empty,archive);Check(LocalBackup.Restore(empty,archive,"Empty restore")==1,"Empty library roundtrip");}
            Console.WriteLine("PASS "+checks+" backup checks; synthetic local files only.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{Directory.Delete(root,true);}
    }
}
