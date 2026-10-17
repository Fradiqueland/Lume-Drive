using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace LumeDrive
{
    public sealed class Appearance : IDisposable
    {
        private readonly Window owner;
        private readonly string path;
        private bool disposed;
        public string Mode {get;private set;}
        public bool Dark {get;private set;}
        public event Action Changed;
        public Appearance(Window window,string profile)
        {
            owner=window;path=Path.Combine(profile,"appearance.txt");Mode="dark";
            if(File.Exists(path)){AtomicFile.ValidatePath(path);if(new FileInfo(path).Length<=64){var value=File.ReadAllText(path).Trim();if(Valid(value))Mode=value;}}
            Apply();SystemEvents.UserPreferenceChanged+=SystemChanged;
        }
        private static bool Valid(string value){return value=="light"||value=="dark"||value=="system";}
        private static bool SystemDark()
        {
            using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){return key!=null&&Convert.ToString(key.GetValue("AppsUseLightTheme","1"))=="0";}
        }
        public void Select(string mode)
        {
            if(!Valid(mode))throw new ArgumentException("Invalid appearance.");
            AtomicFile.Write(path,Encoding.UTF8.GetBytes(mode));Mode=mode;Apply();
        }
        private void SystemChanged(object sender,UserPreferenceChangedEventArgs e)
        {if(!disposed&&Mode=="system")owner.Dispatcher.BeginInvoke(new Action(()=>{if(!disposed)Apply();}));}
        private void Apply()
        {
            Dark=Mode=="dark"||(Mode=="system"&&SystemDark());
            string[,] values={{"AppBackground","#F8FAFD","#131314"},{"Surface","#FFFFFF","#1E1F20"},{"TextBrush","#202124","#E3E3E3"},{"Muted","#60656D","#B0B5BD"},{"BorderBrush","#E2E8F0","#41454C"},{"Accent","#0B57D0","#0B57D0"},{"SelectionBrush","#C2E7FF","#004A77"},{"SoftSurface","#F1F5FB","#292B2F"},{"InputBackground","#EDF2FC","#282A2D"}};
            for(int i=0;i<values.GetLength(0);i++)owner.Resources[values[i,0]]=new SolidColorBrush((Color)ColorConverter.ConvertFromString(values[i,Dark?2:1]));
            owner.Resources[SystemColors.WindowBrushKey]=owner.Resources["Surface"];owner.Resources[SystemColors.WindowTextBrushKey]=owner.Resources["TextBrush"];owner.Resources[SystemColors.ControlBrushKey]=owner.Resources["SoftSurface"];owner.Resources[SystemColors.ControlTextBrushKey]=owner.Resources["TextBrush"];
            var handler=Changed;if(handler!=null)handler();
        }
        public static void StyleWindow(Window window)
        {window.SetResourceReference(Window.BackgroundProperty,"AppBackground");window.SetResourceReference(Window.ForegroundProperty,"TextBrush");}
        public void Dispose(){disposed=true;SystemEvents.UserPreferenceChanged-=SystemChanged;}
    }
}
