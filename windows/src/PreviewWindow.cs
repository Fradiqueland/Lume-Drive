using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace LumeDrive
{
    public sealed class PreviewWindow : Window
    {
        private readonly TemporaryPreview temporary;
        private readonly RemoteFile file;
        private readonly ContentControl viewer=new ContentControl();
        private readonly WrapPanel controls=new WrapPanel();
        private readonly TextBlock status=new TextBlock{TextWrapping=TextWrapping.Wrap};
        private MediaElement media;
        private PdfPreview pdf;
        private DispatcherTimer timer;
        private bool loading,closeRequested,updating;
        private uint page;
        public Exception Failure {get;private set;}
        public bool Ready {get;private set;}
        public static string Kind(string name)
        {
            string ext=Path.GetExtension(name).ToLowerInvariant();
            if(new[]{".png",".jpg",".jpeg",".bmp",".gif"}.Contains(ext))return "image";
            if(new[]{".mp4",".m4v",".wmv",".avi",".mov",".mp3",".wav",".wma",".m4a",".aac"}.Contains(ext))return "media";
            if(ext==".pdf")return "pdf";
            if(new[]{".txt",".md",".csv",".json",".log",".xml",".css",".js",".ts",".py",".cs",".html"}.Contains(ext))return "text";
            return null;
        }
        public PreviewWindow(Window owner,TemporaryPreview temporary,RemoteFile file)
        {
            this.temporary=temporary;this.file=file;Owner=owner;Title=file.Name;Width=960;Height=720;MinWidth=600;MinHeight=450;
            WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=new SolidColorBrush(Color.FromRgb(246,247,251));Foreground=new SolidColorBrush(Color.FromRgb(37,40,61));FontFamily=new FontFamily("Segoe UI");FontSize=14;
            Resources.MergedDictionaries.Add(owner.Resources);LocalizedUI.Direction(this);
            var layout=new DockPanel{Margin=new Thickness(20),Background=Background};Content=layout;
            var heading=new StackPanel();DockPanel.SetDock(heading,Dock.Top);layout.Children.Add(heading);
            heading.Children.Add(new TextBlock{Text=file.Name,FontSize=22,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
            heading.Children.Add(new TextBlock{Text=L.T("Cópia temporária: apagada ao fechar ou no fim da reprodução."),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,14)});
            var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);footer.Children.Add(controls);footer.Children.Add(status);
            Add(L.T("Guardar cópia…"),async()=>{var picker=new SaveFileDialog{FileName=file.Name,OverwritePrompt=true};if(picker.ShowDialog(this)==true)await Task.Run(()=>temporary.SaveCopy(picker.FileName));});
            Add(L.T("Fechar"),()=>{Close();return Task.FromResult(0);});layout.Children.Add(viewer);
            Loaded+=async(s,e)=>await Guard(Load);
            Closing+=(s,e)=>{if(loading){e.Cancel=true;closeRequested=true;}};
            Closed+=(s,e)=>{Ready=false;if(timer!=null)timer.Stop();if(media!=null){media.Stop();media.Close();media.Source=null;}viewer.Content=null;if(pdf!=null)pdf.Dispose();};
        }
        private void Add(string label,Func<Task> action){var b=new Button{Content=label,Margin=new Thickness(0,10,8,10)};b.Click+=async(s,e)=>await Guard(action);controls.Children.Add(b);}
        private async Task Guard(Func<Task> action)
        {
            if(loading)return;loading=true;controls.IsEnabled=false;
            try{await action();}catch(Exception ex){Failure=ex;closeRequested=true;}
            finally{loading=false;controls.IsEnabled=true;if(closeRequested)Close();}
        }
        private async Task Load()
        {
            string kind=Kind(file.Name);if(kind==null)throw new InvalidOperationException("Formato sem pré-visualização. Usa Guardar cópia.");
            if(kind=="image")
            {
                if(file.Size>20L*1024*1024)throw new InvalidOperationException("Pré-visualização limitada a 20 MB. Exporta uma cópia.");
                var bitmap=new BitmapImage();using(var input=File.OpenRead(temporary.FilePath)){bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.DecodePixelWidth=1600;bitmap.StreamSource=input;bitmap.EndInit();bitmap.Freeze();}
                viewer.Content=new Image{Source=bitmap,Stretch=Stretch.Uniform};
            }
            else if(kind=="text")
            {
                char[] buffer=new char[200001];int count;using(var reader=new StreamReader(temporary.FilePath)){count=await reader.ReadBlockAsync(buffer,0,buffer.Length);}
                viewer.Content=new TextBox{Text=new string(buffer,0,Math.Min(count,200000))+(count>200000?"\n…":""),IsReadOnly=true,FlowDirection=FlowDirection.LeftToRight,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontFamily=new FontFamily("Consolas")};
            }
            else if(kind=="pdf")
            {
                pdf=new PdfPreview();await pdf.Open(temporary.FilePath);if(pdf.PageCount==0)throw new InvalidDataException();
                Add(L.T("Página anterior"),async()=>{if(page>0){page--;await RenderPage();}});Add(L.T("Página seguinte"),async()=>{if(page+1<pdf.PageCount){page++;await RenderPage();}});await RenderPage();
            }
            else
            {
                media=new MediaElement{Name="TemporaryMedia",LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Manual,Stretch=Stretch.Uniform,Volume=0.5};
                viewer.Content=media;var seek=new Slider{Minimum=0,Maximum=1,Width=230,IsEnabled=false,Margin=new Thickness(8,14,8,10),FlowDirection=FlowDirection.LeftToRight};
                media.MediaOpened+=(s,e)=>{if(media.NaturalDuration.HasTimeSpan){seek.Maximum=media.NaturalDuration.TimeSpan.TotalSeconds;seek.IsEnabled=true;}Ready=true;};
                media.MediaEnded+=(s,e)=>Close();media.MediaFailed+=(s,e)=>{Failure=new InvalidOperationException("Não foi possível reproduzir este formato neste Windows.");Close();};
                seek.ValueChanged+=(s,e)=>{if(!updating&&seek.IsEnabled)media.Position=TimeSpan.FromSeconds(seek.Value);};
                Add(L.T("Reproduzir"),()=>{media.Play();return Task.FromResult(0);});Add(L.T("Pausa"),()=>{media.Pause();return Task.FromResult(0);});controls.Children.Add(seek);
                timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};timer.Tick+=(s,e)=>{updating=true;seek.Value=media.Position.TotalSeconds;updating=false;status.Text=media.Position.ToString(@"hh\:mm\:ss");};timer.Start();
                media.Source=new Uri(temporary.FilePath);media.Play();
            }
            if(kind!="media")Ready=true;
        }
        private async Task RenderPage(){viewer.Content=new Image{Source=await pdf.Render(page),Stretch=Stretch.Uniform};status.Text=(page+1)+" / "+pdf.PageCount;}
    }
}
