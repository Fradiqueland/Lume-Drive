using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LumeDrive;
internal static class BatchTests
{
    static int checks;
    static void Check(bool ok,string message){if(!ok)throw new Exception(message);checks++;}
    static void Reject(Action action,string message){bool failed=false;try{action();}catch{failed=true;}Check(failed,message);}
    static StorageChannel Channel=new StorageChannel{Id="777",AccessHash="888",Title="Synthetic"};
    static Dictionary<string,object> Receipt(Dictionary<string,object> request){return new Dictionary<string,object>{{"channelId","777"},{"uploadId",request["uploadId"]},{"sha256",request["sha256"]},{"size",request["size"]},{"messageId",30L}};}
    static void Send(LibraryStore store,TransferJournal journal,List<LibraryItem> files,Func<Dictionary<string,object>,Task<Dictionary<string,object>>> callback,Func<bool> next,Action<LibraryItem> done){UploadBatch.SendAsync(store,journal,"123",Channel,files,callback,next,(file,index)=>{},done).GetAwaiter().GetResult();}
    public static int Main()
    {
        string root=Path.Combine(Path.GetTempPath(),"lume-batch-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            string originals=Path.Combine(root,"originals");Directory.CreateDirectory(Path.Combine(originals,"nested"));Directory.CreateDirectory(Path.Combine(originals,"empty"));foreach(string name in new[]{"a.txt","b.txt","c.txt"})File.WriteAllText(Path.Combine(originals,"nested",name),"synthetic "+name);
            using(var store=new LibraryStore(Path.Combine(root,"library")))
            {
                store.ReferencePaths(new[]{originals},null);var folder=store.Items.Single(x=>x.Name=="originals");var child=store.Items.Single(x=>x.Name=="a.txt");var files=UploadBatch.Select(store.Items,new[]{folder.Id,child.Id,folder.Id});Check(files.Count==3&&files.Select(x=>x.Id).Distinct().Count()==3,"Folder expansion deduplicates overlapping selections");Check(UploadBatch.DisplayPath(store.Items,child)=="originals / nested / a.txt","Review preserves logical folder path");Check(UploadBatch.Select(store.Items,new[]{store.Items.Single(x=>x.Name=="empty").Id}).Count==0,"Empty folder does not select unrelated files");
                store.Trash(child.Id);Check(UploadBatch.Select(store.Items,new[]{folder.Id}).Count==2,"Trash excluded from folder batch");store.Restore(child.Id);
                var journal=new TransferJournal(store.RootPath);var sent=new List<string>();Send(store,journal,files,request=>{sent.Add((string)request["name"]);return Task.FromResult(Receipt(request));},()=>true,file=>{});Check(sent.SequenceEqual(new[]{"a.txt","b.txt","c.txt"})&&journal.UncertainCount("123")==0,"Batch sends sequentially with confirmed receipts");Check(Directory.GetFiles(Path.Combine(originals,"nested")).Length==3&&!Directory.GetFiles(Path.Combine(store.RootPath,"blobs")).Any(),"Uploads preserve references and originals");
                int calls=0,completed=0;Reject(()=>Send(store,journal,files,request=>{calls++;if(calls==2)throw new TelegramFailure("UPLOAD_NOT_SENT","simulated refusal");return Task.FromResult(Receipt(request));},()=>true,file=>completed++),"Batch stops at refusal");Check(calls==2&&completed==1&&journal.UncertainCount("123")==0,"Only confirmed files leave selection; third file never starts");
                calls=0;completed=0;Reject(()=>Send(store,journal,files,request=>{calls++;return Task.FromResult(Receipt(request));},()=>completed==0,file=>completed++),"Cancellation prevents later file from starting");Check(calls==1&&completed==1,"Cancellation preserves already confirmed send");
                calls=0;Reject(()=>Send(store,journal,files,request=>{calls++;var result=Receipt(request);result["sha256"]=new string('0',64);return Task.FromResult(result);},()=>true,file=>{}),"Wrong receipt makes outcome uncertain");Check(calls==1&&new TransferJournal(store.RootPath).UncertainCount("123")==1,"Uncertainty persists across reopen");
                calls=0;Reject(()=>Send(store,new TransferJournal(store.RootPath),files,request=>{calls++;return Task.FromResult(Receipt(request));},()=>true,file=>{}),"Uncertain batch cannot be automatically retried");Check(calls==0,"Preflight stops whole retry before network");
                var freshRoot=Path.Combine(root,"new-history");Directory.CreateDirectory(freshRoot);var fresh=new TransferJournal(freshRoot);File.Delete(files.Last().SourcePath);calls=0;Reject(()=>Send(store,fresh,files,request=>{calls++;return Task.FromResult(Receipt(request));},()=>true,file=>{}),"Missing later original prevents starting entire batch");Check(calls==0&&!File.Exists(Path.Combine(freshRoot,"telegram-transfers.json")),"Failed source preflight publishes no intent or file");
                var many=Enumerable.Range(0,1001).Select(x=>new LibraryItem{Id=Guid.NewGuid().ToString("N")}).ToList();Reject(()=>fresh.EnsureCanBegin("123",many,"777"),"Journal capacity checked before first send");
            }
            Console.WriteLine("PASS "+checks+" batch checks; synthetic sources and mocked sends only.");return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        finally{if(Path.GetFullPath(root).StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(root).StartsWith("lume-batch-tests-"))Directory.Delete(root,true);}
    }
}
