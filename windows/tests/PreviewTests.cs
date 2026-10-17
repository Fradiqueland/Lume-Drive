using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using LumeDrive;

internal static class PreviewTests
{
    static int checks;
    static string output;
    static void Check(bool value,string text){if(!value)throw new Exception(text);checks++;Console.WriteLine("PASS "+text);}
    static void Reject(Action action,string name){bool failed=false;try{action();}catch{failed=true;}Check(failed,name);}
    static RemoteFile Metadata(string name,byte[] bytes){using(var hash=SHA256.Create())return new RemoteFile{Name=name,Size=bytes.Length,Sha256=BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant(),ChannelId="777",MessageId=20,UploadId=new string('a',32)};}
    static TemporaryPreview Lease(string root,RemoteFile file,byte[] bytes){var lease=new TemporaryPreview(root);File.WriteAllBytes(lease.FilePath,bytes);lease.VerifyAndName(file);return lease;}
    static void Capture(Window window,string name)
    {
        window.UpdateLayout();var content=(FrameworkElement)window.Content;var bitmap=new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32);
        var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen())dc.DrawRectangle(new VisualBrush(content),null,new Rect(0,0,content.ActualWidth,content.ActualHeight));bitmap.Render(drawing);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var file=File.Create(Path.Combine(output,name+".png")))encoder.Save(file);
    }
    static async Task View(Window owner,string root,string name,byte[] bytes,bool automaticEnd)
    {
        var file=Metadata(name,bytes);var lease=Lease(root,file,bytes);var window=new PreviewWindow(owner,lease,file){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000};
        bool ready=false,timeout=false;int ticks=0;var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
        timer.Tick+=(s,e)=>{ticks++;if(window.Ready&&!ready){ready=true;Capture(window,Path.GetFileNameWithoutExtension(name));if(!automaticEnd)window.Close();}if(ticks>120){timeout=true;window.Close();}};
        timer.Start();window.ShowDialog();timer.Stop();
        Check(await lease.DeleteAsync(),"Temporary deleted after viewer: "+name);Check(!Directory.Exists(lease.DirectoryPath),"No cache residue: "+name);
        if(window.Failure!=null)throw new Exception("Viewer failed: "+name,window.Failure);
        Check(ready&&!timeout,automaticEnd?"Actual media end closes viewer":"Viewer renders and closes: "+name);
    }
    static async Task UnavailableOrClosed(Window owner,string root,string name,byte[] bytes,bool closeEarly)
    {
        var file=Metadata(name,bytes);var lease=Lease(root,file,bytes);var window=new PreviewWindow(owner,lease,file){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000};
        if(closeEarly)window.Loaded+=(s,e)=>window.Close();
        bool timeout=false;var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(12)};timer.Tick+=(s,e)=>{timeout=true;window.Close();};timer.Start();window.ShowDialog();timer.Stop();
        Check(!timeout&&(closeEarly?window.Failure==null:window.Failure!=null),closeEarly?"Closing during PDF loading completes safely":"Invalid content closes viewer: "+name);
        Check(await lease.DeleteAsync()&&!Directory.Exists(lease.DirectoryPath),"Failed or early-closed preview releases file: "+name);
    }
    static async Task Run(Window owner,string root)
    {
        byte[] bytes=Encoding.UTF8.GetBytes("<script>Do not execute</script>\nAção · 日本語");var file=Metadata("test.html",bytes);
        var lease=Lease(root,file,bytes);string saved=Path.Combine(root,"saved.html");lease.SaveCopy(saved);Reject(()=>lease.SaveCopy(saved),"Explicit save never overwrites");Check(await lease.DeleteAsync()&&File.ReadAllBytes(saved).SequenceEqual(bytes),"Cleanup preserves explicitly saved copy");
        var invalid=new TemporaryPreview(root);File.WriteAllBytes(invalid.FilePath,new byte[]{1});Reject(()=>invalid.VerifyAndName(file),"Hash mismatch rejected before opening");Check(await invalid.DeleteAsync(),"Invalid data cleaned");
        foreach(string name in new[]{"extensionless","report.日本語","report."+new string('a',20)}){var unusual=Lease(root,Metadata(name,bytes),bytes);Check(Path.GetExtension(unusual.FilePath)==".bin"&&await unusual.DeleteAsync(),"Unusual extension has cleanable cache: "+name);}
        var stale=Lease(root,file,bytes);Check(TemporaryPreview.CleanStale(root)==0&&!Directory.Exists(stale.DirectoryPath),"Restart removes abandoned owned cache");
        var locked=Lease(root,file,bytes);using(var handle=new FileStream(locked.FilePath,FileMode.Open,FileAccess.Read,FileShare.None))Check(!await locked.DeleteAsync(),"Locked cleanup reports failure without deleting ownership marker");Check(TemporaryPreview.CleanStale(root)==0&&!Directory.Exists(locked.DirectoryPath),"Cleanup retries after lock released");
        string foreign=Path.Combine(root,"preview-cache",new string('f',32));Directory.CreateDirectory(foreign);File.WriteAllText(Path.Combine(foreign,"keep.txt"),"unowned");Check(TemporaryPreview.CleanStale(root)==1&&File.Exists(Path.Combine(foreign,"keep.txt")),"Unowned files preserved");
        Check(PreviewWindow.Kind("program.exe")==null&&PreviewWindow.Kind("archive.zip")==null,"Unsupported files are never executed");
        await View(owner,root,"text.html",bytes,false);
        var pixels=Enumerable.Repeat((byte)150,64*64*4).ToArray();var bitmap=BitmapSource.Create(64,64,96,96,PixelFormats.Bgra32,null,pixels,64*4);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));byte[] png;using(var stream=new MemoryStream()){encoder.Save(stream);png=stream.ToArray();}await View(owner,root,"image.png",png,false);
        await View(owner,root,"document.pdf",File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tests","fixtures","document.pdf")),false);
        await View(owner,root,"audio.wav",File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tests","fixtures","audio.wav")),true);
        await UnavailableOrClosed(owner,root,"invalid.png",bytes,false);
        await UnavailableOrClosed(owner,root,"invalid.pdf",bytes,false);
        await UnavailableOrClosed(owner,root,"invalid.wav",bytes,false);
        await UnavailableOrClosed(owner,root,"early.pdf",File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"tests","fixtures","document.pdf")),true);
        var history=new ShareHistory(root);var share=history.Begin("123",file,"user:456",false);Reject(()=>new ShareHistory(root).Begin("123",file,"user:456",false),"Interrupted share cannot duplicate automatically");history.Complete(share);Check(new ShareHistory(root).Begin("123",file,"user:456",false).Pending,"Confirmed share permits explicit new share");
        history=new ShareHistory(root);share=history.Begin("123",file,"user:456",true);history.Complete(share);Check(new ShareHistory(root).Begin("123",file,"user:456",false).Pending,"Explicit retry acknowledges prior uncertainty durably");
    }
    [STAThread] public static int Main(string[] args)
    {
        string root=Path.Combine(Path.GetTempPath(),"lume-preview-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        output=args.Length==1?Path.GetFullPath(args[0]):Path.Combine(root,"evidence");Directory.CreateDirectory(output);int result=1;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        app.Startup+=async(s,e)=>{Window owner=null;try{L.Initialize(root);using(var stream=typeof(LibraryStore).Assembly.GetManifestResourceStream("MainWindow.xaml"))owner=(Window)XamlReader.Load(stream);owner.ShowInTaskbar=false;owner.ShowActivated=false;owner.WindowStartupLocation=WindowStartupLocation.Manual;owner.Left=-5000;owner.Top=-5000;owner.Show();await Run(owner,root);Console.WriteLine("PASS "+checks+" preview/share checks; synthetic data and real local viewers, no Telegram.");result=0;}catch(Exception ex){Console.Error.WriteLine(ex);File.WriteAllText(Path.Combine(output,"preview-error.txt"),ex.ToString());}finally{if(owner!=null)owner.Close();app.Shutdown();}};
        app.Run();Directory.Delete(root,true);return result;
    }
}
