using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace LumeDrive
{
    public sealed class BackupWindow : Window
    {
        private readonly LibraryStore store;
        private readonly Button create,restore;
        private readonly TextBlock status;
        private bool busy;
        public BackupWindow(Window owner,LibraryStore library)
        {
            store=library;Owner=owner;Resources.MergedDictionaries.Add(owner.Resources);Title=L.T("Backup local");Width=650;Height=440;MinWidth=480;MinHeight=380;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=new SolidColorBrush(Color.FromRgb(246,247,251));
            Foreground=new SolidColorBrush(Color.FromRgb(37,40,61));FontFamily=new FontFamily("Segoe UI");FontSize=14;LocalizedUI.Direction(this);
            Appearance.StyleWindow(this);Width=760;Height=540;
            var panel=new StackPanel{Margin=new Thickness(28)};
            panel.Children.Add(new TextBlock{Text=L.T("Backup local"),FontSize=26,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,16)});
            panel.Children.Add(new TextBlock{Text=L.T("Cria uma cópia quando quiseres e escolhe onde guardar. Não há backups automáticos."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)});
            panel.Children.Add(new TextBlock{Text=L.T("Inclui os ficheiros da biblioteca local, as pastas, os favoritos, o arquivo e o lixo. Não inclui sessões Telegram nem ficheiros que existam apenas no canal. O ZIP não é encriptado."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,20)});
            create=new Button{Name="CreateLocalBackup",Content=L.T("Criar backup local…"),Padding=new Thickness(12,10,12,10),Margin=new Thickness(0,0,0,12)};
            restore=new Button{Name="RestoreLocalBackup",Content=L.T("Restaurar backup local…"),Padding=new Thickness(12,10,12,10)};
            create.Click+=async(s,e)=>await Create();restore.Click+=async(s,e)=>await Restore();panel.Children.Add(create);panel.Children.Add(restore);
            status=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,16,0,0)};panel.Children.Add(status);
            Content=new ScrollViewer{Background=Background,Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};Closing+=(s,e)=>{if(busy){e.Cancel=true;status.Text=L.T("Aguarda que a cópia termine antes de fechar.");}};
        }
        private async Task Run(Action action,string success)
        {
            busy=true;create.IsEnabled=restore.IsEnabled=false;status.Text=L.T("A copiar…");
            try{await Task.Run(action);status.Text=success;if(store.CleanupWarning!=null)status.Text+="\n"+L.T("A cópia terminou, mas ficaram ficheiros temporários por limpar.");}
            catch(Exception ex){status.Text=L.Error(ex);}
            finally{busy=false;create.IsEnabled=restore.IsEnabled=true;}
        }
        private async Task Create()
        {
            if(busy)return;
            var picker=new SaveFileDialog{Title=L.T("Criar backup local…"),Filter="Lume Drive Backup (*.lumebackup.zip)|*.lumebackup.zip",DefaultExt=".lumebackup.zip",AddExtension=true,FileName="LumeDrive-"+DateTime.Now.ToString("yyyy-MM-dd-HHmmss")+".lumebackup.zip",OverwritePrompt=true};
            if(picker.ShowDialog(this)!=true)return;
            await Run(()=>LocalBackup.Create(store,picker.FileName),L.T("Backup criado.")+"\n"+picker.FileName);
        }
        private async Task Restore()
        {
            if(busy)return;
            var picker=new OpenFileDialog{Title=L.T("Restaurar backup local…"),Filter="Lume Drive Backup (*.lumebackup.zip;*.zip)|*.lumebackup.zip;*.zip",CheckFileExists=true};
            if(picker.ShowDialog(this)!=true)return;
            if(MessageBox.Show(this,L.T("Restaurar numa nova pasta? Os ficheiros atuais e as contas Telegram serão preservados."),Title,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            string folder=L.T("Backup restaurado")+" "+DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss")+" "+Guid.NewGuid().ToString("N").Substring(0,6);
            await Run(()=>LocalBackup.Restore(store,picker.FileName,folder),L.T("Backup restaurado")+"\n"+folder);
        }
    }
}
