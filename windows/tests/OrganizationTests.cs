using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LumeDrive;
internal static class OrganizationTests
{
    static int checks;static string output;
    const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;Console.WriteLine("PASS "+label);}
    static void Call(MainController c,string method,params object[] args){typeof(MainController).GetMethod(method,Flags).Invoke(c,args);}
    static void Set(MainController c,string name,object value){typeof(MainController).GetField(name,Flags).SetValue(c,value);}
    static T Find<T>(MainController c,string name) where T:class{return c.Window.FindName(name) as T;}
    static void Click(MainController c,string name){Find<Button>(c,name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));c.Window.UpdateLayout();}
    static ListBoxItem Entry(MainController c,string id){var list=Find<ListBox>(c,"Files");var view=list.Items.Cast<ItemView>().Single(x=>x.Item.Id==id);list.ScrollIntoView(view);c.Window.UpdateLayout();return (ListBoxItem)list.ItemContainerGenerator.ContainerFromItem(view);}
    static void Select(MainController c,string id){Find<ListBox>(c,"Files").SelectedItem=Find<ListBox>(c,"Files").Items.Cast<ItemView>().Single(x=>x.Item.Id==id);}
    static DragEventArgs Drag(MainController c,string id,IDataObject data,RoutedEvent ev)
    {
        var entry=Entry(c,id);var args=(DragEventArgs)Activator.CreateInstance(typeof(DragEventArgs),Flags,null,new object[]{data,DragDropKeyStates.LeftMouseButton,DragDropEffects.Copy|DragDropEffects.Move,entry,new Point(5,5)},null);args.RoutedEvent=ev;entry.RaiseEvent(args);return args;
    }
    static void Capture(FrameworkElement element,string name)
    {
        element.UpdateLayout();var image=new RenderTargetBitmap((int)element.ActualWidth,(int)element.ActualHeight,96,96,PixelFormats.Pbgra32);var visual=new DrawingVisual();using(var dc=visual.RenderOpen()){if(element.FlowDirection==FlowDirection.RightToLeft)dc.PushTransform(new ScaleTransform(-1,1,element.ActualWidth/2,0));dc.DrawRectangle(new VisualBrush(element),null,new Rect(0,0,element.ActualWidth,element.ActualHeight));}image.Render(visual);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using(var stream=File.Create(Path.Combine(output,name+".png")))encoder.Save(stream);
    }
    static MenuItem Menu(MainController c,string tag){return Find<ListBox>(c,"Files").ContextMenu.Items.Cast<MenuItem>().Single(x=>(string)x.Tag==tag);}
    static async Task Run(MainController c,LibraryStore store,string root,Func<bool> accepted,Action<bool> accept)
    {
        string source=Path.Combine(root,"original.txt"),external=Path.Combine(root,"external.txt");File.WriteAllText(source,"original");File.WriteAllText(external,"external");store.ReferencePaths(new[]{source},null);string file=store.Items.Single().Id;
        var folder=store.CreateFolder(null,"Projects");var nested=store.CreateFolder(folder.Id,"Notes");var archived=store.CreateFolder(null,"Archived folder");store.CreateFolder(archived.Id,"Hidden child");store.SetArchived(archived.Id,true);
        Click(c,"FoldersSummary");Check(Find<ListBox>(c,"Files").Items.Count==2&&!Find<ComboBox>(c,"Filter").IsEnabled,"Folders card opens nested active folders and excludes archived trees");Check(Find<TextBlock>(c,"FoldersCount").Text=="Folders: 2","Folders summary counts only available folders");Capture((FrameworkElement)c.Window.Content,"folders-en");
        Click(c,"NavFiles");var token=new object();Set(c,"activeDrag",token);Set(c,"dragSource",file);var data=new DataObject();data.SetData("LumeDrive.LibraryItem.v1",token);
        Check(Drag(c,folder.Id,data,DragDrop.DragOverEvent).Effects==DragDropEffects.Move,"Internal drag offers move onto folder");Drag(c,folder.Id,data,DragDrop.DropEvent);Check(store.Items.Single(x=>x.Id==file).ParentId==folder.Id&&File.Exists(source)&&!Directory.GetFiles(Path.Combine(store.RootPath,"blobs")).Any(),"Folder drop changes only reference organization");Set(c,"activeDrag",null);Set(c,"dragSource",null);
        Check(Drag(c,folder.Id,data,DragDrop.DragOverEvent).Effects==DragDropEffects.None,"Foreign drag token is rejected");
        Click(c,"FoldersSummary");var externalData=new DataObject(DataFormats.FileDrop,new[]{external});accept(true);Check(Drag(c,nested.Id,externalData,DragDrop.DragOverEvent).Effects==DragDropEffects.Copy,"Explorer drop accepted on folder in Folders view");Drag(c,nested.Id,externalData,DragDrop.DropEvent);
        for(int i=0;i<100&&(bool)typeof(MainController).GetField("busy",Flags).GetValue(c);i++)await Task.Delay(50);
        Check(store.Items.Any(x=>x.SourcePath==external&&x.ParentId==nested.Id)&&!Directory.GetFiles(Path.Combine(store.RootPath,"blobs")).Any(),"Explorer drop adds reference in chosen folder with no blob copy");
        Click(c,"FoldersSummary");var selection=Find<ListBox>(c,"Files");selection.SelectedItems.Add(selection.Items.Cast<ItemView>().Single(x=>x.Item.Id==folder.Id));selection.SelectedItems.Add(selection.Items.Cast<ItemView>().Single(x=>x.Item.Id==nested.Id));
        Check(selection.SelectionMode==SelectionMode.Extended&&selection.SelectedItems.Count==2,"Library supports extended multiple selection");Call(c,"BuildContextMenu");Check(selection.ContextMenu.Items.Count==1&&(string)((MenuItem)selection.ContextMenu.Items[0]).Tag=="TelegramUpload","Multiple selection exposes batch send without single-item destructive actions");Capture((FrameworkElement)c.Window.Content,"multiple-folders-en");
        Entry(c,folder.Id).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Right){RoutedEvent=Mouse.PreviewMouseDownEvent});Check(selection.SelectedItems.Count==2,"Right-click preserves selected group");
        var inspection=c.Window.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>{var dialog=c.Window.OwnedWindows.OfType<TelegramWindow>().Single();var locals=(ListBox)typeof(TelegramWindow).GetField("localFiles",Flags).GetValue(dialog);Check(locals.SelectedItems.Count==2&&locals.SelectedItems.Cast<LibraryItem>().All(x=>x.Kind=="file"),"Opening Telegram expands overlapping folders into unique files");var bridge=(TelegramBridge)typeof(TelegramWindow).GetField("bridge",Flags).GetValue(dialog);Check(!bridge.IsRunning,"Batch selection does not connect or send automatically");dialog.Close();}));Click(c,"TelegramUpload");await inspection.Task;
        Click(c,"NavFiles");Find<TextBox>(c,"Search").Text="original";var entry=Entry(c,file);entry.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Right){RoutedEvent=Mouse.PreviewMouseDownEvent});Check(Find<ListBox>(c,"Files").SelectedItem is ItemView&&((ItemView)Find<ListBox>(c,"Files").SelectedItem).Item.Id==file,"Right click selects target file");Call(c,"BuildContextMenu");
        var actions=Find<StackPanel>(c,"Actions").Children.OfType<Button>().Where(x=>x.Visibility==Visibility.Visible).Select(x=>x.Name).ToArray();Check(actions.SequenceEqual(Find<ListBox>(c,"Files").ContextMenu.Items.Cast<MenuItem>().Select(x=>(string)x.Tag)),"Context menu exactly matches visible detail actions");
        var menu=Find<ListBox>(c,"Files").ContextMenu;menu.PlacementTarget=entry;menu.IsOpen=true;await Task.Delay(80);Capture(menu,"context-menu-en");menu.IsOpen=false;
        Menu(c,"Favorite").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));Check(store.Items.Single(x=>x.Id==file).Favorite,"Context action uses same favorite handler");
        Select(c,file);File.Move(source,source+".moved");Call(c,"Details");var notice=Find<TextBlock>(c,"ReferenceNotice");Check(notice.Visibility==Visibility.Visible&&notice.Text.Contains("Telegram")&&notice.Text.Contains("unavailable"),"Moved original displays conditional Telegram preservation notice");Capture((FrameworkElement)c.Window.Content,"missing-original-en");
        foreach(var language in L.Languages){Find<ComboBox>(c,"LanguageSelector").SelectedItem=language;Select(c,file);Check(Find<TextBlock>(c,"ReferenceNotice").Text.Contains("Telegram")&&Find<Button>(c,"UseOriginal").Visibility==Visibility.Visible,"Missing original notice and relink action: "+language.Code);if(language.Code=="pt"||language.Code=="ar")Capture((FrameworkElement)c.Window.Content,"missing-original-"+language.Code);}
        Find<ComboBox>(c,"LanguageSelector").SelectedItem=L.Languages.Single(x=>x.Code=="en");Select(c,file);Click(c,"Trash");Click(c,"NavTrash");Select(c,file);Call(c,"BuildContextMenu");Check(menu.Items.Cast<MenuItem>().Select(x=>(string)x.Tag).SequenceEqual(new[]{"Restore","DeletePermanently"}),"Trash context exposes restore and permanent removal only");Check(Find<TextBlock>(c,"StorageText").Text.Contains("References"),"Reference count translated into English");Capture((FrameworkElement)c.Window.Content,"trash-en");accept(false);Click(c,"DeletePermanently");Check(store.Items.Any(x=>x.Id==file),"Declined permanent removal keeps reference");accept(true);Click(c,"DeletePermanently");Check(!store.Items.Any(x=>x.Id==file)&&File.Exists(source+".moved"),"Confirmed permanent removal preserves external file");
        Check(accepted(),"Confirmation injection remains explicit and local");
    }
    [STAThread] public static int Main(string[] args)
    {
        string root=Path.Combine(Path.GetTempPath(),"lume-organization-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);output=Path.GetFullPath(args[0]);Directory.CreateDirectory(output);int result=1;
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};app.Startup+=async(s,e)=>{MainController c=null;try{L.Initialize(root);using(var store=new LibraryStore(Path.Combine(root,"library"))){bool accept=true;c=new MainController(store,null,root,(title,message)=>accept);c.Window.ShowInTaskbar=false;c.Window.ShowActivated=false;c.Window.WindowStartupLocation=WindowStartupLocation.Manual;c.Window.Left=-5000;c.Window.Top=-5000;c.Window.Show();await Run(c,store,root,()=>accept,x=>accept=x);Console.WriteLine("PASS "+checks+" organization UI checks; synthetic files, no Telegram.");result=0;}}catch(Exception ex){Console.Error.WriteLine(ex);File.WriteAllText(Path.Combine(output,"organization-error.txt"),ex.ToString());}finally{if(c!=null)c.Window.Close();app.Shutdown();}};
        app.Run();if(Path.GetFullPath(root).StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(root).StartsWith("lume-organization-tests-"))Directory.Delete(root,true);return result;
    }
}
