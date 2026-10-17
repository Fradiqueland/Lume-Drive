using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace LumeDrive
{
    public sealed class TemporaryPreview
    {
        public string Id {get;private set;}
        public string DirectoryPath {get;private set;}
        public string FilePath {get;private set;}
        public TemporaryPreview(string libraryRoot)
        {
            Id=Guid.NewGuid().ToString("N");DirectoryPath=Path.Combine(libraryRoot,"preview-cache",Id);
            AtomicFile.ValidatePath(DirectoryPath);Directory.CreateDirectory(DirectoryPath);
            File.WriteAllText(Path.Combine(DirectoryPath,"owner.txt"),"LUME_PREVIEW_V1:"+Id);
            FilePath=Path.Combine(DirectoryPath,"payload.bin");
        }
        public void VerifyAndName(RemoteFile file)
        {
            AtomicFile.ValidatePath(FilePath);
            using(var input=new FileStream(FilePath,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var sha=SHA256.Create())
            {if(input.Length!=file.Size||BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant()!=file.Sha256)throw new InvalidDataException("Conteúdo ausente ou alterado.");}
            string ext=Path.GetExtension(file.Name).ToLowerInvariant();
            if(ext.Length<2||ext.Length>12||ext.Skip(1).Any(c=>!(c>='a'&&c<='z'||c>='0'&&c<='9')))ext=".bin";
            string next=Path.Combine(DirectoryPath,"content"+ext);AtomicFile.ValidatePath(next);File.Move(FilePath,next);FilePath=next;
        }
        private static void Remove(string directory)
        {
            AtomicFile.ValidatePath(directory);if(!Directory.Exists(directory))return;
            string id=Path.GetFileName(directory);if(!ProtectedSessionStore.IsHex(id,32))throw new IOException("Cache inválida.");
            string owner=Path.Combine(directory,"owner.txt");AtomicFile.ValidatePath(owner);
            if(!File.Exists(owner)||new FileInfo(owner).Length>128||File.ReadAllText(owner)!="LUME_PREVIEW_V1:"+id)throw new IOException("Cache inválida.");
            var files=Directory.GetFiles(directory);if(Directory.GetDirectories(directory).Any()||files.Any(p=>Path.GetFileName(p)!="owner.txt"&&Path.GetFileName(p)!="payload.bin"&&!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(p),@"\Acontent\.[a-z0-9]{1,11}\z")))throw new IOException("Cache inválida.");
            foreach(string file in files)AtomicFile.ValidatePath(file);
            foreach(string file in files.Where(p=>Path.GetFileName(p)!="owner.txt"))File.Delete(file);
            File.Delete(owner);Directory.Delete(directory);
        }
        public async Task<bool> DeleteAsync()
        {
            for(int attempt=0;attempt<20;attempt++)
            {try{Remove(DirectoryPath);return true;}catch(IOException){}catch(UnauthorizedAccessException){}await Task.Delay(100);}
            return false;
        }
        public static int CleanStale(string libraryRoot)
        {
            string root=Path.Combine(libraryRoot,"preview-cache");AtomicFile.ValidatePath(root);if(!Directory.Exists(root))return 0;int failed=0;
            foreach(string directory in Directory.GetDirectories(root).Where(p=>ProtectedSessionStore.IsHex(Path.GetFileName(p),32)))
            {try{Remove(directory);}catch(IOException){failed++;}catch(UnauthorizedAccessException){failed++;}}
            return failed;
        }
        public void SaveCopy(string destination)
        {
            AtomicFile.ValidatePath(destination);if(Path.GetFullPath(destination).StartsWith(Path.GetDirectoryName(DirectoryPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Escolhe outra pasta.");
            if(File.Exists(destination))throw new IOException("Escolhe outro nome. Já existe um ficheiro com esse nome.");
            string stage=destination+"."+Guid.NewGuid().ToString("N")+".tmp";bool owned=false;
            try{using(var output=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){owned=true;using(var input=File.OpenRead(FilePath))input.CopyTo(output);}File.Move(stage,destination);}
            finally{if(owned&&File.Exists(stage))File.Delete(stage);}
        }
    }
}
