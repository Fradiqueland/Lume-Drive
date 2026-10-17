using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;

namespace LumeDrive
{
    [DataContract]
    public sealed class LibraryItem
    {
        [DataMember] public string Id { get; set; }
        [DataMember] public string ParentId { get; set; }
        [DataMember] public string Name { get; set; }
        [DataMember] public string Kind { get; set; }
        [DataMember] public string BlobName { get; set; }
        [DataMember(EmitDefaultValue=false)] public string SourcePath {get;set;}
        [DataMember] public string Sha256 { get; set; }
        [DataMember] public long Size { get; set; }
        [DataMember] public DateTime CreatedUtc { get; set; }
        [DataMember] public DateTime ModifiedUtc { get; set; }
        [DataMember] public bool Favorite { get; set; }
        [DataMember] public bool Archived { get; set; }
        [DataMember] public bool Trashed { get; set; }
        [DataMember] public string TrashRootId { get; set; }
        [DataMember(EmitDefaultValue=false)] public string DownloadReceipt { get; set; }
        internal LibraryItem Copy() { return (LibraryItem)MemberwiseClone(); }
    }

    [DataContract]
    internal sealed class Catalog
    {
        [DataMember] public int Version = 1;
        [DataMember] public List<LibraryItem> Items = new List<LibraryItem>();
        [DataMember(EmitDefaultValue=false)] public List<string> PendingDeletion;
        [DataMember(EmitDefaultValue=false)] public bool PurgePending;
    }

    public sealed class LibraryStore : IDisposable
    {
        // Explicit resource bounds for the offline prototype, not format limits.
        public const int MaxItems = 10000, MaxDepth = 64, MaxImportSources = 100;
        public const long MaxCatalogBytes = 16 * 1024 * 1024;
        public const long MaxTelegramDownloadBytes = 512L * 1024 * 1024;
        public string CleanupWarning { get; private set; }
        private readonly List<string> pendingCleanupPaths = new List<string>();
        public List<string> PendingCleanupPaths { get { return new List<string>(pendingCleanupPaths); } }
        private readonly string root, blobs, catalog;
        private FileStream libraryLock;
        private List<LibraryItem> items = new List<LibraryItem>();
        private List<string> pendingDeletion = new List<string>();
        private bool purgePending;
        public bool HasPendingDeletion {get{return purgePending;}}
        public string RootPath { get { return root; } }
        public List<LibraryItem> Items { get { EnsureOpen(); return items.Select(x => x.Copy()).ToList(); } }

        public LibraryStore(string root)
        {
            string absoluteRoot = Path.GetFullPath(root);
            this.root = absoluteRoot.Length > Path.GetPathRoot(absoluteRoot).Length ? absoluteRoot.TrimEnd(Path.DirectorySeparatorChar) : absoluteRoot;
            RejectReparseAncestors(this.root);
            Directory.CreateDirectory(this.root);
            blobs = Path.Combine(this.root, "blobs");
            catalog = Path.Combine(this.root, "catalog.json");
            try
            {
                RejectReparseAncestors(Path.Combine(this.root, "library.lock"));
                libraryLock = new FileStream(Path.Combine(this.root, "library.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                RejectReparseAncestors(blobs);
                Directory.CreateDirectory(blobs);
                if (File.Exists(catalog))
                {
                    RejectReparseAncestors(catalog);
                    if (new FileInfo(catalog).Length > MaxCatalogBytes) throw new InvalidDataException("Catálogo excede o limite local de 16 MiB.");
                    using (var stream = File.OpenRead(catalog))
                    {
                        var data = (Catalog)new DataContractJsonSerializer(typeof(Catalog)).ReadObject(stream);
                        if (data == null || data.Version != 1 || data.Items == null) throw new InvalidDataException("Catálogo desconhecido ou incompleto.");
                        items = data.Items;
                        pendingDeletion=data.PendingDeletion??new List<string>();purgePending=data.PurgePending;
                    }
                    Validate(items, true);
                    ValidateDeletion(items,pendingDeletion,purgePending);RetryPermanentCleanup();
                }
                else
                {
                    if (File.Exists(catalog + ".bak") || Directory.EnumerateFiles(blobs).Any()) throw new InvalidDataException("Catálogo em falta; recuperar a biblioteca antes de continuar.");
                    Save(items);
                }
            }
            catch { if (libraryLock != null) libraryLock.Dispose(); libraryLock = null; throw; }
        }

        public LibraryItem CreateFolder(string parentId, string name)
        {
            LibraryItem created = null;
            Change(copy => { Parent(copy, parentId); Unique(copy, parentId, name, null); created = NewItem(parentId, name, "folder"); copy.Add(created); });
            return created.Copy();
        }
        public void ValidateNewRootName(string name) { EnsureOpen(); Unique(items,null,name,null); }
        public int ReferencePaths(IEnumerable<string> paths,string parentId,Action<int,int,string> progress=null)
        {
            EnsureOpen();if(paths==null)throw new ArgumentNullException("paths");var sources=paths.Take(MaxImportSources+1).ToList();if(sources.Count>MaxImportSources)throw new IOException("Importar no máximo 100 origens por operação.");
            var next=items.Select(x=>x.Copy()).ToList();Parent(next,parentId);int before=next.Count;foreach(var source in sources)ReferenceOne(Path.GetFullPath(source),parentId,next,progress,before,Depth(next,parentId)+1);Validate(next,false);Save(next);items=next;return next.Count-before;
        }
        private void ReferenceOne(string source,string parentId,List<LibraryItem> next,Action<int,int,string> progress,int before,int depth)
        {
            if(next.Count>=MaxItems||depth>MaxDepth)throw new IOException("Limites locais: 10000 elementos e 64 níveis de profundidade.");if(InsideLibrary(source))throw new IOException("Não é permitido importar a própria biblioteca.");RejectReparseAncestors(source);
            var attributes=File.GetAttributes(source);bool directory=(attributes&FileAttributes.Directory)!=0;string name=Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar));Unique(next,parentId,name,null);var item=NewItem(parentId,name,directory?"folder":"file");
            if(directory){next.Add(item);foreach(string child in Directory.EnumerateFileSystemEntries(source))ReferenceOne(child,item.Id,next,progress,before,depth+1);}
            else{ValidateReferencePath(source);using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var sha=SHA256.Create()){item.Size=input.Length;item.Sha256=BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant();}item.SourcePath=source;next.Add(item);}
            if(progress!=null)progress(next.Count-before,0,name);
        }
        private void ValidateReferencePath(string path)
        {if(string.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path)||!string.Equals(path,Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase)||InsideLibrary(path))throw new InvalidDataException("Referência de ficheiro inválida.");}
        public void UseOriginal(string id,string source)
        {
            EnsureOpen();var item=Find(items,id);if(item.Kind!="file"||item.Trashed)throw new InvalidOperationException("Destino indisponível.");source=Path.GetFullPath(source);ValidateReferencePath(source);RejectReparseAncestors(source);
            using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read))using(var sha=SHA256.Create())
            {
            if(input.Length!=item.Size||BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant()!=item.Sha256)throw new InvalidDataException("O original escolhido não é idêntico ao ficheiro da biblioteca.");
            var next=items.Select(x=>x.Copy()).ToList();var changed=Find(next,id);string oldBlob=changed.BlobName;changed.BlobName=null;changed.SourcePath=source;changed.DownloadReceipt=null;
            var pending=new List<string>(pendingDeletion);if(oldBlob!=null&&!pending.Contains(oldBlob))pending.Add(oldBlob);bool purge=purgePending||oldBlob!=null;
            Validate(next,false);ValidateDeletion(next,pending,purge);Save(next,pending,purge);items=next;pendingDeletion=pending;purgePending=purge;RetryPermanentCleanup();
            }
        }
        public byte[] BackupCatalog()
        {
            EnsureOpen();var copy=items.Select(x=>x.Copy()).ToList();foreach(var item in copy.Where(x=>x.Kind=="file")){item.SourcePath=null;item.BlobName=item.Id+".bin";}
            using(var stream=new MemoryStream()){new DataContractJsonSerializer(typeof(Catalog)).WriteObject(stream,new Catalog{Items=copy});return stream.ToArray();}
        }

        public int ImportPaths(IEnumerable<string> paths, string parentId, Action<int, int, string> progress = null)
        {
            EnsureOpen();
            if (paths == null) throw new ArgumentNullException("paths");
            var sources = paths.Take(MaxImportSources + 1).ToList();
            if (sources.Count > MaxImportSources) throw new IOException("Importar no máximo 100 origens por operação.");
            return ImportTransaction(parentId, (next, stage, before) =>
            {
                foreach (var source in sources) ImportOne(Path.GetFullPath(source), parentId, next, stage, progress, before, Depth(next, parentId) + 1);
            });
        }

        public LibraryItem ImportVerifiedDownload(string stagingName, string displayName, long expectedSize, string expectedSha)
        {
            EnsureOpen();
            if (stagingName == null || stagingName.Length != 36 || !stagingName.EndsWith(".bin", StringComparison.Ordinal) || !ValidId(stagingName.Substring(0, 32))) throw new InvalidDataException("Nome de transferência temporária inválido.");
            NameCheck(displayName);
            if (expectedSize < 0 || expectedSize > MaxTelegramDownloadBytes || !ValidHash(expectedSha)) throw new InvalidDataException("Metadados da transferência inválidos; limite local de 512 MiB.");
            string source = Path.Combine(root, "telegram-staging", stagingName);
            RejectReparseAncestors(source);
            if ((File.GetAttributes(source) & (FileAttributes.Directory | FileAttributes.Device | FileAttributes.ReparsePoint)) != 0) throw new InvalidDataException("A transferência não é um ficheiro regular.");
            LibraryItem imported = null;
            ImportTransaction(null, (next, stage, before) =>
            {
                if (next.Count >= MaxItems) throw new IOException("Limite local de 10000 elementos excedido.");
                Unique(next, null, displayName, null);
                imported = NewItem(null, displayName, "file");
                imported.DownloadReceipt = stagingName;
                CopyFileSnapshot(source, imported, stage, expectedSize, expectedSha);
                next.Add(imported);
            });
            // Never remove the downloaded source before the catalogue commit succeeds.
            CleanupOwnedPath(source, false);
            return imported.Copy();
        }

        public LibraryItem FindCompletedDownload(string stagingName,long expectedSize,string expectedSha)
        {
            EnsureOpen();var item=items.FirstOrDefault(x=>x.DownloadReceipt==stagingName);
            if(item==null)return null;
            if(item.Size!=expectedSize||item.Sha256!=expectedSha)throw new InvalidDataException("O recibo local não corresponde ao download pendente.");
            GetContentPath(item.Id);return item.Copy();
        }

        public int ImportBackup(LibraryStore source,string folderName)
        {
            var restored=source.Items;
            return ImportTransaction(null,(next,stage,before)=>
            {
                Unique(next,null,folderName,null);var container=NewItem(null,folderName,"folder");next.Add(container);
                if(next.Count+restored.Count>MaxItems)throw new InvalidDataException("Limite local de 10000 elementos excedido.");
                var identities=restored.ToDictionary(x=>x.Id,x=>Guid.NewGuid().ToString("N"));
                foreach(var old in restored)
                {
                    var item=old.Copy();item.Id=identities[old.Id];item.ParentId=old.ParentId==null?container.Id:identities[old.ParentId];item.TrashRootId=old.TrashRootId==null?null:identities[old.TrashRootId];item.DownloadReceipt=null;
                    if(item.Kind=="file")CopyFileSnapshot(source.GetContentPath(old.Id),item,stage,old.Size,old.Sha256);
                    next.Add(item);
                }
            });
        }

        private int ImportTransaction(string parentId, Action<List<LibraryItem>, string, int> prepare)
        {
            EnsureOpen();
            var next = items.Select(x => x.Copy()).ToList();
            Parent(next, parentId);
            var addedBlobs = new List<string>();
            var stage = Path.Combine(root, "staging-" + Guid.NewGuid().ToString("N"));
            RejectReparseAncestors(stage);
            RejectReparseAncestors(blobs);
            Directory.CreateDirectory(stage);
            int before = next.Count;
            bool committed = false;
            try
            {
                prepare(next, stage, before);
                Validate(next, false);
                RejectReparseAncestors(blobs);
                foreach (var item in next.Skip(before).Where(x => x.Kind == "file"&&x.SourcePath==null))
                {
                    string target = Path.Combine(blobs, item.BlobName);
                    File.Move(Path.Combine(stage, item.BlobName), target);
                    addedBlobs.Add(target);
                }
                Save(next);
                items = next;
                committed = true;
                return next.Count - before;
            }
            finally
            {
                if (!committed) foreach (string path in addedBlobs) CleanupOwnedPath(path, false);
                // Each failed cleanup retains ownership and does not prevent cleanup of other paths.
                CleanupOwnedPath(stage, true);
            }
        }

        internal void CleanupOwnedPath(string path, bool directory)
        {
            try
            {
                RejectReparseAncestors(path);
                if (directory) { if (Directory.Exists(path)) Directory.Delete(path, true); }
                else File.Delete(path);
            }
            catch (Exception error)
            {
                if (!(error is IOException) && !(error is UnauthorizedAccessException)) throw;
                if (!pendingCleanupPaths.Contains(path)) pendingCleanupPaths.Add(path);
                CleanupWarning = "Existem resíduos locais por limpar; os caminhos estão em PendingCleanupPaths. " + error.Message;
            }
        }

        private void ImportOne(string source, string parentId, List<LibraryItem> next, string stage, Action<int, int, string> progress, int before, int depth)
        {
            if (next.Count >= MaxItems || depth > MaxDepth) throw new IOException("Limites locais: 10000 elementos e 64 níveis de profundidade.");
            if (InsideLibrary(source)) throw new IOException("Não é permitido importar a própria biblioteca.");
            RejectReparseAncestors(source);
            FileAttributes attrs = File.GetAttributes(source);
            bool directory = (attrs & FileAttributes.Directory) != 0;
            string name = Path.GetFileName(source.TrimEnd(Path.DirectorySeparatorChar));
            Unique(next, parentId, name, null);
            var item = NewItem(parentId, name, directory ? "folder" : "file");
            if (directory)
            {
                next.Add(item);
                foreach (string child in Directory.EnumerateFileSystemEntries(source)) ImportOne(child, item.Id, next, stage, progress, before, depth + 1);
            }
            else
            {
                CopyFileSnapshot(source, item, stage, null, null);
                next.Add(item);
            }
            if (progress != null) progress(next.Count - before, 0, name); // Total is unknown until traversal finishes.
        }

        private static void CopyFileSnapshot(string source, LibraryItem item, string stage, long? expectedSize, string expectedSha)
        {
            item.BlobName = item.Id + ".bin";
            item.SourcePath=null;
            string destination = Path.Combine(stage, item.BlobName);
            RejectReparseAncestors(source);
            using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (expectedSize.HasValue && input.Length != expectedSize.Value) throw new InvalidDataException("Tamanho da transferência não corresponde aos metadados.");
                byte[] buffer = new byte[81920];
                long copied = 0;
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) != 0)
                {
                    if (expectedSize.HasValue && read > expectedSize.Value - copied) throw new InvalidDataException("Transferência excede o tamanho esperado.");
                    output.Write(buffer, 0, read); copied += read;
                }
                output.Flush(true);
                item.Size = copied;
            }
            item.Sha256 = Hash(destination);
            if (expectedSize.HasValue && (item.Size != expectedSize.Value || item.Sha256 != expectedSha)) throw new InvalidDataException("Integridade da transferência não corresponde aos metadados.");
        }

        public void Rename(string id, string name)
        {
            Change(copy => { var item = Find(copy, id); Unique(copy, item.ParentId, name, id); item.Name = name; item.ModifiedUtc = DateTime.UtcNow; });
        }
        public void Move(string id, string parentId)
        {
            Change(copy =>
            {
                CheckMove(copy,id,parentId);var item=Find(copy,id);item.ParentId = parentId; item.ModifiedUtc = DateTime.UtcNow;
            });
        }
        private static void CheckMove(List<LibraryItem> copy,string id,string parentId)
        {
            var item=Find(copy,id);if(item.Trashed)throw new InvalidOperationException("Restaurar antes de mover.");Parent(copy,parentId);
            string current=parentId;while(current!=null){if(current==id)throw new InvalidOperationException("Uma pasta não pode conter-se a si própria.");var ancestor=Find(copy,current);if(ancestor.Trashed||ancestor.Archived)throw new InvalidOperationException("Destino indisponível.");current=ancestor.ParentId;}
            Unique(copy,parentId,item.Name,id);
        }
        public bool CanMove(string id,string parentId)
        {EnsureOpen();try{CheckMove(items,id,parentId);return Find(items,id).ParentId!=parentId;}catch(InvalidOperationException){return false;}catch(IOException){return false;}}
        public List<LibraryItem> TrashContents(string id)
        {
            EnsureOpen();var selected=Find(items,id);if(!selected.Trashed)throw new InvalidOperationException("Só é possível apagar definitivamente elementos da lixeira.");
            var children=items.ToLookup(x=>x.ParentId??"");var queue=new Queue<LibraryItem>();var result=new List<LibraryItem>();queue.Enqueue(selected);
            while(queue.Count>0){var item=queue.Dequeue();if(!item.Trashed)throw new InvalidDataException("Árvore de pastas incoerente.");result.Add(item.Copy());foreach(var child in children[item.Id])queue.Enqueue(child);}return result;
        }
        public void DeletePermanently(string id)
        {
            var removed=TrashContents(id);var ids=new HashSet<string>(removed.Select(x=>x.Id));var next=items.Where(x=>!ids.Contains(x.Id)).Select(x=>x.Copy()).ToList();
            var pending=pendingDeletion.Concat(removed.Where(x=>x.Kind=="file"&&x.SourcePath==null).Select(x=>x.BlobName)).Distinct(StringComparer.Ordinal).ToList();
            Validate(next,false);ValidateDeletion(next,pending,true);Save(next,pending,true);items=next;pendingDeletion=pending;purgePending=true;RetryPermanentCleanup();
        }
        private static void ValidateDeletion(List<LibraryItem> active,List<string> pending,bool purge)
        {
            if(pending.Count>MaxItems||pending.Count!=pending.Distinct(StringComparer.Ordinal).Count()||pending.Count>0&&!purge||pending.Any(x=>x==null||x.Length!=36||!x.EndsWith(".bin",StringComparison.Ordinal)||!ValidId(x.Substring(0,32))||active.Any(i=>i.BlobName==x)))throw new InvalidDataException("Registo de eliminação inválido.");
        }
        private void RetryPermanentCleanup()
        {
            if(!purgePending)return;
            try
            {
                // Publish the deletion before touching bytes and replace the old catalogue backup.
                Save(items);var remaining=new List<string>();
                foreach(string blob in pendingDeletion){string path=Path.Combine(blobs,blob);try{RejectReparseAncestors(path);File.Delete(path);}catch(IOException){remaining.Add(blob);}catch(UnauthorizedAccessException){remaining.Add(blob);}}
                Save(items,remaining,remaining.Count>0);pendingDeletion=remaining;purgePending=remaining.Count>0;
            }
            catch(IOException){}catch(UnauthorizedAccessException){}
            if(purgePending)CleanupWarning="A eliminação local ficou pendente. A limpeza será repetida ao reabrir a aplicação.";
        }
        public void ToggleFavorite(string id) { Change(copy => { var item = Find(copy, id); item.Favorite = !item.Favorite; item.ModifiedUtc = DateTime.UtcNow; }); }
        public void SetArchived(string id, bool value) { Change(copy => { var item = Find(copy, id); item.Archived = value; item.ModifiedUtc = DateTime.UtcNow; }); }
        public void Trash(string id) { Change(copy => SetTrashTree(copy, id, true)); }
        public void Restore(string id)
        {
            Change(copy => { var item = Find(copy, id); Parent(copy, item.ParentId); SetTrashTree(copy, id, false); });
        }
        private static void SetTrashTree(List<LibraryItem> copy, string id, bool value)
        {
            var selected = Find(copy, id);
            if (selected.Trashed == value) return;
            string group = value ? id : selected.TrashRootId;
            var queue = new Queue<string>(); queue.Enqueue(selected.Id);
            while (queue.Count > 0)
            {
                string current = queue.Dequeue(); var item = Find(copy, current);
                if ((value && !item.Trashed) || (!value && item.TrashRootId == group))
                { item.Trashed = value; item.TrashRootId = value ? group : null; item.ModifiedUtc = DateTime.UtcNow; }
                foreach (var child in copy.Where(x => x.ParentId == current)) queue.Enqueue(child.Id);
            }
        }
        public string GetContentPath(string id)
        {
            EnsureOpen(); var item = Find(items, id);
            if (item.Kind != "file") throw new InvalidOperationException("O elemento não é um ficheiro.");
            string path = item.SourcePath??Path.Combine(blobs, item.BlobName); RejectReparseAncestors(path);
            if(item.SourcePath!=null&&(!File.Exists(path)||new FileInfo(path).Length!=item.Size||Hash(path)!=item.Sha256))throw new InvalidDataException("O original está indisponível ou foi alterado. Usa Usar ficheiro original para localizar uma cópia idêntica.");
            if(item.SourcePath!=null)return path;
            if (!File.Exists(path) || new FileInfo(path).Length != item.Size || Hash(path) != item.Sha256) throw new InvalidDataException("Conteúdo ausente ou alterado.");
            return path;
        }
        public void ExportFile(string id, string destination)
        {
            string source = GetContentPath(id); destination = Path.GetFullPath(destination);
            if (InsideLibrary(destination)) throw new IOException("Escolher um destino fora da biblioteca.");
            RejectReparseAncestors(destination);
            bool created = false;
            try
            {
                using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { created = true; using (var input = File.OpenRead(source)) input.CopyTo(output); output.Flush(true); }
            }
            catch { if (created) File.Delete(destination); throw; }
        }

        private void Change(Action<List<LibraryItem>> change)
        {
            EnsureOpen(); var next = items.Select(x => x.Copy()).ToList(); change(next); Validate(next, false); Save(next); items = next;
        }
        private void Save(List<LibraryItem> next,List<string> deletion=null,bool? purge=null)
        {
            string temporary = Path.Combine(root, "catalog-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                { var pending=deletion??pendingDeletion;new DataContractJsonSerializer(typeof(Catalog)).WriteObject(stream, new Catalog { Items = next,PendingDeletion=pending.Count==0?null:pending,PurgePending=purge??purgePending }); if (stream.Length > MaxCatalogBytes) throw new IOException("Catálogo excede o limite local de 16 MiB."); stream.Flush(true); }
                RejectReparseAncestors(catalog); RejectReparseAncestors(catalog + ".bak");
                if (File.Exists(catalog)) File.Replace(temporary, catalog, catalog + ".bak"); else File.Move(temporary, catalog);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        private void Validate(List<LibraryItem> data, bool contents)
        {
            if (data.Count > MaxItems) throw new InvalidDataException("Limite local de 10000 elementos excedido.");
            var ids = new HashSet<string>(StringComparer.Ordinal); var siblings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);var receipts=new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in data)
            {
                if (item == null || !ValidId(item.Id) || !ids.Add(item.Id)) throw new InvalidDataException("Identificador inválido ou repetido.");
                NameCheck(item.Name);
                if (!siblings.Add((item.ParentId ?? "") + "/" + item.Name)) throw new InvalidDataException("Nomes repetidos na mesma pasta.");
                if (item.Kind != "file" && item.Kind != "folder") throw new InvalidDataException("Tipo de elemento desconhecido.");
                if(item.DownloadReceipt!=null&&(item.Kind!="file"||item.DownloadReceipt.Length!=36||!item.DownloadReceipt.EndsWith(".bin",StringComparison.Ordinal)||!ValidId(item.DownloadReceipt.Substring(0,32))||!receipts.Add(item.DownloadReceipt)))throw new InvalidDataException("Recibo local de download inválido ou repetido.");
                if (item.Kind == "file")
                {
                    if (item.Size < 0 || !ValidHash(item.Sha256)) throw new InvalidDataException("Metadados de ficheiro inválidos.");
                    if(item.SourcePath!=null){ValidateReferencePath(item.SourcePath);if(item.BlobName!=null||item.DownloadReceipt!=null)throw new InvalidDataException("Referência de ficheiro inválida.");}
                    else if(item.BlobName!=item.Id+".bin")throw new InvalidDataException("Metadados de ficheiro inválidos.");
                    if (contents&&item.SourcePath==null)
                    {
                        string path = Path.Combine(blobs, item.BlobName); RejectReparseAncestors(path);
                        if (!File.Exists(path) || new FileInfo(path).Length != item.Size || Hash(path) != item.Sha256) throw new InvalidDataException("Conteúdo ausente ou corrompido.");
                    }
                }
                else if (item.BlobName != null || item.SourcePath!=null||item.Sha256 != null || item.Size != 0) throw new InvalidDataException("Metadados de pasta inválidos.");
            }
            foreach (var item in data)
            {
                var visited = new HashSet<string>(); string current = item.Id;
                while (current != null)
                {
                    if (!visited.Add(current)) throw new InvalidDataException("Ciclo no catálogo.");
                    if (visited.Count > MaxDepth) throw new InvalidDataException("Limite local de 64 níveis excedido.");
                    var node = data.FirstOrDefault(x => x.Id == current);
                    if (node == null) throw new InvalidDataException("Pasta ascendente ausente.");
                    if (current != item.Id && (node.Kind != "folder" || (node.Trashed && !item.Trashed))) throw new InvalidDataException("Árvore de pastas incoerente.");
                    current = node.ParentId;
                }
                if (item.Trashed)
                {
                    if (item.TrashRootId == null || !visited.Contains(item.TrashRootId)) throw new InvalidDataException("Proveniência de lixo inválida.");
                    var owner = Find(data, item.TrashRootId);
                    if (!owner.Trashed || owner.TrashRootId != owner.Id) throw new InvalidDataException("Grupo de lixo inválido.");
                }
                else if (item.TrashRootId != null) throw new InvalidDataException("Proveniência de lixo inesperada.");
            }
        }
        private static int Depth(List<LibraryItem> data, string parent)
        {
            int depth = 0;
            while (parent != null) { depth++; parent = Find(data, parent).ParentId; }
            return depth;
        }
        private static bool ValidId(string id) { Guid parsed; return id != null && id.Length == 32 && Guid.TryParseExact(id, "N", out parsed) && parsed.ToString("N") == id; }
        private static bool ValidHash(string value) { return value != null && value.Length == 64 && value.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')); }
        private static LibraryItem NewItem(string parent, string name, string kind) { return new LibraryItem { Id = Guid.NewGuid().ToString("N"), ParentId = parent, Name = name, Kind = kind, CreatedUtc = DateTime.UtcNow, ModifiedUtc = DateTime.UtcNow }; }
        private static LibraryItem Find(List<LibraryItem> data, string id) { var item = data.FirstOrDefault(x => x.Id == id); if (item == null) throw new InvalidOperationException("Elemento não encontrado."); return item; }
        private static void Parent(List<LibraryItem> data, string id) { if (id == null) return; var parent = Find(data, id); if (parent.Kind != "folder" || parent.Trashed) throw new InvalidOperationException("Destino indisponível."); }
        private static void Unique(List<LibraryItem> data, string parent, string name, string except)
        {
            NameCheck(name); if (data.Any(x => x.ParentId == parent && x.Id != except && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) throw new IOException("Já existe um elemento com esse nome nesta pasta, incluindo no lixo.");
        }
        private static void NameCheck(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name == "." || name == ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith(".") || name.EndsWith(" ")) throw new InvalidDataException("Nome inválido.");
        }
        private bool InsideLibrary(string path) { return string.Equals(path, root, StringComparison.OrdinalIgnoreCase) || path.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase); }
        private static void RejectReparseAncestors(string path)
        {
            string current = Path.GetFullPath(path);
            while (!string.IsNullOrEmpty(current))
            {
                if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new IOException("Ligações simbólicas e pontos de reanálise não são suportados.");
                current = Path.GetDirectoryName(current);
            }
        }
        private static string Hash(string path) { using (var input = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant(); }
        private void EnsureOpen() { if (libraryLock == null) throw new ObjectDisposedException("LibraryStore"); }
        public void Dispose() { if (libraryLock != null) { libraryLock.Dispose(); libraryLock = null; } }
    }
}
