using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace LumeDrive
{
    public sealed class BackupFile {public string Path {get;set;} public long Size {get;set;} public string Sha256 {get;set;}}
    public sealed class BackupManifest {public int Version {get;set;} public List<BackupFile> Files {get;set;}}
    public static class LocalBackup
    {
        public const long MaxBytes=100L*1024*1024*1024;
        private const int ManifestLimit=8*1024*1024;
        private static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=ManifestLimit,RecursionLimit=8};}
        private static bool Allowed(string name){return name=="catalog.json"||Regex.IsMatch(name??"",@"\Ablobs/[a-f0-9]{32}\.bin\z");}
        private static string Copy(Stream input,Stream output,long expected)
        {
            byte[] buffer=new byte[81920];long total=0;int count;
            using(var hash=SHA256.Create())
            {while((count=input.Read(buffer,0,buffer.Length))>0){total+=count;if(total>expected)throw new InvalidDataException("Backup inválido.");output.Write(buffer,0,count);hash.TransformBlock(buffer,0,count,null,0);}hash.TransformFinalBlock(new byte[0],0,0);if(total!=expected)throw new InvalidDataException("Backup inválido.");return BitConverter.ToString(hash.Hash).Replace("-","").ToLowerInvariant();}
        }
        public static void Create(LibraryStore library,string destination)
        {
            destination=Path.GetFullPath(destination);string root=library.RootPath.TrimEnd('\\')+"\\";
            if(destination.StartsWith(root,StringComparison.OrdinalIgnoreCase)||File.Exists(destination))throw new IOException("Escolhe outro nome. Já existe um ficheiro com esse nome.");
            AtomicFile.ValidatePath(destination);var files=library.Items.Where(x=>x.Kind=="file").ToList();
            var byPath=files.ToDictionary(x=>"blobs/"+x.Id+".bin");byte[] catalog=library.BackupCatalog();
            long total=catalog.Length;foreach(var file in files){if(file.Size>MaxBytes-total)throw new InvalidDataException("Backup excede 100 GiB.");total+=file.Size;}
            var manifest=new BackupManifest{Version=1,Files=new List<BackupFile>()};string temporary=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var archive=new ZipArchive(output,ZipArchiveMode.Create))
                {
                    var paths=new List<string>{"catalog.json"};paths.AddRange(byPath.Keys);
                    foreach(string path in paths)
                    {
                        LibraryItem item;byPath.TryGetValue(path,out item);string source=item==null?null:library.GetContentPath(item.Id);if(source!=null)AtomicFile.ValidatePath(source);
                        using(Stream input=item==null?(Stream)new MemoryStream(catalog):new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
                        using(var entry=archive.CreateEntry(path,CompressionLevel.Optimal).Open())
                        {long length=input.Length;string hash=Copy(input,entry,length);if(item!=null&&(length!=item.Size||hash!=item.Sha256))throw new InvalidDataException("Conteúdo ausente ou alterado.");manifest.Files.Add(new BackupFile{Path=path,Size=length,Sha256=hash});}
                    }
                    using(var entry=archive.CreateEntry("lume-backup.json").Open()){byte[] bytes=Encoding.UTF8.GetBytes(Json().Serialize(manifest));entry.Write(bytes,0,bytes.Length);}
                }
                File.Move(temporary,destination);
            }
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        private static BackupManifest Read(ZipArchive archive)
        {
            if(archive.Entries.Count>LibraryStore.MaxItems+2)throw new InvalidDataException("Backup inválido.");
            var index=archive.GetEntry("lume-backup.json");if(index==null||index.Length>ManifestLimit)throw new InvalidDataException("Backup inválido.");
            BackupManifest manifest;using(var input=index.Open())using(var copy=new MemoryStream()){Copy(input,copy,index.Length);manifest=Json().Deserialize<BackupManifest>(Encoding.UTF8.GetString(copy.ToArray()));}
            if(manifest==null||manifest.Version!=1||manifest.Files==null||manifest.Files.Count>LibraryStore.MaxItems+1)throw new InvalidDataException("Backup inválido.");
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
            foreach(var file in manifest.Files)
            {if(file==null||!Allowed(file.Path)||!names.Add(file.Path)||file.Size<0||file.Size>MaxBytes-total||!Regex.IsMatch(file.Sha256??"",@"\A[a-f0-9]{64}\z")||(file.Path=="catalog.json"&&file.Size>LibraryStore.MaxCatalogBytes))throw new InvalidDataException("Backup inválido.");total+=file.Size;var entry=archive.GetEntry(file.Path);if(entry==null||entry.Length!=file.Size)throw new InvalidDataException("Backup inválido.");}
            if(!names.Contains("catalog.json")||archive.Entries.Count!=names.Count+1||archive.Entries.Any(x=>x.FullName!="lume-backup.json"&&!names.Contains(x.FullName))||archive.Entries.Select(x=>x.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=archive.Entries.Count)throw new InvalidDataException("Backup inválido.");
            return manifest;
        }
        public static int Restore(LibraryStore library,string source,string folderName)
        {
            AtomicFile.ValidatePath(source);string stage=Path.Combine(library.RootPath,"backup-restore-"+Guid.NewGuid().ToString("N"));AtomicFile.ValidatePath(stage);
            bool owned=false;
            try
            {
                using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var archive=new ZipArchive(input,ZipArchiveMode.Read))
                {
                    var manifest=Read(archive);long total=manifest.Files.Sum(x=>x.Size);var drive=new DriveInfo(Path.GetPathRoot(stage));if(total>drive.AvailableFreeSpace/2)throw new IOException("Espaço insuficiente para restaurar.");
                    Directory.CreateDirectory(stage);owned=true;Directory.CreateDirectory(Path.Combine(stage,"blobs"));
                    foreach(var file in manifest.Files)
                    {string target=Path.Combine(stage,file.Path.Replace('/',Path.DirectorySeparatorChar));using(var entry=archive.GetEntry(file.Path).Open())using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None)){if(Copy(entry,output,file.Size)!=file.Sha256)throw new InvalidDataException("Backup inválido.");}}
                }
                using(var restored=new LibraryStore(stage)){if(restored.Items.Any(x=>x.SourcePath!=null))throw new InvalidDataException("Backup inválido.");return library.ImportBackup(restored,folderName);}
            }
            finally{if(owned)library.CleanupOwnedPath(stage,true);}
        }
    }
}
