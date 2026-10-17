using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace LumeDrive
{
    public sealed class SettingsWindow : Window
    {
        private readonly LibraryStore store;
        private readonly string accountRoot;
        private readonly Appearance appearance;
        private readonly Action<Uri> browser;
        private readonly StackPanel content=new StackPanel();
        private readonly StackPanel navigation=new StackPanel();
        private string page;
        public SettingsWindow(Window owner,LibraryStore library,string profile,Appearance theme,Action<Uri> openBrowser,string initial="accounts")
        {
            store=library;accountRoot=profile;appearance=theme;browser=openBrowser;Owner=owner;Resources.MergedDictionaries.Add(owner.Resources);Title=L.T("Definições");Width=1180;Height=800;MinWidth=980;MinHeight=650;FontFamily=new FontFamily("Segoe UI");FontSize=14;WindowStartupLocation=WindowStartupLocation.CenterOwner;LocalizedUI.Direction(this);Appearance.StyleWindow(this);
            var grid=new Grid{Margin=new Thickness(14,18,18,18)};grid.SetResourceReference(Grid.BackgroundProperty,"AppBackground");grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(240)});grid.ColumnDefinitions.Add(new ColumnDefinition());grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(60)});grid.RowDefinitions.Add(new RowDefinition());Content=grid;
            var back=ActionButton("←  "+L.T("Definições"),()=>Close(),"SettingsBack");back.FontSize=21;back.FontWeight=FontWeights.SemiBold;back.BorderThickness=new Thickness(0);back.Background=Brushes.Transparent;grid.Children.Add(back);
            Grid.SetRow(navigation,1);navigation.Margin=new Thickness(0,10,14,0);grid.Children.Add(navigation);
            foreach(var entry in new[]{new[]{"accounts","Contas Telegram","\uE8EA"},new[]{"backup","Backup local","\uE83D"},new[]{"appearance","Aparência","\uE790"},new[]{"storage","Armazenamento","\uE7F1"},new[]{"about","Sobre","\uE946"}})
            {
                string key=entry[0];var button=ActionButton(L.T(entry[1]),()=>ShowPage(key),"Settings_"+key);button.Tag=key;button.Style=(Style)FindResource("NavButton");var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(new TextBlock{Text=entry[2],FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=19,Width=32,VerticalAlignment=VerticalAlignment.Center});row.Children.Add(new TextBlock{Text=L.T(entry[1]),VerticalAlignment=VerticalAlignment.Center});button.Content=row;navigation.Children.Add(button);
            }
            var canvas=Surface(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},26);canvas.Padding=new Thickness(30);Grid.SetColumn(canvas,1);Grid.SetRow(canvas,1);grid.Children.Add(canvas);ShowPage(initial);
        }
        private static Border Surface(UIElement child,double radius=20)
        {var b=new Border{CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(1),Child=child,Padding=new Thickness(24),Margin=new Thickness(0,0,0,18)};b.SetResourceReference(Border.BackgroundProperty,"Surface");b.SetResourceReference(Border.BorderBrushProperty,"BorderBrush");return b;}
        private TextBlock Text(string value,double size=14,bool muted=false)
        {var t=new TextBlock{Text=value,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};if(muted)t.SetResourceReference(TextBlock.ForegroundProperty,"Muted");return t;}
        private Button ActionButton(string label,Action action,string name=null)
        {var b=new Button{Content=label,Name=name??"",Margin=new Thickness(0,4,10,4),HorizontalContentAlignment=HorizontalAlignment.Left};b.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(this,L.Error(ex),"Lume Drive");}};return b;}
        private StackPanel Card(string heading)
        {var p=new StackPanel();var title=Text(heading,17);title.FontWeight=FontWeights.SemiBold;p.Children.Add(title);content.Children.Add(Surface(p));return p;}
        private void Heading(string title,string description)
        {var t=Text(L.T(title),25);t.FontWeight=FontWeights.SemiBold;content.Children.Add(t);var d=Text(L.T(description),14,true);d.Margin=new Thickness(0,0,0,26);content.Children.Add(d);}
        private void ManageAccounts(){new TelegramWindow(this,store,null,accountRoot).ShowDialog();ShowPage("accounts");}
        private void ShowPage(string selected)
        {
            page=selected;content.Children.Clear();foreach(var button in navigation.Children.OfType<Button>())button.SetResourceReference(Button.BackgroundProperty,(string)button.Tag==page?"SelectionBrush":"AppBackground");
            if(page=="accounts")
            {
                Heading("Contas Telegram","Armazenamento num canal privado dedicado");content.Children.Add(ActionButton(L.T("Gerir contas e canais…"),ManageAccounts,"ManageAccounts"));var accounts=new TelegramAccounts(accountRoot,true);var all=accounts.List();
                if(all.Count==0)Card(L.T("Contas Telegram")).Children.Add(Text(L.T("Desligado · Nenhuma ligação automática."),14,true));
                foreach(var a in all)
                {
                    var c=Card(a.Alias);c.Children.Add(Text(L.T("Conta guardada neste computador"),14,true));
                    c.Children.Add(Text(L.T("Canal privado desta conta"),15));c.Children.Add(Text(a.Storage==null?L.T("Nenhum canal selecionado."):a.Storage.Title,17));
                    if(a.Storage!=null)c.Children.Add(Text("ID · "+a.Storage.Id,12,true));
                }
            }
            else if(page=="backup")
            {
                Heading("Backup local","Cria uma cópia quando quiseres e escolhe onde guardar. Não há backups automáticos.");var card=Card(L.T("Backup manual"));card.Children.Add(Text(L.T("Inclui os ficheiros da biblioteca local, as pastas, os favoritos, o arquivo e o lixo. Não inclui sessões Telegram nem ficheiros que existam apenas no canal. O ZIP não é encriptado."),14,true));card.Children.Add(ActionButton(L.T("Criar ou restaurar backup…"),()=>new BackupWindow(this,store).ShowDialog(),"ManageBackup"));
            }
            else if(page=="appearance")
            {
                Heading("Aparência","Escolhe o tema da aplicação.");var card=Card(L.T("Tema"));var choices=new UniformGrid{Columns=3};
                foreach(var entry in new[]{new[]{"light","Claro"},new[]{"dark","Escuro"},new[]{"system","Sistema"}})
                {
                    string mode=entry[0];var b=ActionButton(L.T(entry[1]),()=>{appearance.Select(mode);ShowPage("appearance");},"Theme_"+mode);b.Padding=new Thickness(18);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.SetResourceReference(Button.BackgroundProperty,appearance.Mode==mode?"SelectionBrush":"SoftSurface");
                    var panel=new StackPanel();var mock=new Grid{Height=75,Margin=new Thickness(0,0,0,16)};mock.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(30)});mock.ColumnDefinitions.Add(new ColumnDefinition());var bg=new Border{Background=mode=="dark"?Brushes.Black:Brushes.White,CornerRadius=new CornerRadius(8)};Grid.SetColumnSpan(bg,2);mock.Children.Add(bg);mock.Children.Add(new Border{Background=mode=="dark"?Brushes.DimGray:Brushes.LightSteelBlue,Margin=new Thickness(5),CornerRadius=new CornerRadius(4)});var area=new Border{Margin=new Thickness(3,20,8,10),CornerRadius=new CornerRadius(5),Background=mode=="light"?Brushes.AliceBlue:Brushes.Gray};Grid.SetColumn(area,1);mock.Children.Add(area);panel.Children.Add(mock);panel.Children.Add(new TextBlock{Text=L.T(entry[1])+(appearance.Mode==mode?"  ✓":""),TextWrapping=TextWrapping.Wrap});b.Content=panel;choices.Children.Add(b);
                }
                card.Children.Add(choices);
            }
            else if(page=="storage")
            {
                Heading("Armazenamento","Biblioteca local");var all=store.Items;var files=all.Where(x=>x.Kind=="file").ToList();var card=Card(L.T("Cópias na biblioteca"));card.Children.Add(Text(ItemView.FormatBytes(files.Where(x=>x.SourcePath==null).Sum(x=>x.Size)),32));card.Children.Add(Text(L.F("Referências: {0}",files.Count(x=>x.SourcePath!=null)),16));card.Children.Add(Text(L.T("A biblioteca usa referências por predefinição. Usa Telegram para enviar os ficheiros que escolheres."),14,true));
                var stats=Card(L.T("Biblioteca"));stats.Children.Add(Text(L.F("Ficheiros: {0}",files.Count(x=>!x.Trashed))));stats.Children.Add(Text(L.F("Pastas: {0}",all.Count(x=>x.Kind=="folder"&&!x.Trashed))));stats.Children.Add(Text(L.T("Lixo")+": "+all.Count(x=>x.Trashed)));stats.Children.Add(ActionButton(L.T("Atualizar contagem"),()=>ShowPage("storage"),"RecalculateStorage"));
            }
            else
            {
                Heading("Sobre","Lume Drive");var card=Card("Lume Drive · 0.7.2");card.Children.Add(Text(L.T("Armazenamento num canal privado dedicado"),14,true));card.Children.Add(Text(L.T("Criado por Antonio Fradique"),17));card.Children.Add(ActionButton(L.T("Mais Produtos em")+" AntonioFradique.net",()=>browser(MainController.ProductWebsite),"AboutProducts"));
                var info=Card(L.T("Biblioteca local"));info.Children.Add(Text(L.T("A biblioteca usa referências por predefinição. Usa Telegram para enviar os ficheiros que escolheres."),14,true));
            }
        }
    }
}
