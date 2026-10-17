using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace LumeDrive
{
    public sealed class ItemView
    {
        public LibraryItem Item { get; set; }
        public string Name { get { return Item.Name; } }
        public string Category { get { return Categorize(Item); } }
        public string IconPath { get { return Item.Kind == "folder" ? "M2,7 L12,7 L15,11 L30,11 L30,28 L2,28 Z" : Category == "image" ? "M2,4 L30,4 L30,28 L2,28 Z M2,24 L11,14 L19,22 L23,17 L30,24 M21,10 A2,2 0 1 0 25,10 A2,2 0 1 0 21,10" : Category == "media" ? "M4,3 L28,16 L4,29 Z" : "M7,2 L20,2 L27,9 L27,30 L7,30 Z M20,2 L20,9 L27,9 M12,16 L22,16 M12,21 L22,21"; } }
        public string Glyph { get { return Item.Kind == "folder" ? "\uE8B7" : Category == "image" ? "\uEB9F" : Category == "media" ? "\uE714" : "\uE8A5"; } }
        public string Tint { get { return Item.Kind == "folder" ? "#F8EDD8" : Category == "image" ? "#E3F0EC" : Category == "media" ? "#F8E5E7" : "#EBE6FA"; } }
        public string Ink { get { return Item.Kind == "folder" ? "#C69C50" : Category == "image" ? "#5C9E8F" : Category == "media" ? "#B97688" : "#9580CB"; } }
        public string Subtitle { get { return Item.Kind == "folder" ? L.T("Pasta") : Item.SourcePath!=null&&!File.Exists(Item.SourcePath)?L.T("Original indisponível"):FormatBytes(Item.Size)+(Item.SourcePath==null?"":" · ↗"); } }
        public string Date { get { return Item.ModifiedUtc.ToLocalTime().ToString("dd MMM yyyy"); } }
        public string FavoriteMark { get { return Item.Favorite ? "★" : ""; } }
        public static string Categorize(LibraryItem item)
        {
            if (item.Kind == "folder") return "folder";
            string ext = Path.GetExtension(item.Name).ToLowerInvariant();
            if (new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" }.Contains(ext)) return "image";
            if (new[] { ".mp3", ".mp4", ".wav", ".m4a", ".ogg", ".webm", ".mov", ".mkv" }.Contains(ext)) return "media";
            return "document";
        }
        public static string FormatBytes(long n) { return n >= 1073741824 ? (n / 1073741824.0).ToString("0.0") + " GB" : n >= 1048576 ? (n / 1048576.0).ToString("0.0") + " MB" : n >= 1024 ? (n / 1024.0).ToString("0.0") + " KB" : n + " B"; }
    }

    public sealed class MainController
    {
        private readonly Appearance appearance;
        public Window Window { get; private set; }
        private readonly LibraryStore store;
        private readonly string accountRoot;
        private readonly LocalizedUI localization;
        public static readonly Uri ProductWebsite=new Uri("https://AntonioFradique.net");
        private readonly Action<Uri> openBrowser;
        private string section = "files", folder;
        private bool listMode, sortDate, busy;
        private readonly Func<string,string,bool> confirmAction;
        private const string DragFormat="LumeDrive.LibraryItem.v1";
        private Point dragStart;
        private string dragSource;
        private object activeDrag;
        private ListBoxItem dropHighlight;
        private readonly Dictionary<string, string> titles = new Dictionary<string, string> { {"files", "Os teus ficheiros"}, {"folders", "Pastas"}, {"recent", "Adicionados recentemente"}, {"favorites", "Os teus favoritos"}, {"archive", "Arquivo"}, {"trash", "Lixo"} };
        private T Find<T>(string name) where T : class { return Window.FindName(name) as T; }
        private void Bind(string name, Action action) { Find<Button>(name).Click += (s, e) => Safe(action); }
        private void Safe(Action action) { if (busy) return; try { action(); } catch (Exception ex) { MessageBox.Show(Window, L.Error(ex), "Lume Drive", MessageBoxButton.OK, MessageBoxImage.Information); } }
        private List<LibraryItem> Selection {get{return Find<ListBox>("Files").SelectedItems.Cast<ItemView>().Select(x=>x.Item).ToList();}}
        private LibraryItem Selected { get { var value = Find<ListBox>("Files").SelectedItem as ItemView; return value == null ? null : value.Item; } }
        public MainController(LibraryStore store,Action<Uri> browser=null,string accountRoot=null,Func<string,string,bool> confirmAction=null)
        {
            this.store = store;this.accountRoot=accountRoot??store.RootPath;openBrowser=browser??(uri=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true}));
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml")) Window = (Window)XamlReader.Load(stream);
            this.confirmAction=confirmAction??((title,message)=>MessageBox.Show(Window,message,title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes);
            var delete=new Button{Name="DeletePermanently",Content=L.T("Apagar definitivamente…"),Foreground=Brush("#B16E79"),Margin=new Thickness(0,0,0,8),Visibility=Visibility.Collapsed};Window.RegisterName(delete.Name,delete);Find<StackPanel>("Actions").Children.Add(delete);
            var original=new Button{Name="UseOriginal",Content=L.T("Usar ficheiro original…"),Margin=new Thickness(0,0,0,8),Visibility=Visibility.Collapsed};Window.RegisterName(original.Name,original);Find<StackPanel>("Actions").Children.Insert(3,original);
            var notice=new TextBlock{Name="ReferenceNotice",TextWrapping=TextWrapping.Wrap,Foreground=Brush("#A16B25"),Margin=new Thickness(0,12,0,0),Visibility=Visibility.Collapsed};Window.RegisterName(notice.Name,notice);var detailPanel=(StackPanel)Find<TextBlock>("DetailType").Parent;detailPanel.Children.Insert(detailPanel.Children.IndexOf(Find<TextBlock>("DetailType"))+1,notice);
            appearance=new Appearance(Window,this.accountRoot);Window.Closed+=(s,e)=>appearance.Dispose();
            localization=new LocalizedUI(Window);
            var languages=Find<ComboBox>("LanguageSelector");languages.ItemsSource=L.Languages;languages.SelectedItem=L.Languages.First(x=>x.Code==L.Code);
            languages.SelectionChanged+=(s,e)=>Safe(()=>{var selected=languages.SelectedItem as AppLanguage;if(selected!=null&&selected.Code!=L.Code)L.Set(selected.Code);});
            Action languageChanged=()=>{localization.Apply();languages.SelectedItem=L.Languages.First(x=>x.Code==L.Code);Refresh();};L.Changed+=languageChanged;Window.Closed+=(s,e)=>L.Changed-=languageChanged;
            Bind("MoreProducts",()=>openBrowser(ProductWebsite));
            Bind("Settings",()=>OpenSettings("accounts"));Bind("NavSettings",()=>OpenSettings("accounts"));Bind("ThemeToggle",()=>OpenSettings("appearance"));Bind("AccountsShortcut",OpenTelegram);
            Bind("EmptyImport",ChooseImport);Bind("EmptyFolder",NewFolder);
            Bind("NewMenu",OpenNewMenu);
            Bind("DocumentsSummary",()=>SetCategory(2));Bind("ImagesSummary",()=>SetCategory(3));Bind("MediaSummary",()=>SetCategory(4));
            Bind("NavFiles", () => Navigate("files")); Bind("NavRecent", () => Navigate("recent")); Bind("NavFavorites", () => Navigate("favorites")); Bind("NavArchive", () => Navigate("archive")); Bind("NavTrash", () => Navigate("trash"));
            Bind("FoldersSummary",()=>Navigate("folders"));Bind("DeletePermanently",DeleteSelectedPermanently);
            Bind("UseOriginal",UseOriginal);
            Bind("NavBackup",OpenBackup);Bind("NavTelegram", OpenTelegram);Bind("TelegramUpload",OpenTelegram);
            Bind("NewFolder", NewFolder); Bind("Import", ChooseImport); Bind("GoUp", GoUp);
            Bind("Sort", () => { sortDate = !sortDate; Refresh(); }); Bind("ViewMode", () => { listMode = !listMode; Refresh(); });
            Bind("Favorite", () => Mutate(x => store.ToggleFavorite(x.Id), L.T("Concluído.")));
            Bind("Rename", Rename); Bind("Move", Move); Bind("Archive", () => Mutate(x => store.SetArchived(x.Id, !x.Archived), L.T("Concluído.")));
            Bind("Trash", () => Mutate(x => store.Trash(x.Id), L.T("Concluído.")));
            Bind("Restore", () => Mutate(x => store.Restore(x.Id), L.T("Concluído."))); Bind("Export", Export); Bind("Preview", OpenSelected);
            Bind("Demo", () => { CreateDemo(store); Refresh(); Status(L.T("Concluído.")); });
            Find<TextBox>("Search").TextChanged += (s, e) => {Find<TextBlock>("SearchHint").Visibility=Find<TextBox>("Search").Text.Length==0?Visibility.Visible:Visibility.Collapsed;if (!busy) Refresh(); };
            Find<ComboBox>("Filter").SelectionChanged += (s, e) => { if (!busy) Refresh(); };
            Find<ListBox>("Files").SelectionChanged += (s, e) => Details();
            Find<ListBox>("Files").MouseDoubleClick += (s, e) => {if(Selection.Count==1)Safe(OpenSelected);};
            Window.AllowDrop = true;
            var dragFiles=Find<ListBox>("Files");
            dragFiles.PreviewMouseLeftButtonDown+=(s,e)=>{dragStart=e.GetPosition(dragFiles);var entry=EntryAt(e.OriginalSource);dragSource=entry==null?null:((ItemView)entry.Content).Item.Id;};
            dragFiles.PreviewMouseLeftButtonUp+=(s,e)=>{if(activeDrag==null)dragSource=null;};
            dragFiles.PreviewMouseMove+=(s,e)=>{if(Selection.Count>1||busy||activeDrag!=null||dragSource==null||e.LeftButton!=MouseButtonState.Pressed)return;var point=e.GetPosition(dragFiles);if(Math.Abs(point.X-dragStart.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(point.Y-dragStart.Y)<SystemParameters.MinimumVerticalDragDistance)return;var item=store.Items.FirstOrDefault(x=>x.Id==dragSource);if(item==null||item.Trashed||item.Archived)return;try{activeDrag=new object();var data=new DataObject();data.SetData(DragFormat,activeDrag);DragDrop.DoDragDrop(dragFiles,data,DragDropEffects.Move);}finally{activeDrag=null;dragSource=null;HighlightDrop(null);}};
            Window.DragOver+=OnDragOver;Window.Drop+=OnDrop;Window.DragLeave+=(s,e)=>HighlightDrop(null);
            dragFiles.ContextMenu=new ContextMenu();dragFiles.PreviewMouseRightButtonDown+=(s,e)=>{var entry=EntryAt(e.OriginalSource);if(entry==null)dragFiles.UnselectAll();else if(!entry.IsSelected)dragFiles.SelectedItem=entry.Content;};dragFiles.ContextMenuOpening+=(s,e)=>{if(busy||Selected==null){e.Handled=true;return;}BuildContextMenu();};
            Window.PreviewKeyDown += (s, e) => {
                if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { Find<TextBox>("Search").Focus(); e.Handled = true; }
                if (e.OriginalSource is TextBox) return;
                if(Selection.Count>1&&(e.Key==Key.Delete||e.Key==Key.Enter||e.Key==Key.F2)){e.Handled=true;return;}
                if (e.Key == Key.Enter) Safe(OpenSelected);
                if (e.Key == Key.F2) Safe(Rename);
                if (e.Key == Key.Delete) {if(section=="trash")Safe(DeleteSelectedPermanently);else Safe(() => Mutate(x => store.Trash(x.Id), L.T("Concluído.")));e.Handled=true;}
                if (e.Key == Key.Back) Safe(GoUp);
            };
            Window.Closing += (s, e) => { if (busy) { e.Cancel = true; Status(L.T("Aguarda que a cópia termine antes de fechar.")); } };
            Refresh();if(TemporaryPreview.CleanStale(store.RootPath)>0)Status(L.T("Não foi possível apagar a cópia temporária. A limpeza será repetida ao reabrir a aplicação."));
            if(store.HasPendingDeletion)Status(L.T("A eliminação local ficou pendente. A limpeza será repetida ao reabrir a aplicação."));
            var availability=new DispatcherTimer{Interval=TimeSpan.FromSeconds(5)};availability.Tick+=(s,e)=>{if(!busy&&Window.IsActive&&Selected!=null&&Selected.SourcePath!=null)Details();};availability.Start();Window.Closed+=(s,e)=>availability.Stop();Window.Activated+=(s,e)=>{if(!busy){var ids=Selection.Select(x=>x.Id).ToList();Refresh();var list=Find<ListBox>("Files");foreach(var item in list.Items.Cast<ItemView>().Where(x=>ids.Contains(x.Item.Id)))list.SelectedItems.Add(item);}};
        }
        private void Navigate(string next) { section = next; folder = null;Find<ComboBox>("Filter").SelectedIndex=0; Find<TextBox>("Search").Text = ""; Refresh(); }
        private ListBoxItem EntryAt(object source){return source is DependencyObject?ItemsControl.ContainerFromElement(Find<ListBox>("Files"),(DependencyObject)source) as ListBoxItem:null;}
        private LibraryItem DropFolder(object source)
        {var entry=EntryAt(source);var view=entry==null?null:entry.Content as ItemView;if(view==null)return null;var all=store.Items;var item=all.FirstOrDefault(x=>x.Id==view.Item.Id);return item!=null&&item.Kind=="folder"&&!item.Trashed&&!item.Archived&&!HiddenByAncestor(item,all)?item:null;}
        private void HighlightDrop(ListBoxItem entry){if(dropHighlight!=null)dropHighlight.Opacity=1;dropHighlight=entry;if(entry!=null)entry.Opacity=0.65;}
        private bool OwnDrag(IDataObject data){return activeDrag!=null&&data.GetDataPresent(DragFormat,false)&&ReferenceEquals(data.GetData(DragFormat,false),activeDrag);}
        private void OnDragOver(object sender,DragEventArgs e)
        {
            e.Effects=DragDropEffects.None;var target=DropFolder(e.OriginalSource);
            if(!busy){if(OwnDrag(e.Data)&&target!=null&&store.CanMove(dragSource,target.Id))e.Effects=DragDropEffects.Move;else if(!e.Data.GetDataPresent(DragFormat,false)&&e.Data.GetDataPresent(DataFormats.FileDrop)&&(target!=null||section=="files"))e.Effects=DragDropEffects.Copy;}
            HighlightDrop(e.Effects==DragDropEffects.None?null:target==null?null:EntryAt(e.OriginalSource));e.Handled=true;
        }
        private void OnDrop(object sender,DragEventArgs e)
        {
            HighlightDrop(null);e.Handled=true;e.Effects=DragDropEffects.None;if(busy)return;var target=DropFolder(e.OriginalSource);
            if(OwnDrag(e.Data)){if(target!=null&&store.CanMove(dragSource,target.Id))Safe(()=>{store.Move(dragSource,target.Id);Refresh();Status(L.F("Movido para {0}.",target.Name));e.Effects=DragDropEffects.Move;});}
            else if(!e.Data.GetDataPresent(DragFormat,false)&&e.Data.GetDataPresent(DataFormats.FileDrop)&&(target!=null||section=="files")){var paths=e.Data.GetData(DataFormats.FileDrop) as string[];if(paths!=null)Safe(()=>ConfirmImport(paths,target==null?null:target.Id));}
        }
        private void BuildContextMenu()
        {
            var menu=Find<ListBox>("Files").ContextMenu;menu.Items.Clear();menu.FlowDirection=Window.FlowDirection;
            foreach(var button in Find<StackPanel>("Actions").Children.OfType<Button>().Where(x=>x.Visibility==Visibility.Visible))
            {var action=button;var item=new MenuItem{Header=action.Content,IsEnabled=action.IsEnabled,Tag=action.Name};item.Click+=(s,e)=>action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));menu.Items.Add(item);}
        }
        private void DeleteSelectedPermanently()
        {
            var item=Selected;if(item==null||!item.Trashed)return;var tree=store.TrashContents(item.Id);
            if(!confirmAction(L.T("Apagar definitivamente…"),L.F("Apagar definitivamente {0}?\n\nElementos: {1}. Esta ação não pode ser desfeita na biblioteca. As cópias no Telegram, os originais e os backups não serão apagados.",item.Name,tree.Count)))return;
            store.DeletePermanently(item.Id);Refresh();Status(L.T(store.HasPendingDeletion?"A eliminação local ficou pendente. A limpeza será repetida ao reabrir a aplicação.":"Eliminado definitivamente da biblioteca local."));
        }
        private void OpenBackup(){new BackupWindow(Window,store).ShowDialog();Refresh();}
        private void OpenNewMenu()
        {
            var button=Find<Button>("NewMenu");var menu=new ContextMenu{PlacementTarget=button,FlowDirection=Window.FlowDirection};button.ContextMenu=menu;menu.Resources.MergedDictionaries.Add(Window.Resources);menu.SetResourceReference(ContextMenu.BackgroundProperty,"Surface");menu.SetResourceReference(ContextMenu.ForegroundProperty,"TextBrush");
            var add=new MenuItem{Header=L.T("Importar"),IsEnabled=Find<Button>("Import").IsEnabled};add.Click+=(s,e)=>Safe(ChooseImport);
            var create=new MenuItem{Header=L.T("Nova pasta"),IsEnabled=Find<Button>("NewFolder").IsEnabled};create.Click+=(s,e)=>Safe(NewFolder);
            var account=new MenuItem{Header=L.T("Adicionar conta Telegram"),Tag="AddTelegramAccount"};account.Click+=(s,e)=>Safe(()=>{new TelegramWindow(Window,store,null,accountRoot,null,true).ShowDialog();Refresh();});
            menu.Items.Add(add);menu.Items.Add(create);menu.Items.Add(new Separator());menu.Items.Add(account);menu.IsOpen=true;
        }
        private void OpenSettings(string page){new SettingsWindow(Window,store,accountRoot,appearance,openBrowser,page).ShowDialog();Refresh();}
        private void SetCategory(int index){if(section=="folders")Navigate("files");Find<ComboBox>("Filter").SelectedIndex=index;}
        private void OpenTelegram(){var selected=Selected;var dialog=new TelegramWindow(Window,store,selected==null?null:selected.Id,accountRoot,Selection.Select(x=>x.Id));dialog.ShowDialog();Refresh();}
        private bool HiddenByAncestor(LibraryItem x, List<LibraryItem> all)
        {
            string p = x.ParentId;
            while (p != null) { var parent = all.FirstOrDefault(y => y.Id == p); if (parent == null) return true; if (parent.Trashed || parent.Archived) return true; p = parent.ParentId; }
            return false;
        }
        private void Refresh(string selectId = null)
        {
            var all = store.Items;
            IEnumerable<LibraryItem> query = all;
            string search = Find<TextBox>("Search").Text.Trim();
            if (section == "trash") query = query.Where(x => x.Trashed && (x.ParentId == null || !all.Any(p => p.Id == x.ParentId && p.Trashed)));
            else if (section == "archive") query = query.Where(x => !x.Trashed && x.Archived && !HiddenByAncestor(x, all));
            else query = query.Where(x => !x.Trashed && !x.Archived && !HiddenByAncestor(x, all));
            if (section == "favorites") query = query.Where(x => x.Favorite);
            if (section == "recent") query = query.Where(x => x.Kind == "file");
            if (section == "folders") query = query.Where(x => x.Kind == "folder");
            if (search.Length > 0) query = query.Where(x => x.Name.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0);
            else if (section == "files") query = query.Where(x => x.ParentId == folder);
            int filter = Find<ComboBox>("Filter").SelectedIndex;
            string[] kinds = { "", "folder", "document", "image", "media" };
            if (filter > 0) query = query.Where(x => ItemView.Categorize(x) == kinds[filter]);
            query = sortDate || section == "recent" ? query.OrderByDescending(x => x.ModifiedUtc) : query.OrderBy(x => x.Kind == "folder" ? 0 : 1).ThenBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase);
            var views = query.Select(x => new ItemView { Item = x }).ToList();
            var files = Find<ListBox>("Files");
            files.ItemTemplate = (DataTemplate)Window.Resources[listMode ? "RowTemplate" : "CardTemplate"];
            var panel = new FrameworkElementFactory(listMode ? typeof(StackPanel) : typeof(WrapPanel));
            files.ItemsPanel = new ItemsPanelTemplate(panel); files.ItemsSource = views;
            if (selectId != null) files.SelectedItem = views.FirstOrDefault(x => x.Item.Id == selectId);
            Find<StackPanel>("EmptyState").Visibility = views.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("Demo").Visibility = all.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            Find<TextBlock>("EmptyTitle").Text = all.Count == 0 ? L.T("Espaço para as tuas ideias") : L.T("Não há elementos nesta vista");
            Find<TextBlock>("EmptyDescription").Text = all.Count == 0 ? L.T("Importa ficheiros ou arrasta-os para esta janela.") : L.T("Experimenta outra pesquisa, filtro ou pasta.");
            Find<TextBlock>("PageTitle").Text = folder == null ? L.T(titles[section]) : all.First(x => x.Id == folder).Name;
            Find<TextBlock>("PageDescription").Text = L.T("Um lugar tranquilo para tudo o que importa.");
            Find<TextBlock>("Breadcrumb").Text = folder == null ? (search.Length > 0 ? L.T("Resultados na biblioteca") : L.T("Biblioteca")) : L.T("Biblioteca")+" / " + FolderPath(folder, all);
            Find<Button>("GoUp").IsEnabled = folder != null;
            Find<Button>("Sort").Content = sortDate ? L.T("Data ↓") : "A–Z ↓";
            Find<Button>("ViewMode").Content = listMode ? "▦" : "☷";
            Find<Button>("Import").IsEnabled = section == "files";
            Find<Button>("NewFolder").IsEnabled = section == "files"||section=="folders";Find<ComboBox>("Filter").IsEnabled=section!="folders";
            Find<Button>("EmptyImport").IsEnabled=Find<Button>("Import").IsEnabled;Find<Button>("EmptyFolder").IsEnabled=Find<Button>("NewFolder").IsEnabled;
            foreach (var pair in new[] { new[] {"NavFiles", "files"}, new[] {"NavRecent", "recent"}, new[] {"NavFavorites", "favorites"}, new[] {"NavArchive", "archive"}, new[] {"NavTrash", "trash"} })
            { var b = Find<Button>(pair[0]); b.SetResourceReference(Button.BackgroundProperty,pair[1]==section?"SelectionBrush":"AppBackground");b.SetResourceReference(Button.ForegroundProperty,"TextBrush"); }
            var active = all.Where(x => x.Kind == "file" && !x.Trashed).ToList();
            Find<TextBlock>("StorageText").Text = ItemView.FormatBytes(all.Where(x=>x.SourcePath==null).Sum(x => x.Size))+" · "+L.F("Referências: {0}",active.Count(x=>x.SourcePath!=null));
            Find<TextBlock>("DocumentsCount").Text = L.F("Ficheiros: {0}",active.Count(x => ItemView.Categorize(x) == "document"));
            Find<TextBlock>("ImagesCount").Text = L.F("Ficheiros: {0}",active.Count(x => ItemView.Categorize(x) == "image"));
            Find<TextBlock>("MediaCount").Text = L.F("Ficheiros: {0}",active.Count(x => ItemView.Categorize(x) == "media"));
            Find<TextBlock>("FoldersCount").Text=L.F("Pastas: {0}",all.Count(x=>x.Kind=="folder"&&!x.Trashed&&!x.Archived&&!HiddenByAncestor(x,all)));
            Status(L.F("Elementos: {0} · Biblioteca local",views.Count)); Details();
        }
        private static Brush Brush(string color) { return (Brush)new BrushConverter().ConvertFromString(color); }
        private static string FolderPath(string id, List<LibraryItem> all) { var names = new List<string>(); while (id != null) { var i = all.First(x => x.Id == id); names.Insert(0, i.Name); id = i.ParentId; } return string.Join(" / ", names); }
        private void GoUp() { if (folder != null) { folder = store.Items.First(x => x.Id == folder).ParentId; Refresh(); } }
        private void Details()
        {
            bool showDetails=Selection.Count>0;Find<Border>("DetailsPane").Visibility=showDetails?Visibility.Visible:Visibility.Collapsed;Find<ColumnDefinition>("DetailsColumn").Width=new GridLength(showDetails?256:0);
            if(Selection.Count>1)
            {
                var items=Selection;Find<StackPanel>("Actions").Visibility=Visibility.Visible;foreach(var button in Find<StackPanel>("Actions").Children.OfType<Button>())button.Visibility=Visibility.Collapsed;
                Find<TextBlock>("DetailName").Text=L.F("Selecionados: {0}",items.Count);Find<TextBlock>("DetailType").Text=L.T("Ctrl / Shift: selecionar vários ficheiros ou pastas para enviar.");foreach(string name in new[]{"DetailSize","DetailDate","DetailHash"})Find<TextBlock>(name).Text="";Find<TextBlock>("ReferenceNotice").Visibility=Visibility.Collapsed;Find<TextBlock>("DetailGlyph").Text="\uE8B7";
                Find<Button>("TelegramUpload").Visibility=items.Any(x=>!x.Trashed)?Visibility.Visible:Visibility.Collapsed;Find<Button>("TelegramUpload").Content=L.T("Enviar seleção para Telegram…");return;
            }
            Find<Button>("TelegramUpload").Content=L.T("Enviar para Telegram…");
            var i = Selected; Find<StackPanel>("Actions").Visibility = i == null ? Visibility.Collapsed : Visibility.Visible;
            Find<TextBlock>("DetailName").Text = i == null ? L.T("Tudo no seu lugar") : i.Name;
            Find<TextBlock>("DetailType").Text = i == null ? L.T("Seleciona um ficheiro ou uma pasta para veres os detalhes.") : i.Kind == "folder" ? L.T("Pasta")+" · "+L.T("Biblioteca") : (Path.GetExtension(i.Name).TrimStart('.').ToUpperInvariant() + " · "+L.T(i.SourcePath==null?"Cópia local":"Referência ao original"));
            Find<TextBlock>("DetailSize").Text = i == null ? "" : i.Kind == "folder" ? L.F("Elementos: {0} · Biblioteca local",store.Items.Count(x => x.ParentId == i.Id)) : L.F("Tamanho: {0}",ItemView.FormatBytes(i.Size));
            Find<TextBlock>("DetailDate").Text = i == null ? "" : L.F("Adicionado: {0}",i.CreatedUtc.ToLocalTime().ToString("g"));
            Find<TextBlock>("DetailHash").Text = i == null || i.Kind == "folder" ? "" : "SHA-256\n" + i.Sha256;
            Find<TextBlock>("DetailGlyph").Text = i == null ? "\uE8B7" : new ItemView { Item = i }.Glyph;
            var notice=Find<TextBlock>("ReferenceNotice");notice.Visibility=i!=null&&i.SourcePath!=null?Visibility.Visible:Visibility.Collapsed;
            if(i!=null&&i.SourcePath!=null)notice.Text=L.T(File.Exists(i.SourcePath)?"Referência ao original. Mover ou apagar o original fora da aplicação pode torná-lo indisponível aqui. Isso não apaga cópias já enviadas ao Telegram.":"Original indisponível: pode ter sido movido, apagado ou estar numa unidade desligada. Isso não apaga cópias já enviadas ao Telegram. Confirma no canal usando Atualizar / verificar envios.")+"\n"+i.SourcePath;
            if (i == null) return;
            Find<Button>("Preview").Content = i.Kind == "folder" ? L.T("Abrir pasta") : L.T("Pré-visualizar");
            Find<Button>("Preview").Visibility = i.Trashed ? Visibility.Collapsed : Visibility.Visible;
            Find<Button>("Export").Visibility = i.Kind == "file" && !i.Trashed ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("TelegramUpload").Visibility = !i.Trashed ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("Favorite").Content = i.Favorite ? "★  "+L.T("Remover dos favoritos") : "☆  "+L.T("Adicionar aos favoritos");
            Find<Button>("Archive").Content = i.Archived ? L.T("Retirar do arquivo") : L.T("Arquivar");
            foreach (string name in new[] { "Favorite", "Rename", "Move", "Archive", "Trash" }) Find<Button>(name).Visibility = i.Trashed ? Visibility.Collapsed : Visibility.Visible;
            Find<Button>("Restore").Visibility = i.Trashed ? Visibility.Visible : Visibility.Collapsed;
            Find<Button>("DeletePermanently").Visibility=i.Trashed?Visibility.Visible:Visibility.Collapsed;Find<Button>("DeletePermanently").Content=L.T("Apagar definitivamente…");
            Find<Button>("UseOriginal").Visibility=i.Kind=="file"&&!i.Trashed?Visibility.Visible:Visibility.Collapsed;Find<Button>("UseOriginal").Content=L.T("Usar ficheiro original…");
        }
        private void Mutate(Action<LibraryItem> change, string status) { var i = Selected; if (i == null) return; change(i); Refresh(i.Id); Status(status); }
        private void Status(string text) { Find<TextBlock>("Status").Text = L.T(text); }
        private void NewFolder() { string value = Ask(L.T("Nova pasta"), L.T("Nome da pasta"), L.T("Nova pasta")); if (value != null) { var i = store.CreateFolder(folder, value); Refresh(i.Id); } }
        private void Rename() { var i = Selected; if (i == null || i.Trashed) return; string value = Ask(L.T("Renomear"), L.T("Novo nome"), i.Name); if (value != null) { store.Rename(i.Id, value); Refresh(i.Id); } }
        private void Move()
        {
            var item = Selected; if (item == null) return; var all = store.Items;
            var dialog = Dialog(L.T("Mover para…"), 460, 420); var stack = new StackPanel { Margin = new Thickness(24) };
            stack.Children.Add(new TextBlock { Text = L.T("Escolhe a pasta de destino"), FontSize = 18, Margin = new Thickness(0,0,0,18) });
            var destinations = new List<KeyValuePair<string, string>> { new KeyValuePair<string,string>("", L.T("Biblioteca")) };
            foreach (var d in all.Where(x => x.Kind == "folder" && !x.Trashed && !x.Archived && x.Id != item.Id))
            { string p = d.ParentId; bool child = false; while (p != null) { if (p == item.Id) { child = true; break; } p = all.First(x => x.Id == p).ParentId; } if (!child) destinations.Add(new KeyValuePair<string,string>(d.Id, FolderPath(d.Id, all))); }
            var list = new ListBox { Height = 240, ItemsSource = destinations, DisplayMemberPath = "Value", SelectedIndex = 0 }; stack.Children.Add(list);
            var ok = new Button { Content = L.T("Mover"), Margin = new Thickness(0,16,0,0), IsDefault = true }; ok.Click += (s,e) => { var d = (KeyValuePair<string,string>)list.SelectedItem; try { store.Move(item.Id, d.Key.Length == 0 ? null : d.Key); dialog.DialogResult = true; } catch (Exception ex) { MessageBox.Show(dialog, L.Error(ex)); } }; stack.Children.Add(ok); dialog.Content = stack; if (dialog.ShowDialog() == true) Refresh();
        }
        private void ChooseImport()
        {
            int choice = 0; var dialog = Dialog(L.T("Adicionar à biblioteca"), 520, 340); dialog.ResizeMode = ResizeMode.NoResize;
            var panel = new StackPanel { Margin = new Thickness(24) }; panel.Children.Add(new TextBlock { Text = L.T("O que queres guardar?"), FontSize = 20, Margin = new Thickness(0,0,0,10) });
            panel.Children.Add(new TextBlock { Text = L.T("Os originais ficam no mesmo lugar."), Foreground = Brush("#858A9D"), Margin = new Thickness(0,0,0,20) });
            var copy=new CheckBox{Content=L.T("Criar uma cópia local (ocupa espaço adicional)"),IsChecked=false,Margin=new Thickness(0,0,0,16)};panel.Children.Add(copy);
            var files = new Button { Content = L.T("Selecionar ficheiros…"), Padding = new Thickness(12,8,12,8), Margin = new Thickness(0,0,0,8) }; files.Click += (s,e) => { choice = 1; dialog.Close(); }; panel.Children.Add(files);
            var folders = new Button { Content = L.T("Selecionar uma pasta completa…"), Padding = new Thickness(12,8,12,8) }; folders.Click += (s,e) => { choice = 2; dialog.Close(); }; panel.Children.Add(folders); dialog.Content = panel; dialog.ShowDialog();
            if (choice == 1) { var d = new OpenFileDialog { Multiselect = true, Title = L.T("Selecionar ficheiros…") }; if (d.ShowDialog(Window) == true) ConfirmImport(d.FileNames,null,copy.IsChecked==true); }
            else if (choice == 2) using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = L.T("Selecionar uma pasta completa…"), ShowNewFolderButton = false }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) ConfirmImport(new[] { d.SelectedPath },null,copy.IsChecked==true);
        }
        private async void ConfirmImport(string[] paths,string targetFolder=null,bool copy=false)
        {
            if (section != "files"&&targetFolder==null) { MessageBox.Show(Window, L.T("Abre Todos os ficheiros antes de importar.")); return; }
            string destination=targetFolder??folder;
            string summary = string.Join("\n", paths.Take(12).Select(x => "• " + Path.GetFileName(x)));
            if (paths.Length > 12) summary += "\n… +"+(paths.Length-12);
            if(!confirmAction(L.T("Confirmar importação"),L.T(copy?"Copiar para a biblioteca? Os originais e as subpastas serão preservados. Nada será enviado ao Telegram.":"Adicionar por referência, sem copiar os ficheiros? Os originais ficam no mesmo lugar. Nada será enviado ao Telegram.")+"\n\n"+summary+"\n\n"+L.F("Destino: {0}",destination==null?L.T("Biblioteca"):FolderPath(destination,store.Items))))return;
            SetBusy(true);
            try { int count = await Task.Run(() => copy?store.ImportPaths(paths,destination):store.ReferencePaths(paths,destination)); Refresh(); Status(L.T("Concluído.")+" "+count); if (store.CleanupWarning != null) MessageBox.Show(Window, L.T("Não foi possível aceder aos dados. Verifica o nome, o espaço livre e as permissões."),"Lume Drive"); }
            catch (Exception ex) { MessageBox.Show(Window, L.Error(ex), "Lume Drive", MessageBoxButton.OK, MessageBoxImage.Information); }
            finally { SetBusy(false); }
        }
        private async void UseOriginal()
        {
            var item=Selected;if(item==null||item.Kind!="file"||item.Trashed)return;var picker=new OpenFileDialog{FileName=item.Name,Title=L.T("Usar ficheiro original…")};if(picker.ShowDialog(Window)!=true)return;
            if(!confirmAction(L.T("Usar ficheiro original…"),L.T("Usar o original sem duplicar espaço? O conteúdo será verificado. Uma cópia local existente só será removida se for idêntica ao original escolhido.")))return;
            SetBusy(true);try{await Task.Run(()=>store.UseOriginal(item.Id,picker.FileName));Refresh(item.Id);Status(L.T(store.HasPendingDeletion?"A eliminação local ficou pendente. A limpeza será repetida ao reabrir a aplicação.":"Concluído."));}catch(Exception e){MessageBox.Show(Window,L.Error(e));}finally{SetBusy(false);}
        }
        private void SetBusy(bool value) { busy = value; ((Grid)Window.Content).IsEnabled = !value; Find<ProgressBar>("Progress").Visibility = value ? Visibility.Visible : Visibility.Collapsed; Find<ProgressBar>("Progress").IsIndeterminate = value; }
        private void Export()
        {
            var i = Selected; if (i == null || i.Kind != "file") return;
            var dialog = new SaveFileDialog { FileName = i.Name, Title = L.T("Exportar cópia…"), OverwritePrompt = true };
            if (dialog.ShowDialog(Window) == true) { if (File.Exists(dialog.FileName)) { MessageBox.Show(Window, L.T("Escolhe outro nome. Já existe um ficheiro com esse nome.")); return; } store.ExportFile(i.Id, dialog.FileName); Status(L.T("Concluído.")); }
        }
        private void OpenSelected()
        {
            var i = Selected; if (i == null || i.Trashed) return;
            if (i.Kind == "folder") { if (i.Archived) { MessageBox.Show(Window, L.T("Retira a pasta do arquivo antes de a abrir.")); return; } folder = i.Id; section = "files";Find<ComboBox>("Filter").SelectedIndex=0; Find<TextBox>("Search").Text = ""; Refresh(); return; }
            string ext = Path.GetExtension(i.Name).ToLowerInvariant();
            if (i.Size > 20 * 1024 * 1024) { MessageBox.Show(Window, L.T("Pré-visualização limitada a 20 MB. Exporta uma cópia.")); return; }
            string path = store.GetContentPath(i.Id); var dialog = Dialog("Lume Drive", 900, 680);dialog.Title=i.Name;
            if (new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif" }.Contains(ext))
            {
                var bitmap = new BitmapImage(); bitmap.BeginInit(); bitmap.CacheOption = BitmapCacheOption.OnLoad; bitmap.DecodePixelWidth = 1600; bitmap.UriSource = new Uri(path); bitmap.EndInit(); bitmap.Freeze(); dialog.Content = new Image { Source = bitmap, Stretch = Stretch.Uniform, Margin = new Thickness(24) };
            }
            else if (new[] { ".txt", ".md", ".csv", ".json", ".log", ".xml", ".css", ".js", ".ts", ".py", ".cs", ".html" }.Contains(ext))
            {
                const int maxChars = 200000; char[] buffer = new char[maxChars + 1]; int read;
                using (var reader = new StreamReader(path, Encoding.UTF8, true)) read = reader.ReadBlock(buffer, 0, buffer.Length);
                string text = new string(buffer, 0, Math.Min(read,maxChars)); if (read > maxChars) text += "\n\n…";
                dialog.Content = new TextBox { FlowDirection=FlowDirection.LeftToRight,Text = text, IsReadOnly = true, FontFamily = new FontFamily("Consolas"), TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(20) };
            }
            else { MessageBox.Show(Window, L.T("Formato sem pré-visualização. Exporta uma cópia.")); return; }
            dialog.ShowDialog();
        }
        private Window Dialog(string title, double width, double height) { return new Window { Owner = Window, Title = L.T(title),FlowDirection=L.Code=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight, Width = width, Height = height, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Brush("#F6F7FB"), FontFamily = new FontFamily("Segoe UI"), FontSize = 14, Foreground = Brush("#25283D") }; }
        private string Ask(string title, string label, string value)
        {
            var dialog = Dialog(title, 430, 210); dialog.ResizeMode = ResizeMode.NoResize;
            var stack = new StackPanel { Margin = new Thickness(24) }; stack.Children.Add(new TextBlock { Text = L.T(label), Margin = new Thickness(0,0,0,12) });
            var input = new TextBox { Text = value, Padding = new Thickness(8) }; stack.Children.Add(input);
            var ok = new Button { Content = L.T("Guardar"), Padding = new Thickness(14,8,14,8), Margin = new Thickness(0,18,0,0), IsDefault = true }; ok.Click += (s,e) => { if (!string.IsNullOrWhiteSpace(input.Text)) dialog.DialogResult = true; }; stack.Children.Add(ok); dialog.Content = stack; dialog.Loaded += (s,e) => { input.Focus(); input.SelectAll(); }; return dialog.ShowDialog() == true ? input.Text : null;
        }
        public static void CreateDemo(LibraryStore store)
        {
            if (store.Items.Count != 0) throw new InvalidOperationException("Os exemplos só podem ser criados numa biblioteca vazia.");
            string source = Path.Combine(Path.GetTempPath(), "lume-demo-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(source);
            try
            {
                foreach (string name in new[] { "Projetos", "Fotografias", "Documentos" }) Directory.CreateDirectory(Path.Combine(source,name));
                File.WriteAllText(Path.Combine(source,"Bem-vindo ao Lume.txt"), "Bem-vindo ao Lume Drive\r\n\r\nEsta é uma biblioteca local.\r\nCria pastas, importa cópias dos teus ficheiros, pesquisa e organiza.\r\nOs favoritos mantêm o essencial por perto. O lixo permite restaurar.\r\n\r\nA ligação ao Telegram está disponível no menu Telegram.\r\n", Encoding.UTF8);
                File.WriteAllText(Path.Combine(source,"Ideias para amanhã.md"), "# Ideias para amanhã\n\n- Fotografar a cidade\n- Organizar as notas\n- Começar um projeto novo\n", Encoding.UTF8);
                File.WriteAllText(Path.Combine(source,"Documentos","Lista de leitura.csv"), "Título,Estado\nO Livro do Desassossego,Por ler\nOs Maias,Lido\n", Encoding.UTF8);
                File.WriteAllText(Path.Combine(source,"Projetos","Notas do projeto.txt"), "Um espaço para começar.\r\nFicheiro de demonstração criado pelo Lume Drive.", Encoding.UTF8);
                var image = new DrawingVisual(); using (var dc = image.RenderOpen()) { dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(31,59,75),Color.FromRgb(176,204,187),90),null,new Rect(0,0,800,500)); dc.DrawEllipse(Brush("#E5D3A5"),null,new Point(570,135),58,58); var geo = Geometry.Parse("M0,440 L240,170 L420,350 L590,235 L800,430 L800,500 L0,500 Z"); dc.DrawGeometry(Brush("#315E62"),null,geo); dc.DrawGeometry(Brush("#66897F"),null,Geometry.Parse("M0,500 L300,310 L620,500 Z")); }
                var render = new RenderTargetBitmap(800,500,96,96,PixelFormats.Pbgra32); render.Render(image); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(render)); using(var stream = File.Create(Path.Combine(source,"Horizonte.png"))) encoder.Save(stream);
                store.ImportPaths(Directory.GetFileSystemEntries(source),null); store.ToggleFavorite(store.Items.First(x => x.Name == "Ideias para amanhã.md").Id);
            }
            finally { Directory.Delete(source,true); }
        }
        public void SmokeTest(string outputDirectory)
        {
            if(L.Code!="en")throw new Exception("New installation must default to English");
            L.Set("pt",false);var log = new List<string>(); Action<bool,string> check = (ok,name) => { if (!ok) throw new Exception("UI FAIL: " + name); log.Add("PASS " + name); };
            check(appearance.Mode=="dark"&&appearance.Dark,"nova instalação inicia no tema escuro");
            Find<TextBox>("Search").Text = "ideias"; check(Find<ListBox>("Files").Items.Count == 1,"pesquisa global");
            Find<ListBox>("Files").SelectedIndex = 0; check(Find<TextBlock>("DetailName").Text == "Ideias para amanhã.md","detalhes de seleção");
            Find<Button>("Favorite").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); check(!store.Items.First(x => x.Name == "Ideias para amanhã.md").Favorite,"botão favoritos");
            Find<Button>("Trash").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); check(store.Items.First(x => x.Name == "Ideias para amanhã.md").Trashed,"botão lixo");
            Find<Button>("NavTrash").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Find<ListBox>("Files").SelectedIndex = 0; Find<Button>("Restore").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); check(!store.Items.First(x => x.Name == "Ideias para amanhã.md").Trashed,"botão restaurar");
            Find<Button>("NavFiles").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Find<ComboBox>("Filter").SelectedIndex = 3; check(Find<ListBox>("Files").Items.Count == 1,"filtro imagens");
            Find<ComboBox>("Filter").SelectedIndex = 0; Find<Button>("ViewMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); check(listMode,"vista lista"); Find<Button>("ViewMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var files = Find<ListBox>("Files"); files.SelectedItem = files.Items.Cast<ItemView>().First(x => x.Name == "Projetos"); Find<Button>("Preview").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); check(files.Items.Count == 1 && Find<TextBlock>("PageTitle").Text == "Projetos","navegação pasta"); Find<Button>("GoUp").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); check(folder == null,"regressar à raiz");
            files.SelectedItem = files.Items.Cast<ItemView>().First(x => x.Name == "Bem-vindo ao Lume.txt"); Find<Button>("Archive").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Find<Button>("NavArchive").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); check(files.Items.Count == 1,"arquivo"); files.SelectedIndex = 0; Find<Button>("Archive").RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Find<Button>("NavFiles").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            files.SelectedItem = files.Items.Cast<ItemView>().First(x => x.Name == "Horizonte.png");
            Directory.CreateDirectory(outputDirectory);
            var telegram=new TelegramWindow(Window,store,null){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000};
            telegram.Show();telegram.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));telegram.CaptureOffline(Path.Combine(outputDirectory,"telegram-connect-preview.png"));check(telegram.IsVisible,"janela Telegram abre sem credenciais nem ligação");
            var controls=new List<DependencyObject>();Action<DependencyObject> visit=null;visit=node=>{controls.Add(node);for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)visit(VisualTreeHelper.GetChild(node,i));};visit(telegram);
            check(controls.OfType<TextBox>().Any(x=>x.Name=="PhoneNumber")&&controls.OfType<TextBox>().Any(x=>x.Name=="AccountAlias"),"início de sessão apresenta telefone e nome opcional da conta");
            check(controls.OfType<Button>().Single(x=>x.Name=="ContinueWithPhone").IsEnabled==new TelegramApplicationStore(AppDomain.CurrentDomain.BaseDirectory).Exists,"botão de telefone segue a identificação disponível na aplicação sem configurar a conta");
            check(!controls.OfType<TextBlock>().Any(x=>x.Text.Contains("API ID")||x.Text.Contains("API hash")),"formulário não pede credenciais de API");telegram.Close();
            check(controls.OfType<Button>().Any(x=>x.Name=="RecoverPreviousAccounts"),"recuperação de contas da versão anterior disponível");
            Find<Button>("MoreProducts").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check(File.ReadAllText(Path.Combine(outputDirectory,"product-link.txt"))==ProductWebsite.AbsoluteUri,"ligação abre o endereço exato através do serviço de browser substituído no teste");
            foreach(var language in L.Languages)
            {
                Find<ComboBox>("LanguageSelector").SelectedItem=language;Window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
                check(L.Code==language.Code&&Find<Button>("NavFiles").Content.ToString().Contains(L.T("Todos os ficheiros")),"navegação traduzida "+language.Code);
                check(Find<TextBlock>("AuthorCredit").Text==L.T("Criado por Antonio Fradique"),"crédito traduzido "+language.Code);
                check(Window.FlowDirection==(language.Code=="ar"?FlowDirection.RightToLeft:FlowDirection.LeftToRight),"direção de leitura "+language.Code);
                check(files.Items.Cast<ItemView>().Any(x=>x.Name=="Ideias para amanhã.md"),"nomes do utilizador preservados "+language.Code);
                Capture(Path.Combine(outputDirectory,"main-"+language.Code+".png"));
                Window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{var backup=Window.OwnedWindows.OfType<BackupWindow>().Single();backup.ShowInTaskbar=false;backup.Left=-5000;backup.Top=-5000;controls.Clear();visit(backup);check(controls.OfType<Button>().Any(x=>x.Name=="CreateLocalBackup"&&x.Content.ToString()==L.T("Criar backup local…"))&&controls.OfType<Button>().Any(x=>x.Name=="RestoreLocalBackup"),"backup manual traduzido "+language.Code);CaptureWindow(backup,Path.Combine(outputDirectory,"backup-"+language.Code+".png"));backup.Close();}));
                Find<Button>("NavBackup").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var localized=new TelegramWindow(Window,store,null){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000};localized.Show();localized.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));localized.CaptureOffline(Path.Combine(outputDirectory,"telegram-"+language.Code+".png"));localized.Close();
            }
            Find<ComboBox>("LanguageSelector").SelectedItem=L.Languages[0];
            var synthetic=new TelegramAccounts(store.RootPath);foreach(string id in new[]{"111","222"}){synthetic.SaveAccount(new SessionSecrets{ApiId=123,ApiHash=new string('a',32),Session="OFFLINE_SYNTHETIC_NEVER_VALID",UserId=id,DisplayName="Demonstração"},id=="111"?"Pessoal":"Trabalho");synthetic.SetStorage(id,new StorageChannel{Id=id=="111"?"777":"999",AccessHash="888",Title=id=="111"?"Arquivo pessoal":"Arquivo de trabalho"});}
            var multi=new TelegramWindow(Window,store,null){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000};multi.Show();multi.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));controls.Clear();visit(multi);var picker=controls.OfType<ComboBox>().Single(x=>x.Name=="AccountPicker");check(picker.Items.Count==2,"duas contas artificiais disponíveis");picker.SelectedIndex=0;check(new TelegramAccounts(store.RootPath).SelectedId=="111","seleção de conta persistida por evento WPF");
            check(controls.OfType<Button>().Any(x=>x.Content.ToString()==L.T("Visualizar / reproduzir…"))&&controls.OfType<Button>().Any(x=>x.Content.ToString()==L.T("Partilhar no Telegram…"))&&controls.OfType<Button>().Any(x=>x.Content.ToString()==L.T("Copiar ligação")),"visualização temporária e partilha disponíveis");
            check(controls.OfType<Button>().Any(x=>x.Content.ToString()==L.T("Preparar canal Lume Drive"))&&controls.OfType<Button>().Any(x=>x.Content.ToString()==L.T("Usar canal selecionado")),"recuperação do canal e escolha manual disponíveis");
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
            var helper=(TelegramBridge)typeof(TelegramWindow).GetField("bridge",flags).GetValue(multi);check(!helper.IsRunning,"selecionar conta não inicia ligação");
            // Render the connected layout using synthetic presentation state only; no authentication call.
            ((StackPanel)typeof(TelegramWindow).GetField("auth",flags).GetValue(multi)).Visibility=Visibility.Collapsed;((StackPanel)typeof(TelegramWindow).GetField("connected",flags).GetValue(multi)).Visibility=Visibility.Visible;typeof(TelegramWindow).GetField("activeStorage",flags).SetValue(multi,synthetic.Get("111").Storage);typeof(TelegramWindow).GetMethod("ShowStorage",flags).Invoke(multi,null);((TextBlock)typeof(TelegramWindow).GetField("account",flags).GetValue(multi)).Text="DEMONSTRAÇÃO OFFLINE · Pessoal · 111";var remoteList=(ListBox)typeof(TelegramWindow).GetField("remoteFiles",flags).GetValue(multi);remoteList.ItemsSource=new[]{new RemoteFile{Name="Demonstração.mp3",Size=100,Sha256=new string('a',64),ChannelId="777",MessageId=1,UploadId=new string('b',32)}};remoteList.SelectedIndex=0;multi.UpdateLayout();controls.Clear();visit(multi);var fixedActions=controls.OfType<StackPanel>().Single(x=>x.Name=="RemoteActions");check(fixedActions.IsVisible&&fixedActions.IsEnabled&&fixedActions.TranslatePoint(new Point(0,fixedActions.ActualHeight),multi).Y<=multi.ActualHeight,"ações remotas visíveis no rodapé independentemente do scroll");multi.CaptureOffline(Path.Combine(outputDirectory,"private-channel-offline-preview.png"));multi.Close();
            var progressWindow=new TelegramWindow(Window,store,null){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000};progressWindow.Show();
            ((StackPanel)typeof(TelegramWindow).GetField("auth",flags).GetValue(progressWindow)).Visibility=Visibility.Collapsed;((StackPanel)typeof(TelegramWindow).GetField("connected",flags).GetValue(progressWindow)).Visibility=Visibility.Visible;
            var showProgress=typeof(TelegramWindow).GetMethod("ShowUploadProgress",flags);var progressFile=new LibraryItem{Name="Demonstração.mp4",Size=1000};
            Action<string,long,long,long> show=(phase,sent,done,total)=>showProgress.Invoke(progressWindow,new object[]{progressFile,1,3,done,total,UploadProgress.Parse(new Dictionary<string,object>{{"phase",phase},{"sentBytes",sent},{"totalBytes",progressFile.Size}},progressFile.Size)});
            var fileBar=(ProgressBar)typeof(TelegramWindow).GetField("uploadFileProgress",flags).GetValue(progressWindow);var totalBar=(ProgressBar)typeof(TelegramWindow).GetField("uploadTotalProgress",flags).GetValue(progressWindow);
            show("preparing",0,0,2000);check(fileBar.IsIndeterminate&&totalBar.Value==0,"preparação não inventa percentagens de envio");
            show("uploading",420,200,2000);progressWindow.UpdateLayout();check(fileBar.Value==42&&totalBar.Value==31,"barras mostram progresso do ficheiro e total ponderado por bytes");check(totalBar.IsVisible&&totalBar.TranslatePoint(new Point(0,totalBar.ActualHeight),progressWindow).Y<=progressWindow.ActualHeight,"barras de progresso ficam visíveis no rodapé");progressWindow.CaptureOffline(Path.Combine(outputDirectory,"upload-progress.png"));
            show("confirming",1000,1000,2000);check(fileBar.Value==100&&totalBar.Value==99,"total aguarda confirmação do recibo antes de 100 por cento");
            progressFile.Size=0;show("uploading",0,0,0);check(!double.IsNaN(fileBar.Value)&&!double.IsNaN(totalBar.Value),"ficheiros vazios não causam divisão por zero");progressWindow.Close();
            foreach(var language in L.Languages)
            {
                L.Set(language.Code);appearance.Select("light");
                foreach(string page in new[]{"accounts","backup","appearance","storage","about"})
                {
                    var settings=new SettingsWindow(Window,store,accountRoot,appearance,openBrowser,page){ShowInTaskbar=false,ShowActivated=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-5000,Top=-5000};settings.Show();settings.UpdateLayout();controls.Clear();visit(settings);
                    check(settings.IsVisible&&controls.OfType<Button>().Any(x=>x.Name=="Settings_"+page),"definições traduzidas "+page+" "+language.Code);CaptureWindow(settings,Path.Combine(outputDirectory,"settings-"+page+"-"+language.Code+".png"));
                    if(page=="appearance"&&language.Code=="en")
                    {
                        controls.OfType<Button>().Single(x=>x.Name=="Theme_dark").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check(appearance.Dark&&File.ReadAllText(Path.Combine(accountRoot,"appearance.txt"))=="dark","tema escuro aplicado e preferência guardada");settings.UpdateLayout();CaptureWindow(settings,Path.Combine(outputDirectory,"settings-appearance-dark-en.png"));Capture(Path.Combine(outputDirectory,"main-dark-en.png"));
                        controls.Clear();visit(settings);controls.OfType<Button>().Single(x=>x.Name=="Theme_system").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check(appearance.Mode=="system","tema do sistema selecionável");appearance.Select("light");
                    }
                    if(page=="about"&&language.Code=="en"){controls.Clear();visit(settings);controls.OfType<Button>().Single(x=>x.Name=="AboutProducts").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));check(File.ReadAllText(Path.Combine(outputDirectory,"product-link.txt"))==ProductWebsite.AbsoluteUri,"ligação de produtos na página sobre");}
                    settings.Close();
                }
            }
            L.Set("en");appearance.Select("light");Window.Width=1120;Window.Height=720;Refresh();Find<ListBox>("Files").SelectedIndex=0;Window.UpdateLayout();check(Find<Border>("DetailsPane").IsVisible&&Find<ColumnDefinition>("DetailsColumn").Width.Value==256,"detalhes abrem com seleção na janela compacta");Capture(Path.Combine(outputDirectory,"compact-selected-en.png"));Find<ListBox>("Files").UnselectAll();check(Find<ColumnDefinition>("DetailsColumn").Width.Value==0,"área central expande ao retirar seleção");Window.Width=1440;Window.Height=900;Window.UpdateLayout();
            using(var savedTheme=new Appearance(Window,accountRoot))check(savedTheme.Mode=="light"&&!savedTheme.Dark,"escolha de tema existente continua preservada");
            Find<Button>("NewMenu").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));var newMenu=Find<Button>("NewMenu").ContextMenu;var addAccountItem=newMenu.Items.OfType<MenuItem>().Single(x=>(string)x.Tag=="AddTelegramAccount");check((string)addAccountItem.Header==L.T("Adicionar conta Telegram")&&addAccountItem.IsEnabled,"menu Novo inclui adicionar conta Telegram");newMenu.IsOpen=false;
            int savedAccounts=new TelegramAccounts(accountRoot,true).List().Count;
            Window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{var dialog=Window.OwnedWindows.OfType<TelegramWindow>().Single();var phoneInput=(TextBox)typeof(TelegramWindow).GetField("phone",flags).GetValue(dialog);var login=(StackPanel)typeof(TelegramWindow).GetField("auth",flags).GetValue(dialog);var b=(TelegramBridge)typeof(TelegramWindow).GetField("bridge",flags).GetValue(dialog);check(login.IsVisible&&phoneInput.Text=="","atalho abre formulário para uma nova conta");check(!b.IsRunning&&new TelegramAccounts(accountRoot,true).List().Count==savedAccounts,"atalho preserva contas e não liga automaticamente");dialog.CaptureOffline(Path.Combine(outputDirectory,"new-telegram-account.png"));dialog.Close();}));
            addAccountItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            File.WriteAllLines(Path.Combine(outputDirectory,"ui-smoke.txt"),log,Encoding.UTF8);
            Capture(Path.Combine(outputDirectory,"lume-drive-preview.png"));
        }
        private void Capture(string path){CaptureWindow(Window,path);}
        private static void CaptureWindow(Window Window,string path)
        {
            Window.UpdateLayout(); var content = (FrameworkElement)Window.Content; var bitmap = new RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32); var visual=new DrawingVisual();using(var drawing=visual.RenderOpen()){if(Window.FlowDirection==FlowDirection.RightToLeft)drawing.PushTransform(new ScaleTransform(-1,1,content.ActualWidth/2,0));drawing.DrawRectangle(new VisualBrush(content),null,new Rect(0,0,content.ActualWidth,content.ActualHeight));}bitmap.Render(visual); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); using(var stream = File.Create(path)) encoder.Save(stream);
        }
    }
    public static class App
    {
        [STAThread] public static int Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-GB"); CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-GB");
            bool smoke = args.Length == 2 && args[0] == "--smoke";
            string root = smoke ? Path.Combine(Path.GetTempPath(),"lume-ui-" + Guid.NewGuid().ToString("N")) : Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"data");
            try
            {
                using(var store = new LibraryStore(root))
                using(var profile = smoke?null:new PersistentProfile(PersistentProfile.DefaultRoot))
                {
                    L.Initialize(root);if(profile!=null)profile.ImportLocalIfNew(root);var app = new Application(); if (smoke) MainController.CreateDemo(store); var controller = new MainController(store,smoke?(Action<Uri>)(uri=>File.WriteAllText(Path.Combine(Path.GetFullPath(args[1]),"product-link.txt"),uri.AbsoluteUri)):null,profile==null?root:profile.Root);
                    if (smoke) { controller.Window.ShowInTaskbar = false; controller.Window.ShowActivated = false; controller.Window.WindowStartupLocation = WindowStartupLocation.Manual; controller.Window.Left = -5000; controller.Window.Top = -5000; controller.Window.Show(); controller.Window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(() => {})); controller.SmokeTest(Path.GetFullPath(args[1])); controller.Window.Close(); }
                    else app.Run(controller.Window);
                }
                return 0;
            }
            catch(Exception ex) { if(smoke) { File.WriteAllText(Path.Combine(Path.GetFullPath(args[1]),"ui-error.txt"),ex.ToString()); } else MessageBox.Show("Não foi possível abrir a biblioteca. Os dados existentes foram preservados.\n\n" + L.Error(ex),"Lume Drive",MessageBoxButton.OK,MessageBoxImage.Error); return 1; }
            finally { if(smoke && Directory.Exists(root)) Directory.Delete(root,true); }
        }
    }
}
