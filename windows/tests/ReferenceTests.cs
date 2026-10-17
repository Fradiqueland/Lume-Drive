using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using LumeDrive;
internal static class ReferenceTests
{
    static int checks;
    static void Check(bool value,string name){if(!value)throw new Exception(name);checks++;}
    static void Reject(Action action,string name){bool failed=false;try{action();}catch{failed=true;}Check(failed,name);}
    public static int Main()
    {
        string owned=Path.Combine(Path.GetTempPath(),"lume-reference-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(owned);
        try
        {
            string root=Path.Combine(owned,"library"),source=Path.Combine(owned,"linked.txt"),moved=Path.Combine(owned,"moved.txt");File.WriteAllText(source,"original bytes");string id;
            using(var store=new LibraryStore(root))
            {
                Check(store.ReferencePaths(new[]{source},null)==1,"Reference import succeeds");var item=store.Items.Single();id=item.Id;
                Check(item.SourcePath==source&&item.BlobName==null&&Directory.GetFiles(Path.Combine(root,"blobs")).Length==0,"Reference stores path and no duplicate bytes");
                var folder=store.CreateFolder(null,"Folder");store.Move(id,folder.Id);Check(store.GetContentPath(id)==source&&File.Exists(source),"Library move preserves external source");
                var before=File.ReadAllBytes(Path.Combine(root,"catalog.json"));Reject(()=>store.ReferencePaths(new[]{moved},null),"Missing source rejected");Check(before.SequenceEqual(File.ReadAllBytes(Path.Combine(root,"catalog.json"))),"Failed reference leaves catalogue unchanged");
                store.Trash(id);store.Restore(id);Check(File.Exists(source),"Trash and restore preserve original");
                string second=Path.Combine(owned,"second.txt");File.WriteAllText(second,"second");Reject(()=>store.ReferencePaths(new[]{second,moved},null),"Partial batch rejected");Check(store.Items.Count==2,"Partial reference batch rolls back");
                File.Move(source,moved);Reject(()=>store.GetContentPath(id),"Moved original is unavailable");
            }
            using(var store=new LibraryStore(root))
            {
                Check(store.Items.Any(x=>x.Id==id),"Missing original does not prevent reopening library");store.UseOriginal(id,moved);Check(store.GetContentPath(id)==moved,"Moved identical original can be relinked");
                File.WriteAllText(moved,"modified bytes");Reject(()=>store.GetContentPath(id),"Changed reference cannot silently be exported");File.WriteAllText(moved,"original bytes");
                string backup=Path.Combine(owned,"reference.zip");LocalBackup.Create(store,backup);
                using(var zip=ZipFile.OpenRead(backup))using(var reader=new StreamReader(zip.GetEntry("catalog.json").Open()))Check(!reader.ReadToEnd().Contains("SourcePath"),"Backup strips external paths");
                Check(Directory.GetFiles(Path.Combine(root,"blobs")).Length==0,"Explicit backup does not populate blobs");
                store.Trash(id);store.DeletePermanently(id);Check(File.ReadAllText(moved)=="original bytes","Permanent removal never deletes source");
                store.ImportPaths(new[]{moved},null);var copy=store.Items.Single(x=>x.Kind=="file");string blob=store.GetContentPath(copy.Id);
                File.WriteAllText(source,"different");Reject(()=>store.UseOriginal(copy.Id,source),"Different original cannot replace owned copy");Check(File.Exists(blob),"Failed replacement preserves owned content");
                using(var held=new FileStream(Path.Combine(root,"catalog.json"),FileMode.Open,FileAccess.Read,FileShare.Read))Reject(()=>store.UseOriginal(copy.Id,moved),"Failed catalogue replacement aborts conversion");Check(File.Exists(blob)&&store.Items.Single(x=>x.Id==copy.Id).SourcePath==null,"Commit failure preserves copy and metadata");
                store.UseOriginal(copy.Id,moved);Check(!File.Exists(blob)&&store.GetContentPath(copy.Id)==moved&&!store.HasPendingDeletion,"Verified conversion removes only owned duplicate");
                Reject(()=>store.ReferencePaths(new[]{Path.Combine(root,"catalog.json")},null),"Library cannot reference its own state");
                File.Delete(moved);Reject(()=>LocalBackup.Create(store,Path.Combine(owned,"missing.zip")),"Backup refuses missing original");Check(!File.Exists(Path.Combine(owned,"missing.zip"))&&!Directory.GetFiles(owned,"*.tmp").Any(),"Failed backup leaves no incomplete archive");
                LocalBackup.Restore(store,backup,"Restored");var restored=store.Items.Single(x=>x.Kind=="file"&&x.Id!=copy.Id);Check(restored.SourcePath==null&&File.ReadAllText(store.GetContentPath(restored.Id))=="original bytes","Reference backup restores self-contained content without original");
            }
            string tree=Path.Combine(owned,"tree");Directory.CreateDirectory(Path.Combine(tree,"empty"));File.WriteAllText(Path.Combine(tree,"child.txt"),"child");
            using(var store=new LibraryStore(Path.Combine(owned,"tree-library"))){Check(store.ReferencePaths(new[]{tree},null)==3,"Reference import preserves recursive and empty folders");Check(!Directory.GetFiles(Path.Combine(store.RootPath,"blobs")).Any(),"Recursive references create no blobs");}
            using(var store=new LibraryStore(Path.Combine(owned,"malicious-library")))
            {
                store.ReferencePaths(new[]{source},null);byte[] catalog=File.ReadAllBytes(Path.Combine(store.RootPath,"catalog.json"));string digest;using(var hash=SHA256.Create())digest=BitConverter.ToString(hash.ComputeHash(catalog)).Replace("-","").ToLowerInvariant();
                string archive=Path.Combine(owned,"external-reference-backup.zip");using(var zip=ZipFile.Open(archive,ZipArchiveMode.Create))
                {
                    using(var stream=zip.CreateEntry("catalog.json").Open())stream.Write(catalog,0,catalog.Length);
                    var manifest=new BackupManifest{Version=1,Files=new System.Collections.Generic.List<BackupFile>{new BackupFile{Path="catalog.json",Size=catalog.Length,Sha256=digest}}};byte[] data=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(manifest));using(var stream=zip.CreateEntry("lume-backup.json").Open())stream.Write(data,0,data.Length);
                }
                Reject(()=>LocalBackup.Restore(store,archive,"Unsafe"),"Backup cannot import arbitrary external references even with valid manifest");Check(store.Items.Count==1&&!Directory.GetFiles(Path.Combine(store.RootPath,"blobs")).Any()&&File.ReadAllText(source)=="different","Rejected external backup preserves library and original");
            }
            Console.WriteLine("PASS "+checks+" reference and backup checks; synthetic local files only.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{if(Path.GetFullPath(owned).StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(owned).StartsWith("lume-reference-tests-"))Directory.Delete(owned,true);}
    }
}
