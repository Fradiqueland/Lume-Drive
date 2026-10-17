using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LumeDrive
{
    public sealed class TelegramWindow : Window
    {
        private readonly LibraryStore store;
        private TelegramAccounts accounts;
        private readonly string accountRoot;
        private readonly ComboBox accountPicker=new ComboBox {Name="AccountPicker",MinWidth=320,FlowDirection=FlowDirection.LeftToRight};
        private readonly TextBox accountAlias=new TextBox {Name="AccountAlias"};
        private bool updatingAccounts;
        private readonly ComboBox channelPicker=new ComboBox{MinWidth=350,FlowDirection=FlowDirection.LeftToRight};
        private readonly TextBlock storageLabel=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,10,0,8)};
        private StorageChannel activeStorage;
        private readonly TelegramApplicationStore application;
        private readonly TransferJournal journal;
        private readonly DownloadJournal downloads;
        private readonly TelegramBridge bridge;
        private readonly StackPanel uploadProgressPanel=new StackPanel{Name="UploadProgressPanel",Visibility=Visibility.Collapsed,Margin=new Thickness(0,8,0,4)};
        private readonly TextBlock uploadFileName=new TextBlock{FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis};
        private readonly TextBlock uploadProgressState=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,5)};
        private readonly ProgressBar uploadFileProgress=new ProgressBar{Name="UploadFileProgress",Minimum=0,Maximum=100,Height=7,Foreground=new SolidColorBrush(Color.FromRgb(112,97,232))};
        private readonly TextBlock uploadTotalLabel=new TextBlock{Margin=new Thickness(0,6,0,4),FontSize=12};
        private readonly ProgressBar uploadTotalProgress=new ProgressBar{Name="UploadTotalProgress",Minimum=0,Maximum=100,Height=5,Foreground=new SolidColorBrush(Color.FromRgb(112,97,232))};
        private readonly StackPanel work = new StackPanel();
        private readonly TextBlock status = new TextBlock { TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0) };
        private readonly TextBlock account = new TextBlock { Text=L.T("Desligado · Nenhuma ligação automática."),TextWrapping=TextWrapping.Wrap };
        private readonly TextBox phone = new TextBox {Name="PhoneNumber"};
        private readonly PasswordBox code = new PasswordBox(), password = new PasswordBox();
        private readonly CheckBox remember = new CheckBox { Content=L.T("Guardar sessão protegida neste Windows"),IsChecked=true,Margin=new Thickness(0,12,0,8) };
        private readonly StackPanel auth = new StackPanel(), codePanel = new StackPanel(), passwordPanel = new StackPanel(), connected = new StackPanel();
        private readonly ListBox localFiles = new ListBox { DisplayMemberPath="Name",SelectionMode=SelectionMode.Extended,Height=160,MinWidth=350,Margin=new Thickness(0,0,0,10) };
        private readonly ListBox remoteFiles = new ListBox { Height=210,Margin=new Thickness(0,12,0,10) };
        private readonly TextBlock coverage = new TextBlock { TextWrapping=TextWrapping.Wrap,FontSize=11,Foreground=Brushes.Gray };
        private readonly Button reconnect, more, download, cancel;
        private readonly List<RemoteFile> remote = new List<RemoteFile>();
        private readonly ListBox pendingFiles = new ListBox {Height=90,DisplayMemberPath="Name"};
        private readonly StackPanel pendingPanel = new StackPanel();
        private bool busy, authorized, closed;
        private string userId;
        private int currentApiId;
        private string currentApiHash;
        private int nextOffset, examinedPages;
        public TelegramWindow(Window owner,LibraryStore store,string selectedId,string accountRoot=null,IEnumerable<string> selectedIds=null,bool addAccount=false)
        {
            this.store=store;this.accountRoot=accountRoot??store.RootPath;accounts=new TelegramAccounts(this.accountRoot); journal=new TransferJournal(store.RootPath);downloads=new DownloadJournal(store.RootPath); bridge=new TelegramBridge(store.RootPath);
            application=new TelegramApplicationStore(AppDomain.CurrentDomain.BaseDirectory);
            Owner=owner;LocalizedUI.Direction(this);phone.FlowDirection=FlowDirection.LeftToRight;code.FlowDirection=FlowDirection.LeftToRight;password.FlowDirection=FlowDirection.LeftToRight;Title="Lume Drive · Telegram";Width=820;Height=850;MinWidth=700;MinHeight=650;WindowStartupLocation=WindowStartupLocation.CenterOwner;
            Background=new SolidColorBrush(Color.FromRgb(246,247,251));Foreground=new SolidColorBrush(Color.FromRgb(37,40,61));FontFamily=new FontFamily("Segoe UI");FontSize=14;
            Resources.MergedDictionaries.Add(owner.Resources);
            Appearance.StyleWindow(this);uploadFileProgress.SetResourceReference(ProgressBar.ForegroundProperty,"Accent");uploadTotalProgress.SetResourceReference(ProgressBar.ForegroundProperty,"Accent");
            var shell=new DockPanel { Margin=new Thickness(28),Background=Background }; Content=shell;
            var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);shell.Children.Add(footer);
            uploadProgressPanel.Children.Add(uploadFileName);uploadProgressPanel.Children.Add(uploadProgressState);uploadProgressPanel.Children.Add(uploadFileProgress);uploadProgressPanel.Children.Add(uploadTotalLabel);uploadProgressPanel.Children.Add(uploadTotalProgress);footer.Children.Add(uploadProgressPanel);
            cancel=Button(L.T("Interromper operação"),()=> { bridge.Cancel();ResetConnection();Status(L.T("Operação interrompida. Os ficheiros no Telegram foram preservados.")); });cancel.Visibility=Visibility.Collapsed;footer.Children.Add(cancel);footer.Children.Add(status);
            var scroll=new ScrollViewer {VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};scroll.Content=work;shell.Children.Add(scroll);
            work.Children.Add(new TextBlock { Text=L.T("O teu espaço no Telegram"),FontSize=26,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8) });
            work.Children.Add(new TextBlock {Text=L.T("Armazenamento num canal privado dedicado"),Foreground=Brushes.Gray,Margin=new Thickness(0,0,0,18)});
            var accountCard=new Border {CornerRadius=new CornerRadius(18),Padding=new Thickness(18),Child=account,Margin=new Thickness(0,0,0,18)};accountCard.SetResourceReference(Border.BackgroundProperty,"Surface");work.Children.Add(accountCard);
            var accountTools=new StackPanel();accountTools.Children.Add(new TextBlock {Text=L.T("Contas Telegram"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,4,0,8)});accountTools.Children.Add(accountPicker);
            var accountButtons=new WrapPanel();accountButtons.Children.Add(Button(L.T("Adicionar conta"),AddAccount));accountButtons.Children.Add(Button(L.T("Renomear conta"),RenameAccount));accountButtons.Children.Add(Button(L.T("Remover conta deste computador"),Forget));reconnect=AsyncButton(L.T("Ligar conta selecionada"),Reconnect);accountButtons.Children.Add(reconnect);accountTools.Children.Add(accountButtons);work.Children.Add(accountTools);
            var recover=Button(L.T("Recuperar contas de uma versão anterior…"),RecoverAccounts);recover.Name="RecoverPreviousAccounts";accountTools.Children.Add(recover);
            accountTools.Children.Add(new TextBlock{Text=L.T("As contas ficam guardadas neste utilizador Windows, mesmo ao substituir a pasta do programa. A biblioteca local continua na pasta data."),TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,8,0,12)});
            accountPicker.SelectionChanged+=(s,e)=>{if(updatingAccounts||busy)return;try{bridge.Cancel();ResetConnection();var selected=accountPicker.SelectedItem as TelegramAccount;accounts.Select(selected==null?null:selected.Secrets.UserId);auth.Visibility=selected==null?Visibility.Visible:Visibility.Collapsed;UpdatePending();reconnect.IsEnabled=selected!=null;}catch(Exception ex){ShowError(ex);}};
            work.Children.Add(auth);Label(auth,L.T("Nome da conta (opcional)"),accountAlias);
            Label(auth,L.T("O teu número de telefone (ex.: +351…)"),phone);
            code.Padding=new Thickness(10,8,10,8);password.Padding=code.Padding;
            auth.Children.Add(new TextBlock {Text=L.T("Entra com o telefone, código e eventual palavra-passe de dois passos."),FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8),Foreground=Brushes.Gray});
            auth.Children.Add(new TextBlock{Text=L.T("Se não houver destino guardado, a aplicação procura ou cria um canal privado Lume Drive após autenticação. Podes escolher outro canal privado."),TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,4,0,12)});
            auth.Children.Add(remember);
            var authButtons=new WrapPanel();var begin=AsyncButton(L.T("Continuar com o telefone"),BeginAuth);begin.Name="ContinueWithPhone";begin.IsEnabled=application.Exists||accounts.List().Count>0;authButtons.Children.Add(begin);auth.Children.Add(authButtons);
            if(!begin.IsEnabled)auth.Children.Add(new TextBlock {Text=L.T("A aplicação precisa de configuração antes de ligar ao Telegram."),TextWrapping=TextWrapping.Wrap,Foreground=new SolidColorBrush(Color.FromRgb(150,90,20)),Margin=new Thickness(0,14,0,6)});
            Label(codePanel,L.T("Código recebido do Telegram"),code);codePanel.Children.Add(AsyncButton(L.T("Confirmar código"),ConfirmCode));codePanel.Visibility=Visibility.Collapsed;auth.Children.Add(codePanel);
            Label(passwordPanel,L.T("Palavra-passe de verificação em dois passos"),password);passwordPanel.Children.Add(AsyncButton(L.T("Confirmar palavra-passe"),ConfirmPassword));passwordPanel.Visibility=Visibility.Collapsed;auth.Children.Add(passwordPanel);
            work.Children.Add(connected);connected.Visibility=Visibility.Collapsed;
            connected.Children.Add(new TextBlock{Text=L.T("Canal privado desta conta"),FontSize=17,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,16,0,8)});
            connected.Children.Add(storageLabel);connected.Children.Add(channelPicker);
            var channelButtons=new WrapPanel();channelButtons.Children.Add(AsyncButton(L.T("Preparar canal Lume Drive"),()=>PrepareStorage(true)));channelButtons.Children.Add(AsyncButton(L.T("Atualizar canais privados"),ListChannels));channelButtons.Children.Add(AsyncButton(L.T("Usar canal selecionado"),UseChannel));connected.Children.Add(channelButtons);
            connected.Children.Add(new TextBlock{Text=L.T("Se não houver destino guardado, a aplicação procura ou cria um canal privado Lume Drive após autenticação. Podes escolher outro canal privado."),TextWrapping=TextWrapping.Wrap,FontSize=12,Margin=new Thickness(0,8,0,18)});
            connected.Children.Add(new TextBlock {Text=L.T("Enviar uma cópia da biblioteca"),FontWeight=FontWeights.SemiBold,FontSize=17,Margin=new Thickness(0,4,0,12)});
            var compact=new Style(typeof(ListBoxItem));compact.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(6)));compact.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(0)));localFiles.ItemContainerStyle=compact;
            localFiles.ItemsSource=store.Items.Where(x=>x.Kind=="file"&&!x.Trashed).ToList();var requested=(selectedIds??(selectedId==null?Enumerable.Empty<string>():new[]{selectedId})).ToList();var included=UploadBatch.Select(store.Items,requested).Select(x=>x.Id).ToList();foreach(var item in localFiles.Items.Cast<LibraryItem>().Where(x=>included.Contains(x.Id)))localFiles.SelectedItems.Add(item);if(requested.Count==0&&localFiles.Items.Count>0)localFiles.SelectedIndex=0;localFiles.FlowDirection=FlowDirection.LeftToRight;remoteFiles.FlowDirection=FlowDirection.LeftToRight;
            var selectionCount=new TextBlock{Text=L.F("Selecionados: {0}",localFiles.SelectedItems.Count),Margin=new Thickness(0,0,0,8)};localFiles.SelectionChanged+=(s,e)=>selectionCount.Text=L.F("Selecionados: {0}",localFiles.SelectedItems.Count);connected.Children.Add(selectionCount);connected.Children.Add(new TextBlock{Text=L.T("Ctrl / Shift: selecionar vários ficheiros ou pastas para enviar."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)});
            connected.Children.Add(localFiles);connected.Children.Add(AsyncButton(L.T("Enviar para o canal privado…"),Upload));
            connected.Children.Add(new Border {Height=1,Background=Brushes.LightGray,Margin=new Thickness(0,22,0,18)});
            connected.Children.Add(new TextBlock {Text=L.T("Ficheiros enviados pelo Lume Drive"),FontSize=17,FontWeight=FontWeights.SemiBold});
            connected.Children.Add(remoteFiles);
            var remoteButtons=new WrapPanel();remoteButtons.Children.Add(AsyncButton(L.T("Atualizar / verificar envios"),()=>ListRemote(false)));more=AsyncButton(L.T("Mais antigos"),()=>ListRemote(true));more.IsEnabled=false;remoteButtons.Children.Add(more);download=AsyncButton(L.T("Guardar selecionado na biblioteca…"),Download);remoteButtons.Children.Add(download);connected.Children.Add(remoteButtons);
            var fileActions=new WrapPanel();fileActions.Children.Add(AsyncButton(L.T("Visualizar / reproduzir…"),PreviewRemote));fileActions.Children.Add(AsyncButton(L.T("Guardar cópia…"),SaveRemote));fileActions.Children.Add(AsyncButton(L.T("Partilhar no Telegram…"),ShareRemote));fileActions.Children.Add(Button(L.T("Copiar ligação"),CopyRemoteLink));var actionBar=new StackPanel{Name="RemoteActions"};actionBar.SetBinding(UIElement.VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=connected});actionBar.SetBinding(UIElement.IsEnabledProperty,new System.Windows.Data.Binding("IsEnabled"){Source=work});var selectedName=new TextBlock{Text=L.T("Ficheiros enviados pelo Lume Drive"),TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold};actionBar.Children.Add(selectedName);actionBar.Children.Add(fileActions);footer.Children.Insert(0,actionBar);fileActions.IsEnabled=false;remoteFiles.SelectionChanged+=(s,e)=>{var selected=remoteFiles.SelectedItem as RemoteFile;fileActions.IsEnabled=selected!=null;selectedName.Text=selected==null?L.T("Ficheiros enviados pelo Lume Drive"):selected.Name;};connected.Children.Add(coverage);
            connected.Children.Add(AsyncButton(L.T("Desligar"),Disconnect));
            pendingPanel.Children.Add(new TextBlock{Text=L.T("Downloads locais por concluir"),FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,18,0,8)});pendingPanel.Children.Add(pendingFiles);pendingPanel.Children.Add(Button(L.T("Concluir cópia local selecionada"),CompletePending));work.Children.Add(pendingPanel);UpdatePending();
            work.Children.Add(new TextBlock {Text=L.T("Só são listados ficheiros do Lume Drive. As cópias no Telegram não têm cifragem adicional da aplicação."),TextWrapping=TextWrapping.Wrap,FontSize=11,Foreground=Brushes.Gray,Margin=new Thickness(0,18,0,8)});
            Closing+=(s,e)=> {if(busy){e.Cancel=true;Status(L.T("Aguarda a conclusão ou interrompe a operação antes de fechar."));}else if(downloads.PersistencePending){try{downloads.Flush();}catch(Exception ex){e.Cancel=true;Status(L.T("Não foi possível guardar o histórico. Liberta espaço e tenta novamente antes de fechar.")+" "+L.Error(ex));}}};
            Closed+=(s,e)=> {closed=true;bridge.Dispose();};RefreshAccounts();
            if(addAccount)Loaded+=(s,e)=>{try{AddAccount();phone.BringIntoView();}catch(Exception ex){ShowError(ex);}};
        }
        private static void Label(Panel panel,string title,Control input) {panel.Children.Add(new TextBlock {Text=L.T(title),Margin=new Thickness(0,10,0,5)});input.Margin=new Thickness(0,0,0,6);panel.Children.Add(input);}
        private Button Button(string text,Action action) {var button=new Button {Content=L.T(text),Margin=new Thickness(0,10,8,0),Padding=new Thickness(12,9,12,9)};button.Click+=(s,e)=> {try{action();}catch(Exception ex){ShowError(ex);}};return button;}
        private Button AsyncButton(string text,Func<Task> action) {return Button(text,()=>Run(action));}
        private async void Run(Func<Task> action)
        {if(busy)return;busy=true;work.IsEnabled=false;cancel.Visibility=Visibility.Visible;try{await action();}catch(Exception ex){if(!closed){if(!bridge.IsRunning||(ex is TelegramFailure&&((TelegramFailure)ex).Code=="SESSION_INVALID")){bridge.Cancel();ResetConnection();}ShowError(ex);}}finally{busy=false;if(!closed){work.IsEnabled=true;cancel.Visibility=Visibility.Collapsed;reconnect.IsEnabled=accounts.SelectedId!=null;UpdatePending();}}}
        private void ShowError(Exception ex) {Status(L.Error(ex));}
        private void Status(string text) {status.Text=L.T(text);}
        private async Task BeginAuth()
        {
            string number=phone.Text.Trim().Replace(" ","");if(!System.Text.RegularExpressions.Regex.IsMatch(number,@"^\+[1-9]\d{5,14}$"))throw new InvalidOperationException("Usa o telefone completo com + e indicativo do país.");
            var configured=accounts.ResolveApplication(application);currentApiId=configured.ApiId;currentApiHash=configured.ApiHash;Status(L.T("A pedir o código ao Telegram…"));
            var result=await bridge.CallAsync("auth-begin",new Dictionary<string,object>{{"apiId",currentApiId},{"apiHash",currentApiHash},{"phone",number}});
            if(ProtocolJson.Text(result,"state")!="code")throw new InvalidDataException("O Telegram não pediu o código esperado.");codePanel.Visibility=Visibility.Visible;passwordPanel.Visibility=Visibility.Collapsed;Status(L.T("Código recebido do Telegram"));code.Focus();
        }
        private async Task ConfirmCode()
        {try{var result=await bridge.CallAsync("auth-code",new Dictionary<string,object>{{"code",code.Password.Trim()}});if(ProtocolJson.Text(result,"state")=="password"){passwordPanel.Visibility=Visibility.Visible;codePanel.Visibility=Visibility.Collapsed;Status(L.T("Palavra-passe de verificação em dois passos"));password.Focus();}else await Accept(result,null);}finally{code.Clear();}}
        private async Task ConfirmPassword()
        {try{await Accept(await bridge.CallAsync("auth-password",new Dictionary<string,object>{{"password",password.Password}}),null);}finally{password.Clear();}}
        private async Task Reconnect()
        {var selected=accounts.Get(accounts.SelectedId);if(selected==null)throw new InvalidOperationException("Seleciona uma conta.");var saved=selected.Secrets;currentApiId=saved.ApiId;currentApiHash=saved.ApiHash;Status(L.T("A ligar…"));await Accept(await bridge.CallAsync("connect",new Dictionary<string,object>{{"apiId",saved.ApiId},{"apiHash",saved.ApiHash},{"session",saved.Session}}),saved.UserId);}
        private async Task Accept(Dictionary<string,object> result,string expectedUserId)
        {
            if(ProtocolJson.Text(result,"state")!="authorized")throw new InvalidDataException("Autenticação incompleta.");
            string id=ProtocolJson.Text(result,"userId",30);if(id.Length==0||id.Any(c=>c<'0'||c>'9')||expectedUserId!=null&&id!=expectedUserId){bridge.Cancel();throw new InvalidDataException("A conta autenticada não corresponde à sessão selecionada.");}
            string name=ProtocolJson.Text(result,"displayName",256),session=ProtocolJson.Text(result,"session",8192);
            if(remember.IsChecked==true)accounts.SaveAccount(new SessionSecrets {ApiId=currentApiId,ApiHash=currentApiHash,Session=session,UserId=id,DisplayName=name},expectedUserId==null&&!string.IsNullOrWhiteSpace(accountAlias.Text)?accountAlias.Text:null);
            RefreshAccounts();
            userId=id;authorized=true;activeStorage=accounts.Get(id)==null?null:accounts.Get(id).Storage;ShowStorage();auth.Visibility=Visibility.Collapsed;connected.Visibility=Visibility.Visible;account.Text=L.F("Ligado: {0} · Conta {1}",accounts.Get(id)==null?name:accounts.Get(id).Alias,id);phone.Clear();code.Clear();password.Clear();Status(L.T("Atualizar / verificar envios"));
            if(activeStorage==null)await PrepareStorage(false);
        }
        private async Task PrepareStorage(bool manual)
        {
            RequireAccount();var pending=new StorageProvisioning(accountRoot);bool retry=false;
            if(manual&&pending.IsPending(userId))
            {
                retry=MessageBox.Show(this,L.T("A tentativa anterior pode ter criado um canal. Se já existir, escolhe-o na lista. Continuar e criar um canal apenas se não for encontrado?"),"Lume Drive",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
                if(!retry)return;
            }
            Status(L.T("A preparar o canal privado…"));
            var created=await pending.PrepareAsync(userId,(op,args)=>bridge.CallAsync(op,args,180000),retry);
            if(accounts.Get(userId)!=null)accounts.SetStorage(userId,created);
            activeStorage=created;channelPicker.ItemsSource=new[]{created};channelPicker.SelectedIndex=0;
            remote.Clear();remoteFiles.ItemsSource=null;nextOffset=0;examinedPages=0;more.IsEnabled=false;
            ShowStorage();pending.Complete(userId);Status(L.T("Concluído."));
        }
        private void RequireAccount(){if(!authorized||userId==null)throw new InvalidOperationException("Liga primeiro a tua conta.");}
        private StorageChannel RequireStorage(){RequireAccount();if(activeStorage==null)throw new InvalidOperationException("Seleciona primeiro um canal privado.");return activeStorage;}
        private void ShowStorage(){storageLabel.Text=activeStorage==null?L.T("Nenhum canal selecionado."):L.F("Destino: {0}",activeStorage.ToString());}
        private async Task ListChannels()
        {
            RequireAccount();var result=await bridge.CallAsync("channels",new Dictionary<string,object>{{"expectedUserId",userId}});object raw;if(!result.TryGetValue("items",out raw)||!(raw is object[])||((object[])raw).Length>500)throw new InvalidDataException("Lista de canais inválida.");
            var choices=new List<StorageChannel>();foreach(var item in (object[])raw){var value=item as Dictionary<string,object>;if(value==null)throw new InvalidDataException("Canal inválido.");choices.Add(StorageChannel.Parse(value));}channelPicker.ItemsSource=choices;if(choices.Count>0)channelPicker.SelectedIndex=0;
            Status(L.F("Canais disponíveis: {0}. Foram examinadas até 500 conversas; a lista pode ser parcial.",choices.Count));
        }
        private async Task UseChannel()
        {
            RequireAccount();var candidate=channelPicker.SelectedItem as StorageChannel;if(candidate==null)throw new InvalidOperationException("Seleciona primeiro um canal privado.");
            var verified=StorageChannel.Parse(await bridge.CallAsync("verify-storage",new Dictionary<string,object>{{"expectedUserId",userId},{"storage",candidate.Request()}}));if(verified.Id!=candidate.Id)throw new InvalidDataException("Canal inválido.");
            if(MessageBox.Show(this,L.F("Usar {0} nesta conta? Outros membros do canal podem ver os ficheiros. Os ficheiros existentes não serão movidos nem apagados.",verified.ToString()),L.T("Confirmar"),MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
            if(accounts.Get(userId)!=null)accounts.SetStorage(userId,verified);activeStorage=verified;new StorageProvisioning(accountRoot).Complete(userId);remote.Clear();remoteFiles.ItemsSource=null;nextOffset=0;examinedPages=0;more.IsEnabled=false;ShowStorage();Status(L.T("Concluído."));
        }
        private void ShowUploadProgress(LibraryItem file,int index,int count,long completedBytes,long totalBytes,UploadProgress update)
        {
            uploadProgressPanel.Visibility=Visibility.Visible;uploadFileName.Text=L.F("Ficheiro {0} de {1} · {2}",index,count,file.Name);uploadFileName.ToolTip=file.Name;
            string phase=update==null?"preparing":update.Phase;long sent=update==null||phase=="preparing"?0:update.SentBytes;double percent=file.Size==0?0:100.0*sent/file.Size;
            uploadFileProgress.IsIndeterminate=phase=="preparing";uploadFileProgress.Value=percent;
            uploadProgressState.Text=phase=="preparing"?L.T("A preparar o envio…"):phase=="confirming"?L.T("A confirmar no Telegram…"):((int)percent)+"% · "+ItemView.FormatBytes(sent)+" / "+ItemView.FormatBytes(file.Size);
            double total=totalBytes==0?100.0*(index-1)/Math.Max(1,count):100.0*(completedBytes+sent)/totalBytes;uploadTotalProgress.Value=Math.Min(99,total);uploadTotalLabel.Text=L.F("Progresso total: {0}%",(int)uploadTotalProgress.Value);
        }
        private bool ConfirmUploads(List<LibraryItem> files,StorageChannel destination)
        {
            var dialog=new Window{Owner=this,Title=L.T("Confirmar envio"),Width=740,Height=560,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontSize=14};dialog.Resources.MergedDictionaries.Add(Resources);LocalizedUI.Direction(dialog);var panel=new DockPanel{Margin=new Thickness(20)};dialog.Content=panel;
            var info=new TextBlock{Text=L.F("Enviar para o canal {0}?\nConta: {1}\n\n{2}\n{3}\n\nSerá enviada uma cópia para a cloud Telegram.",destination.ToString(),accounts.Get(userId)==null?userId:accounts.Get(userId).ToString(),L.F("Ficheiros: {0}",files.Count),ItemView.FormatBytes(files.Sum(x=>x.Size))),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,16)};DockPanel.SetDock(info,Dock.Top);panel.Children.Add(info);
            var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);bottom.Children.Add(new TextBlock{Text=L.T("As pastas incluem os ficheiros das subpastas, exceto a lixeira. O canal recebe ficheiros individuais, sem recriar as pastas."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,12)});var actions=new WrapPanel();var send=new Button{Content=L.T("Enviar para o canal privado…"),Padding=new Thickness(12),Margin=new Thickness(0,0,8,0)};send.Click+=(s,e)=>dialog.DialogResult=true;actions.Children.Add(send);var back=new Button{Content=L.T("Cancelar"),IsCancel=true,Padding=new Thickness(12)};actions.Children.Add(back);bottom.Children.Add(actions);
            var paths=UploadBatch.DisplayPaths(store.Items,files);panel.Children.Add(new ListBox{ItemsSource=files.Select(x=>paths[x.Id]+"  ·  "+ItemView.FormatBytes(x.Size)).ToList(),FlowDirection=FlowDirection.LeftToRight,ItemContainerStyle=localFiles.ItemContainerStyle});return dialog.ShowDialog()==true;
        }
        private async Task Upload()
        {
            var destination=RequireStorage();var files=localFiles.SelectedItems.Cast<LibraryItem>().ToList();if(files.Count==0)throw new InvalidOperationException("Seleciona um ficheiro da biblioteca.");if(!ConfirmUploads(files,destination))return;
            string sendingAccount=userId;int completed=0,indexNow=1;long completedBytes=0,totalBytes=files.Sum(x=>x.Size);LibraryItem current=files[0];ShowUploadProgress(current,1,files.Count,0,totalBytes,null);
            try
            {
                await UploadBatch.SendAsync(store,journal,sendingAccount,destination,files,request=>bridge.CallAsync("upload",request,15*60*1000,update=>ShowUploadProgress(current,indexNow,files.Count,completedBytes,totalBytes,update)),()=>!closed&&authorized&&userId==sendingAccount&&activeStorage!=null&&activeStorage.Id==destination.Id,
                    (file,index)=>{current=file;indexNow=index;ShowUploadProgress(file,index,files.Count,completedBytes,totalBytes,null);Status(index+" / "+files.Count+" · "+L.F("A transferir: {0}",file.Name));},file=>{completed++;completedBytes+=file.Size;localFiles.SelectedItems.Remove(file);});
                uploadFileProgress.IsIndeterminate=false;uploadFileProgress.Value=100;uploadTotalProgress.Value=100;uploadTotalLabel.Text=L.F("Progresso total: {0}%",100);uploadProgressState.Text=L.T("Concluído.");
                Status(L.F("Enviados: {0}/{1}. Os restantes não são enviados automaticamente.",completed,files.Count));
            }
            catch(Exception ex)
            {
                uploadFileProgress.IsIndeterminate=false;uploadProgressState.Text=L.T("Envio interrompido. Verifica o estado antes de repetir.");
                if(!bridge.IsRunning)ResetConnection();Status(L.F("Enviados: {0}/{1}. Os restantes não são enviados automaticamente.",completed,files.Count)+" "+(ex is OperationCanceledException?L.T("Operação interrompida. Os ficheiros no Telegram foram preservados."):L.Error(ex)));
            }
        }
        private async Task ListRemote(bool older)
        {
            var destination=RequireStorage();if(!older){remote.Clear();nextOffset=0;examinedPages=0;}if(remote.Count>=1000)throw new InvalidOperationException("Limite de 1000 documentos nesta vista. Atualiza para voltar aos mais recentes.");
            Status(L.T("A consultar o canal privado…"));
            var result=await bridge.CallAsync("list",new Dictionary<string,object>{{"offsetId",older?nextOffset:0},{"expectedUserId",userId},{"storage",destination.Request()}});
            object raw;if(!result.TryGetValue("items",out raw)||!(raw is object[]))throw new InvalidDataException("Lista de documentos inválida.");
            var items=(object[])raw;if(items.Length>50)throw new InvalidDataException("Página excede o limite.");
            var page=new List<RemoteFile>();foreach(var item in items){var record=item as Dictionary<string,object>;if(record==null)throw new InvalidDataException("Documento inválido.");page.Add(RemoteFile.Parse(record));}
            if(page.Any(x=>x.ChannelId!=destination.Id))throw new InvalidDataException("Canal inválido.");journal.Reconcile(userId,page);foreach(var file in page)if(!remote.Any(x=>x.MessageId==file.MessageId))remote.Add(file);
            long offset=ProtocolJson.Integer(result,"nextOffset");if(offset<0||offset>int.MaxValue)throw new InvalidDataException("Cursor inválido.");nextOffset=(int)offset;examinedPages++;more.IsEnabled=ProtocolJson.Flag(result,"hasMore");remoteFiles.ItemsSource=null;remoteFiles.ItemsSource=remote;if(remote.Count>0)remoteFiles.SelectedIndex=0;
            coverage.Text=L.F("Documentos: {0} · Páginas: {1} · Até 50 mensagens por página",remote.Count,examinedPages);
            int uncertain=journal.UncertainCount(userId,destination.Id);Status(uncertain==0?L.T("Concluído."):L.T("Resultado do envio incerto. Verifica o histórico antes de repetir.")+" ("+uncertain+")");
        }
        private async Task Download()
        {
            var destination=RequireStorage();var file=remoteFiles.SelectedItem as RemoteFile;if(file==null)throw new InvalidOperationException("Seleciona um documento do Telegram.");
            if(file.ChannelId!=destination.Id)throw new InvalidDataException("Canal inválido.");store.ValidateNewRootName(file.Name);
            if(MessageBox.Show(this,L.F("Guardar na biblioteca local?\n\n{0}\n{1}\n\nO conteúdo será verificado por SHA-256.",file.Name,ItemView.FormatBytes(file.Size)),L.T("Confirmar download"),MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
            Status(L.F("A transferir: {0}",file.Name));
            var result=await bridge.CallAsync("download",new Dictionary<string,object>{{"messageId",file.MessageId},{"uploadId",file.UploadId},{"expectedUserId",userId},{"storage",destination.Request()}},15*60*1000);
            string stagingName=ProtocolJson.Text(result,"stagingName",40);var pending=downloads.Register(stagingName,file,userId);
            if(ProtocolJson.Text(result,"name",400)!=file.Name||ProtocolJson.Text(result,"sha256",64)!=file.Sha256||ProtocolJson.Integer(result,"size")!=file.Size)throw new InvalidDataException("O download não corresponde ao documento selecionado.");
            downloads.MarkReady(pending);var imported=store.ImportVerifiedDownload(stagingName,file.Name,file.Size,file.Sha256);downloads.Complete(pending);
            localFiles.ItemsSource=store.Items.Where(x=>x.Kind=="file"&&!x.Trashed).ToList();Status(L.T("Concluído.")+" "+imported.Name+(store.CleanupWarning==null?"":" "+L.T("Não foi possível aceder aos dados. Verifica o nome, o espaço livre e as permissões.")));
        }
        private RemoteFile SelectedRemote()
        {var destination=RequireStorage();var file=remoteFiles.SelectedItem as RemoteFile;if(file==null)throw new InvalidOperationException("Seleciona um documento do Telegram.");if(file.ChannelId!=destination.Id)throw new InvalidDataException("Canal inválido.");return file;}
        private Dictionary<string,object> RemoteRequest(RemoteFile file)
        {return new Dictionary<string,object>{{"messageId",file.MessageId},{"uploadId",file.UploadId},{"expectedUserId",userId},{"storage",RequireStorage().Request()}};}
        private async Task ReceiveTemporary(RemoteFile file,TemporaryPreview temporary)
        {
            var request=RemoteRequest(file);request["previewId"]=temporary.Id;Status(L.F("A transferir: {0}",file.Name));
            var result=await bridge.CallAsync("preview",request,15*60*1000);
            if(ProtocolJson.Text(result,"stagingName")!="payload.bin"||ProtocolJson.Text(result,"name",400)!=file.Name||ProtocolJson.Text(result,"sha256",64)!=file.Sha256||ProtocolJson.Integer(result,"size")!=file.Size)throw new InvalidDataException("O download não corresponde ao documento selecionado.");
            await Task.Run(()=>temporary.VerifyAndName(file));
        }
        private async Task PreviewRemote()
        {
            var file=SelectedRemote();string kind=PreviewWindow.Kind(file.Name);if(kind==null)throw new InvalidOperationException("Formato sem pré-visualização. Usa Guardar cópia.");
            if(kind=="pdf"&&file.Size>32L*1024*1024)throw new InvalidOperationException("Pré-visualização de PDF limitada a 32 MiB.");
            if(kind=="image"&&file.Size>20L*1024*1024)throw new InvalidOperationException("Pré-visualização limitada a 20 MB. Exporta uma cópia.");
            var temporary=new TemporaryPreview(store.RootPath);Exception failure=null;
            try{await ReceiveTemporary(file,temporary);var window=new PreviewWindow(this,temporary,file);window.ShowDialog();if(window.Failure!=null)throw window.Failure;}
            catch(Exception ex){failure=ex;}
            if(!await temporary.DeleteAsync())throw new IOException("Não foi possível apagar a cópia temporária. A limpeza será repetida ao reabrir a aplicação.");
            if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            Status(L.T("Cópia temporária apagada."));
        }
        private async Task SaveRemote()
        {
            var file=SelectedRemote();var picker=new Microsoft.Win32.SaveFileDialog{FileName=file.Name,Title=L.T("Guardar cópia…"),OverwritePrompt=true};if(picker.ShowDialog(this)!=true)return;
            if(File.Exists(picker.FileName))throw new IOException("Escolhe outro nome. Já existe um ficheiro com esse nome.");
            var temporary=new TemporaryPreview(store.RootPath);Exception failure=null;
            try{await ReceiveTemporary(file,temporary);await Task.Run(()=>temporary.SaveCopy(picker.FileName));}
            catch(Exception ex){failure=ex;}
            if(!await temporary.DeleteAsync())throw new IOException("Não foi possível apagar a cópia temporária. A limpeza será repetida ao reabrir a aplicação.");
            if(failure!=null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
            Status(L.T("Concluído."));
        }
        private void CopyRemoteLink(){var file=SelectedRemote();Clipboard.SetText("https://t.me/c/"+file.ChannelId+"/"+file.MessageId);Status(L.T("Ligação copiada. Só funciona para quem tem acesso ao canal privado."));}
        private async Task ShareRemote()
        {
            var file=SelectedRemote();var result=await bridge.CallAsync("share-targets",new Dictionary<string,object>{{"expectedUserId",userId}});
            object raw;if(!result.TryGetValue("items",out raw)||!(raw is object[])||((object[])raw).Length>200)throw new InvalidDataException();
            var targets=((object[])raw).Select(x=>{var row=x as Dictionary<string,object>;if(row==null)throw new InvalidDataException();string key=ProtocolJson.Text(row,"key",40);if(!System.Text.RegularExpressions.Regex.IsMatch(key,@"\A(user|chat|channel):[1-9][0-9]{0,18}\z"))throw new InvalidDataException();return new ShareTarget{Key=key,Title=ProtocolJson.Text(row,"title",256)};}).ToList();
            var dialog=new Window{Owner=this,Title=L.T("Partilhar no Telegram…"),Width=640,Height=450,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontSize=14};dialog.Resources.MergedDictionaries.Add(Resources);LocalizedUI.Direction(dialog);
            var panel=new DockPanel{Margin=new Thickness(20)};dialog.Content=panel;var caption=new TextBlock{Text=L.T("Escolhe a conversa de destino. São mostradas até 200 conversas."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(caption,Dock.Top);panel.Children.Add(caption);
            var list=new ListBox{ItemsSource=targets};ShareTarget target=null;var choose=new Button{Content=L.T("Partilhar no Telegram…"),Margin=new Thickness(0,12,0,0)};choose.Click+=(s,e)=>{target=list.SelectedItem as ShareTarget;if(target!=null)dialog.DialogResult=true;};DockPanel.SetDock(choose,Dock.Bottom);panel.Children.Add(choose);panel.Children.Add(list);if(dialog.ShowDialog()!=true)return;
            if(MessageBox.Show(this,L.F("Partilhar {0} com {1}? Será enviada uma cópia pelo Telegram, sem download local.",file.Name,target.ToString()),L.T("Partilhar no Telegram…"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            var history=new ShareHistory(store.RootPath);ShareRecord record;
            try{record=history.Begin(userId,file,target.Key,false);}catch(TelegramFailure){if(MessageBox.Show(this,L.T("A partilha anterior pode ter sido enviada. Já verificaste a conversa e queres enviar novamente?"),L.T("Partilhar no Telegram…"),MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;record=history.Begin(userId,file,target.Key,true);}
            var request=RemoteRequest(file);request["targetKey"]=target.Key;request["shareId"]=record.Id;
            try{var receipt=await bridge.CallAsync("share",request);long sentId=ProtocolJson.Integer(receipt,"messageId");if(sentId<1||sentId>int.MaxValue)throw new InvalidDataException();history.Complete(record);Status(L.T("Concluído."));}
            catch(TelegramFailure error){if(error.Code=="SHARE_NOT_SENT"){history.Complete(record);throw;}throw new TelegramFailure("SHARE_UNCERTAIN","Resultado da partilha incerto. Confirma na conversa de destino antes de repetir.");}
            catch(Exception){throw new TelegramFailure("SHARE_UNCERTAIN","Resultado da partilha incerto. Confirma na conversa de destino antes de repetir.");}
        }
        private async Task Disconnect(){try{await bridge.CallAsync("disconnect");}finally{bridge.Cancel();ResetConnection();}Status(L.T("Desligado. Os ficheiros no Telegram foram preservados."));}
        private void UpdatePending(){var pending=downloads.Pending.Where(x=>x.AccountId==(userId??accounts.SelectedId)).ToList();pendingPanel.Visibility=pending.Count>0?Visibility.Visible:Visibility.Collapsed;pendingFiles.ItemsSource=pending.Where(x=>x.Ready).ToList();if(pendingFiles.Items.Count>0)pendingFiles.SelectedIndex=0;}
        private void CompletePending(){if(downloads.PersistencePending)downloads.Flush();var pending=pendingFiles.SelectedItem as PendingDownload;if(pending==null){Status(L.T("Download pendente sem confirmação. Os ficheiros foram preservados para análise."));return;}var imported=store.FindCompletedDownload(pending.StagingName,pending.Size,pending.Sha256);if(imported==null){store.ValidateNewRootName(pending.Name);imported=store.ImportVerifiedDownload(pending.StagingName,pending.Name,pending.Size,pending.Sha256);}downloads.Complete(pending);UpdatePending();localFiles.ItemsSource=store.Items.Where(x=>x.Kind=="file"&&!x.Trashed).ToList();Status(L.T("Concluído.")+" "+imported.Name);}
        private void ResetConnection(){authorized=false;userId=null;activeStorage=null;channelPicker.ItemsSource=null;ShowStorage();currentApiHash=null;auth.Visibility=Visibility.Visible;connected.Visibility=Visibility.Collapsed;codePanel.Visibility=Visibility.Collapsed;passwordPanel.Visibility=Visibility.Collapsed;account.Text=L.T("Desligado · Nenhuma ligação automática.");remote.Clear();remoteFiles.ItemsSource=null;}
        private void RefreshAccounts(){updatingAccounts=true;try{accountPicker.ItemsSource=accounts.List();accountPicker.SelectedItem=accountPicker.Items.Cast<TelegramAccount>().FirstOrDefault(x=>x.Secrets.UserId==accounts.SelectedId);}finally{updatingAccounts=false;}reconnect.IsEnabled=accounts.SelectedId!=null;auth.Visibility=accounts.SelectedId==null?Visibility.Visible:Visibility.Collapsed;UpdatePending();}
        private void AddAccount(){bridge.Cancel();ResetConnection();accounts.Select(null);accountAlias.Clear();phone.Clear();code.Clear();password.Clear();RefreshAccounts();phone.Focus();}
        private void RecoverAccounts()
        {
            using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description=L.T("Escolhe a pasta da versão anterior ou a respetiva pasta data."),ShowNewFolderButton=false})
            {
                if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
                string source=picker.SelectedPath;if(!PersistentProfile.HasAccountFiles(source)&&PersistentProfile.HasAccountFiles(Path.Combine(source,"data")))source=Path.Combine(source,"data");
                int added=PersistentProfile.ImportAccounts(source,accountRoot,string.Equals(Path.GetFullPath(source).TrimEnd('\\'),Path.GetFullPath(store.RootPath).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase));
                accounts=new TelegramAccounts(accountRoot);bridge.Cancel();ResetConnection();RefreshAccounts();Status(L.F("Contas recuperadas: {0}. As contas existentes foram preservadas. Seleciona uma conta e liga-a.",added));
            }
        }
        private void RenameAccount()
        {
            var selected=accounts.Get(accounts.SelectedId);if(selected==null)throw new InvalidOperationException("Seleciona uma conta.");
            var dialog=new Window{Owner=this,Title=L.T("Renomear conta"),Width=440,Height=230,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize};var panel=new StackPanel{Margin=new Thickness(24)};var input=new TextBox{Text=selected.Alias,MaxLength=80,Margin=new Thickness(0,12,0,12)};panel.Children.Add(new TextBlock{Text=L.T("Nome da conta")});panel.Children.Add(input);var save=new Button{Content=L.T("Guardar"),IsDefault=true};save.Click+=(s,e)=>{try{accounts.Rename(selected.Secrets.UserId,input.Text);dialog.DialogResult=true;}catch(Exception ex){MessageBox.Show(dialog,L.Error(ex));}};panel.Children.Add(save);dialog.Content=panel;LocalizedUI.Direction(dialog);if(dialog.ShowDialog()==true){RefreshAccounts();if(authorized)account.Text=accounts.Get(userId).ToString();}
        }
        private void Forget()
        {
            var selected=accounts.Get(accounts.SelectedId);if(selected==null)throw new InvalidOperationException("Seleciona uma conta.");
            if(MessageBox.Show(this,L.F("Remover {0} deste computador?\n\nOs ficheiros no Telegram e na biblioteca local NÃO serão apagados. A sessão pode ser revogada em Definições → Dispositivos no Telegram.",selected.ToString()),L.T("Remover conta"),MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
            bridge.Cancel();ResetConnection();try{accounts.Remove(selected.Secrets.UserId);}finally{RefreshAccounts();}Status(L.T("Conta removida deste computador. Os ficheiros foram preservados."));
        }
        public void CaptureOffline(string output)
        {
            UpdateLayout();var content=(FrameworkElement)Content;var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)content.ActualWidth,(int)content.ActualHeight,96,96,PixelFormats.Pbgra32);var visual=new DrawingVisual();using(var context=visual.RenderOpen()){if(FlowDirection==FlowDirection.RightToLeft)context.PushTransform(new ScaleTransform(-1,1,content.ActualWidth/2,0));context.DrawRectangle(new VisualBrush(content),null,new Rect(0,0,content.ActualWidth,content.ActualHeight));}bitmap.Render(visual);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using(var stream=File.Create(output))encoder.Save(stream);
        }
    }
}
