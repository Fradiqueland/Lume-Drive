using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using LumeDrive;

internal static class StoreTests
{
    private static int checks;
    private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); checks++; }
    private static void Reject(Action action, string message)
    {
        bool rejected = false;
        try { action(); } catch { rejected = true; }
        Check(rejected, message);
    }
    private static string Digest(byte[] data) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant(); }
    private static void TestVerifiedDownloads(string owned)
    {
        string root = Path.Combine(owned, "telegram-downloads");
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes("Transferência local: ação, 日本語\0\r\n");
        string sha = Digest(bytes), name = Guid.NewGuid().ToString("N") + ".bin";
        string staging = Path.Combine(root, "telegram-staging"), downloaded = Path.Combine(staging, name);
        using (var store = new LibraryStore(root))
        {
            Directory.CreateDirectory(staging); File.WriteAllBytes(downloaded, bytes);
            string other = Path.Combine(staging, Guid.NewGuid().ToString("N") + ".bin"); File.WriteAllText(other, "preservar");
            var item = store.ImportVerifiedDownload(name, "ação.日本語.tar.gz", bytes.Length, sha);
            Check(item.Name == "ação.日本語.tar.gz" && item.ParentId == null && item.Size == bytes.Length && item.Sha256 == sha, "Nome remoto e metadados preservados na raiz");
            Check(File.ReadAllBytes(store.GetContentPath(item.Id)).SequenceEqual(bytes), "Download mantém todos os bytes");
            Check(!File.Exists(downloaded) && File.ReadAllText(other) == "preservar", "Sucesso remove apenas o download importado");
            Check(store.FindCompletedDownload(name,bytes.Length,sha).Id==item.Id,"Recibo recupera download concluído sem staging");
            Reject(()=>store.FindCompletedDownload(name,bytes.Length+1,sha),"Recibo com metadados diferentes rejeitado");
            name=Guid.NewGuid().ToString("N")+".bin";downloaded=Path.Combine(staging,name);
            File.WriteAllBytes(downloaded, bytes);
            byte[] catalogBefore = File.ReadAllBytes(Path.Combine(root, "catalog.json"));
            int blobsBefore = Directory.GetFiles(Path.Combine(root, "blobs")).Length;
            Reject(() => store.ImportVerifiedDownload(name, "outro.txt", bytes.Length, new string('0', 64)), "Hash incorreto da legenda rejeitado");
            Reject(() => store.ImportVerifiedDownload(name, "outro.txt", bytes.Length + 1, sha), "Tamanho incorreto da legenda rejeitado");
            Reject(() => store.ImportVerifiedDownload(name, "outro.txt", -1, sha), "Tamanho negativo rejeitado");
            Reject(() => store.ImportVerifiedDownload(name, "outro.txt", LibraryStore.MaxTelegramDownloadBytes + 1, sha), "Limite de download antes da cópia");
            Reject(() => store.ImportVerifiedDownload(name, "outro.txt", bytes.Length, sha.ToUpperInvariant()), "Digest não canónico rejeitado");
            Reject(() => store.ImportVerifiedDownload(name, "outro.txt", bytes.Length, "abc"), "Digest incompleto rejeitado");
            Reject(() => store.ImportVerifiedDownload("../" + name, "outro.txt", bytes.Length, sha), "Traversal no staging rejeitado");
            Reject(() => store.ImportVerifiedDownload(downloaded, "outro.txt", bytes.Length, sha), "Caminho absoluto remoto rejeitado");
            Reject(() => store.ImportVerifiedDownload(name.ToUpperInvariant(), "outro.txt", bytes.Length, sha), "Nome de staging não canónico rejeitado");
            Reject(() => store.ImportVerifiedDownload(name, "../fora.txt", bytes.Length, sha), "Traversal no nome lógico rejeitado");
            Reject(() => store.ImportVerifiedDownload(name, "pasta\\fora.txt", bytes.Length, sha), "Separador Windows no nome rejeitado");
            Reject(() => store.ImportVerifiedDownload(name, "nome:fluxo", bytes.Length, sha), "Fluxo alternativo no nome rejeitado");
            Reject(() => store.ImportVerifiedDownload(name, "ação.日本語.tar.gz", bytes.Length, sha), "Nome duplicado não sobrepõe ficheiro");
            Check(store.Items.Count == 1 && Directory.GetFiles(Path.Combine(root, "blobs")).Length == blobsBefore && File.ReadAllBytes(Path.Combine(root, "catalog.json")).SequenceEqual(catalogBefore), "Falhas preservam catálogo e blobs sem commits parciais");
            Check(File.ReadAllBytes(downloaded).SequenceEqual(bytes) && !Directory.GetDirectories(root, "staging-*").Any(), "Falhas preservam download e removem cópias temporárias");
            string directoryName = Guid.NewGuid().ToString("N") + ".bin";
            Directory.CreateDirectory(Path.Combine(staging, directoryName));
            Reject(() => store.ImportVerifiedDownload(directoryName, "diretório.txt", 0, Digest(new byte[0])), "Diretório com nome de staging rejeitado");
            using (var lockedCatalog = new FileStream(Path.Combine(root, "catalog.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
                Reject(() => store.ImportVerifiedDownload(name, "falha-commit.txt", bytes.Length, sha), "Falha de publicação do catálogo reverte blobs");
            Check(store.Items.Count == 1 && Directory.GetFiles(Path.Combine(root, "blobs")).Length == blobsBefore && File.ReadAllBytes(downloaded).SequenceEqual(bytes), "Rollback após mover blob preserva download original");
            using (var lockedDownload = new FileStream(downloaded, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var retained = store.ImportVerifiedDownload(name, "limpeza-pendente.txt", bytes.Length, sha);
                Check(File.ReadAllBytes(store.GetContentPath(retained.Id)).SequenceEqual(bytes), "Falha de limpeza não invalida importação concluída");
                Check(store.PendingCleanupPaths.Contains(downloaded) && !string.IsNullOrEmpty(store.CleanupWarning) && File.Exists(downloaded), "Limpeza falhada mantém propriedade e aviso");
            }
            string emptyName = Guid.NewGuid().ToString("N") + ".bin";
            File.WriteAllBytes(Path.Combine(staging, emptyName), new byte[0]);
            var empty = store.ImportVerifiedDownload(emptyName, "sem-extensão", 0, Digest(new byte[0]));
            Check(empty.Size == 0 && new FileInfo(store.GetContentPath(empty.Id)).Length == 0, "Download vazio e nome sem extensão preservados");
        }
        using (var reopened = new LibraryStore(root)) Check(reopened.Items.Count == 3, "Downloads persistem após reabertura");
        using (var store = new LibraryStore(Path.Combine(owned, "telegram-ancestor-invalid")))
        {
            File.WriteAllText(Path.Combine(store.RootPath, "telegram-staging"), "não é uma pasta");
            Reject(() => store.ImportVerifiedDownload(name, "x", bytes.Length, sha), "Antepassado de staging que é ficheiro rejeitado");
            Check(store.Items.Count == 0 && File.ReadAllText(Path.Combine(store.RootPath, "telegram-staging")) == "não é uma pasta", "Antepassado inválido permanece intacto");
        }
        using (var store = new LibraryStore(Path.Combine(owned, "telegram-ancestor-junction")))
        {
            string outside = Path.Combine(owned, "outside-staging"), link = Path.Combine(store.RootPath, "telegram-staging");
            Directory.CreateDirectory(outside); File.WriteAllBytes(Path.Combine(outside, name), bytes);
            // This fixture creates a junction without requiring symlink privileges on Windows.
            var start = new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + outside + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var process = System.Diagnostics.Process.Start(start))
            {
                string result = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd(); process.WaitForExit();
                if (process.ExitCode != 0) throw new Exception("Não foi possível criar fixture de junction: " + result);
            }
            try
            {
                Reject(() => store.ImportVerifiedDownload(name, "x", bytes.Length, sha), "Antepassado de staging com junction rejeitado");
                Check(store.Items.Count == 0 && File.ReadAllBytes(Path.Combine(outside, name)).SequenceEqual(bytes), "Destino da junction permanece intacto");
            }
            finally { Directory.Delete(link); }
        }
    }
    private static void TestDeletion(string owned)
    {
        string source=Path.Combine(owned,"delete-original.txt");File.WriteAllText(source,"keep original");string root=Path.Combine(owned,"delete-library");string blob,keepId;
        using(var store=new LibraryStore(root))
        {
            store.ImportPaths(new[]{source},null);var file=store.Items.Single();blob=store.GetContentPath(file.Id);Reject(()=>store.DeletePermanently(file.Id),"Only trashed items can be permanently deleted");Check(File.Exists(blob),"Rejected deletion preserves active bytes");
            var folder=store.CreateFolder(null,"Parent");var nested=store.CreateFolder(folder.Id,"Child");store.Move(file.Id,nested.Id);var keep=store.CreateFolder(null,"Keep");keepId=keep.Id;
            Check(!store.CanMove(folder.Id,nested.Id)&&!store.CanMove(file.Id,nested.Id),"Drop rejects cycle and same destination");store.SetArchived(folder.Id,true);Check(!store.CanMove(keep.Id,nested.Id),"Drop rejects archived destination ancestor");store.SetArchived(folder.Id,false);
            store.Trash(file.Id);store.Trash(folder.Id);Check(store.TrashContents(folder.Id).Count==3,"Deletion includes all descendants and earlier trash groups");
            byte[] previous=File.ReadAllBytes(Path.Combine(root,"catalog.json"));using(var held=new FileStream(Path.Combine(root,"catalog.json"),FileMode.Open,FileAccess.Read,FileShare.Read))Reject(()=>store.DeletePermanently(folder.Id),"Failed catalogue commit aborts permanent deletion");Check(store.Items.Count==4&&File.Exists(blob)&&File.ReadAllBytes(Path.Combine(root,"catalog.json")).SequenceEqual(previous),"Failed commit preserves catalogue and content");
            using(var held=new FileStream(blob,FileMode.Open,FileAccess.Read,FileShare.Read))
            {store.DeletePermanently(folder.Id);Check(store.Items.Count==1&&store.HasPendingDeletion&&File.Exists(blob),"Locked bytes leave durable cleanup after catalogue removal");Check(!File.ReadAllText(Path.Combine(root,"catalog.json.bak")).Contains("delete-original.txt"),"Catalogue backup no longer exposes deleted entries");}
        }
        string foreign=Path.Combine(root,"blobs",Guid.NewGuid().ToString("N")+".bin");File.WriteAllText(foreign,"untracked");
        using(var reopened=new LibraryStore(root)){Check(!reopened.HasPendingDeletion&&!File.Exists(blob)&&reopened.Items.Single().Id==keepId,"Restart completes pending deletion without affecting unrelated items");Check(File.Exists(foreign)&&File.ReadAllText(source)=="keep original","Deletion preserves untracked content and external originals");reopened.Trash(keepId);reopened.DeletePermanently(keepId);Check(reopened.Items.Count==0&&!File.ReadAllText(Path.Combine(root,"catalog.json.bak")).Contains(keepId),"Empty folder permanent deletion clears catalogue backup too");}
        using(var reopened=new LibraryStore(root))Check(reopened.Items.Count==0&&!reopened.HasPendingDeletion,"Completed deletion persists across restart");
        string invalid=Path.Combine(owned,"invalid-deletion");Directory.CreateDirectory(invalid);using(var stream=File.Create(Path.Combine(invalid,"catalog.json")))new DataContractJsonSerializer(typeof(Catalog)).WriteObject(stream,new Catalog{PendingDeletion=new System.Collections.Generic.List<string>{"../delete-original.txt"},PurgePending=true});Reject(()=>{using(var bad=new LibraryStore(invalid)){}},"Traversal in deletion record fails closed");Check(File.Exists(source),"Invalid deletion record cannot delete outside library");
        string overlap=Path.Combine(owned,"active-deletion");LibraryItem active;using(var store=new LibraryStore(overlap)){store.ImportPaths(new[]{source},null);active=store.Items.Single();}using(var stream=File.Create(Path.Combine(overlap,"catalog.json")))new DataContractJsonSerializer(typeof(Catalog)).WriteObject(stream,new Catalog{Items=new System.Collections.Generic.List<LibraryItem>{active},PendingDeletion=new System.Collections.Generic.List<string>{active.BlobName},PurgePending=true});Reject(()=>{using(var bad=new LibraryStore(overlap)){}},"Deletion record cannot reference active content");Check(File.Exists(Path.Combine(overlap,"blobs",active.BlobName)),"Active content survives invalid pending deletion");
    }
    public static int Main()
    {
        string owned = Path.Combine(Path.GetTempPath(), "LumeDrive-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(owned);
        try
        {
            TestVerifiedDownloads(owned);
            TestDeletion(owned);
            string source = Path.Combine(owned, "originais");
            Directory.CreateDirectory(source);
            Directory.CreateDirectory(Path.Combine(source, "vazia-ação"));
            string text = "Conteúdo original — ação, café, 日本語";
            File.WriteAllText(Path.Combine(source, "dados.txt"), text);
            string root = Path.Combine(owned, "biblioteca");
            string fileId, folderId;
            using (var store = new LibraryStore(root))
            {
                Check(store.ImportPaths(new[] { source }, null) == 3, "Importar pasta, pasta vazia e ficheiro");
                Check(store.Items.Count == 3 && store.Items.Any(x => x.Name == "vazia-ação"), "Unicode e pasta vazia");
                fileId = store.Items.Single(x => x.Kind == "file").Id;
                folderId = store.Items.Single(x => x.Name == "originais").Id;
                Check(File.ReadAllText(Path.Combine(source, "dados.txt")) == text, "Originais preservados");
                Check(store.Items.Single(x => x.Id == fileId).Sha256.Length == 64, "Digest persistido");
                Reject(() => { using (var other = new LibraryStore(root)) { } }, "Bloqueio exclusivo");
                Reject(() => store.CreateFolder(null, "../fora"), "Traversal no nome");
                Reject(() => store.Move(folderId, store.Items.Single(x => x.Name == "vazia-ação").Id), "Ciclo");
                Reject(() => store.ImportPaths(new[] { root }, null), "Não importar biblioteca");
                string second = Path.Combine(owned, "novo.txt"); File.WriteAllText(second, "novo");
                int count = store.Items.Count; int blobCount = Directory.GetFiles(Path.Combine(root, "blobs")).Length;
                Reject(() => store.ImportPaths(new[] { second, source }, null), "Colisão deve abortar lote completo");
                Check(store.Items.Count == count && Directory.GetFiles(Path.Combine(root, "blobs")).Length == blobCount, "Rollback de catálogo e blobs");
                Reject(() => store.ImportPaths(new[] { second }, null, (done, total, name) => { throw new IOException("interrupção simulada"); }), "Interrupção na importação");
                Check(store.Items.Count == count && Directory.GetFiles(Path.Combine(root, "blobs")).Length == blobCount && !Directory.GetDirectories(root, "staging-*").Any(), "Rollback após interrupção sem staging residual");
                Reject(() => store.CreateFolder(null, "ORIGINAIS"), "Colisão ignora capitalização");
                store.Trash(folderId); Check(store.Items.All(x => x.Trashed), "Lixo recursivo");
                Reject(() => store.Restore(fileId), "Não restaurar dentro de pasta no lixo");
                store.Restore(folderId); Check(store.Items.All(x => !x.Trashed), "Restauro recursivo");
                store.Trash(fileId); store.Trash(folderId); store.Restore(folderId);
                Check(store.Items.Single(x => x.Id == fileId).Trashed && !store.Items.Single(x => x.Id == folderId).Trashed, "Restauro de pasta preserva lixo anterior");
                store.Restore(fileId);
                Reject(() => store.ImportPaths(Enumerable.Repeat(source, 101), null), "Limite de origens");
                store.ToggleFavorite(fileId); store.SetArchived(fileId, true); store.Rename(fileId, "renomeado.txt");
                var snapshot = store.Items; snapshot[0].Name = "alteração externa";
                Check(!store.Items.Any(x => x.Name == "alteração externa"), "Snapshot não altera estado");
                Check(File.Exists(Path.Combine(root, "catalog.json.bak")), "Backup de catálogo");
            }
            using (var store = new LibraryStore(root))
            {
                var file = store.Items.Single(x => x.Id == fileId);
                Check(file.Favorite && file.Archived && file.Name == "renomeado.txt", "Persistência após reinício");
                string exported = Path.Combine(owned, "exportado.txt"); store.ExportFile(fileId, exported);
                Check(File.ReadAllBytes(exported).SequenceEqual(File.ReadAllBytes(Path.Combine(source, "dados.txt"))), "Exportação mantém bytes/hash");
                Reject(() => store.ExportFile(fileId, exported), "Não sobrepor exportação");
                Reject(() => store.ExportFile(fileId, Path.Combine(root, "perigo.txt")), "Não exportar para biblioteca");
                store.Move(fileId, null); Check(store.Items.Single(x => x.Id == fileId).ParentId == null, "Mover para raiz");
            }
            string invalidRoot = Path.Combine(owned, "catalogo-invalido"); Directory.CreateDirectory(invalidRoot);
            File.WriteAllText(Path.Combine(invalidRoot, "catalog.json"), "{não é json}");
            Reject(() => { using (var bad = new LibraryStore(invalidRoot)) { } }, "JSON inválido falha fechado");
            Check(File.ReadAllText(Path.Combine(invalidRoot, "catalog.json")) == "{não é json}", "Não substituir catálogo inválido");
            string maliciousRoot = Path.Combine(owned, "catalogo-malicioso");
            string maliciousId = Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(maliciousRoot);
            using (var stream = File.Create(Path.Combine(maliciousRoot, "catalog.json")))
                new DataContractJsonSerializer(typeof(Catalog)).WriteObject(stream, new Catalog { Items = new System.Collections.Generic.List<LibraryItem> { new LibraryItem { Id = maliciousId, Name = "x", Kind = "file", BlobName = "../../segredo", Sha256 = new string('0', 64) } } });
            Reject(() => { using (var bad = new LibraryStore(maliciousRoot)) { } }, "Traversal em blob rejeitado");
            using (var bounded = new LibraryStore(Path.Combine(owned, "limites")))
            {
                string parent = null;
                for (int level = 0; level < LibraryStore.MaxDepth; level++) parent = bounded.CreateFolder(parent, "nivel").Id;
                string deepest = parent;
                Reject(() => bounded.CreateFolder(deepest, "excesso"), "Limite de profundidade");
                Check(bounded.Items.Count == LibraryStore.MaxDepth, "Rollback ao ultrapassar profundidade");
                Reject(() => bounded.ImportPaths(new[] { source }, deepest), "Limite antes de recursão na importação");
            }
            string oversizedRoot = Path.Combine(owned, "catalogo-excessivo"); Directory.CreateDirectory(oversizedRoot);
            using (var huge = File.Create(Path.Combine(oversizedRoot, "catalog.json"))) huge.SetLength(LibraryStore.MaxCatalogBytes + 1);
            Reject(() => { using (var bad = new LibraryStore(oversizedRoot)) { } }, "Catálogo excessivo rejeitado antes de desserializar");
            string manyRoot = Path.Combine(owned, "elementos-excessivos"); Directory.CreateDirectory(manyRoot);
            using (var stream = File.Create(Path.Combine(manyRoot, "catalog.json")))
                new DataContractJsonSerializer(typeof(Catalog)).WriteObject(stream, new Catalog { Items = Enumerable.Range(0, LibraryStore.MaxItems + 1).Select(index => new LibraryItem { Id = Guid.NewGuid().ToString("N"), Name = "pasta" + index, Kind = "folder" }).ToList() });
            Reject(() => { using (var bad = new LibraryStore(manyRoot)) { } }, "Limite de elementos");
            string corruptBlob = Directory.GetFiles(Path.Combine(root, "blobs")).Single(); File.AppendAllText(corruptBlob, "corrompido");
            Reject(() => { using (var bad = new LibraryStore(root)) { } }, "Conteúdo corrompido rejeitado");
            Console.WriteLine("PASS: " + checks + " verificações do armazenamento offline."); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally
        {
            // This unique directory is created above; never enumerate or delete unrelated temporary paths.
            string resolved = Path.GetFullPath(owned);
            if (resolved.StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase) && Path.GetFileName(resolved).StartsWith("LumeDrive-tests-", StringComparison.Ordinal) && Directory.Exists(resolved)) Directory.Delete(resolved, true);
        }
    }
}
