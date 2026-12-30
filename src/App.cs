using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using System.Windows.Automation;
[assembly:AssemblyTitle("ClipDock")]
[assembly:AssemblyProduct("ClipDock")]
[assembly:AssemblyVersion("1.4.1.0")]
internal sealed partial class ClipDock {
    internal Window w;
    TextBox link;
    string site="YouTube",saved;
    bool onlyAudio;
    bool AudioOnly {get {return site=="YouTube" && onlyAudio;}}
    void SetFormat(bool mp3){
        if(job!=null)return;
        onlyAudio=mp3;
        foreach(string id in new[]{"VideoMode","AudioMode"}){
            bool active=(id=="AudioMode")==onlyAudio;
            Btn(id).Background=ColorOf(active?"#F3F3F3":"#181818");
            Btn(id).Foreground=ColorOf(active?"#101010":"#C8C8C8");
            AutomationProperties.SetHelpText(Btn(id),active?"Selected":"");
        }
        Reset();RefreshSource();
    }
    CancellationTokenSource job;
    bool closing;
    static string Downloads {
        get {
            string path=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders",
             "{374DE290-123F-4565-9164-39C4925E467B}",null) as string;
            return string.IsNullOrEmpty(path)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"):path;
        }
    }
    T Get<T>(string name) where T:class {return (T)w.FindName(name);}
    Button Btn(string s){return Get<Button>(s);}
    TextBlock Txt(string s){return Get<TextBlock>(s);}
    void Show(string name,bool yes){ Get<UIElement>(name).Visibility=yes?Visibility.Visible:Visibility.Collapsed; }
    static Brush ColorOf(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
    void Report(string message,double percent=-2,bool error=false) {
        Show("Report",message.Length!=0);
        Show("Bar",percent>=-1);
        if(percent>=-1) {
            var bar=Get<ProgressBar>("Bar");
            bar.IsIndeterminate=percent<0;
            bar.Value=Math.Max(0,Math.Min(100,percent));
        }
        Txt("Status").Text=message;
        Txt("Status").ToolTip=message;
        Txt("Status").Foreground=ColorOf(error?"#FFFFFF":"#CCCCCC");
    }
    void Reset() {
        saved=null;
        Report("");
        SetButton();
    }
    void SetButton() {
        bool busy=job!=null;
        string action=busy?"Cancel download":saved!=null?"Show in folder":
            loading?"Loading preview…":AudioOnly?"Download MP3":"Download video";
        Txt("ActionText").Text=action;
        AutomationProperties.SetName(Btn("Go"),action);
        Btn("Go").Background=ColorOf(busy?"#2B2B2B":"#FAFAFA");
        Btn("Go").Foreground=ColorOf(busy?"#FFFFFF":"#0B0B0B");
        Get<System.Windows.Shapes.Path>("Arrow").Stroke=Btn("Go").Foreground;
        Show("Arrow",!busy&&!loading);
        Btn("Go").IsEnabled=busy||!loading;
        Get<System.Windows.Shapes.Path>("Arrow").Data=Geometry.Parse(saved!=null?
          "M0,3 Q0,1 2,1 H7 L10,4 H16 Q18,4 18,6 V15 H0 Z":"M9,0 V12 M3.5,6.5 L9,12 14.5,6.5 M0,13 V16 Q0,18 2,18 H16 Q18,18 18,16 V13");
        Get<Grid>("Platforms").IsEnabled=link.IsEnabled=Btn("Paste").IsEnabled=Btn("Settings").IsEnabled=Get<Grid>("FormatRow").IsEnabled=!busy;
    }
    void SelectPlatform(string name) {
        site=name;
        Show("FormatRow",site=="YouTube");
        Txt("Hint").Text="Paste a "+site+" link";
        link.Clear();
        UpdateInput();
        link.Focus();
    }
    static BitmapSource MonochromePortrait() {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Portrait.png")) {
            var frame=BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
            var gray=new FormatConvertedBitmap(frame,PixelFormats.Gray8,null,0);
            int width=gray.PixelWidth,height=gray.PixelHeight;
            byte[] tones=new byte[width*height];gray.CopyPixels(tones,width,0);
            var colors=new System.Collections.Generic.List<Color>();
            for(int i=0;i<256;i++){
                double x=Math.Max(0,(i-5)/250.0);
                double mid=Math.Exp(-Math.Pow((x-0.31)/0.25,2));
                byte v=(byte)Math.Round(255*Math.Min(1,Math.Pow(x,0.8)+0.22*mid*(1-Math.Exp(-x*8))));
                colors.Add(Color.FromRgb(v,v,v));
            }
            var picture=BitmapSource.Create(width,height,96,96,PixelFormats.Indexed8,new BitmapPalette(colors),tones,width);
            picture.Freeze();
            return picture;
        }
    }
    internal ClipDock() {
        using(var xaml=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml")) w=(Window)XamlReader.Load(xaml);
        link=Get<TextBox>("Link");
        Get<Image>("Portrait").Source=MonochromePortrait();
        Get<Grid>("Art").MouseLeftButtonDown+=(o,e)=>{if(e.ButtonState==MouseButtonState.Pressed)w.DragMove();};
        Get<Grid>("Top").MouseLeftButtonDown+=(o,e)=>{if(e.ButtonState==MouseButtonState.Pressed) w.DragMove();};
        Btn("Min").Click+=(o,e)=>w.WindowState=WindowState.Minimized;
        Btn("Exit").Click+=(o,e)=>w.Close();
        w.Closing+=(o,e)=>{CancelPreview();if(job!=null){e.Cancel=true;closing=true;job.Cancel();}};
        foreach(string name in new[]{"YouTube","TikTok"})
            Get<RadioButton>(name).Checked+=(o,e)=>SelectPlatform(((RadioButton)o).Name);
        link.TextChanged+=(o,e)=>UpdateInput();
        link.GotKeyboardFocus+=(o,e)=>Get<Border>("Entry").BorderBrush=ColorOf("#929292");
        link.LostKeyboardFocus+=(o,e)=>Get<Border>("Entry").BorderBrush=ColorOf("#353535");
        link.KeyDown+=(o,e)=>{if(e.Key==Key.Enter){e.Handled=true;Start();}};
        Btn("Paste").Click+=(o,e)=>{
            try {
                string value=Clipboard.GetText().Trim();
                if(value.Length==0 || value.Length>4096){Report("Copy a link first, then click Paste.",-2,true);return;}
                link.Text=value;link.Focus();link.SelectAll();
            }catch(Exception){ Report("Couldn’t read the clipboard. Paste the link with Ctrl+V.",-2,true); }
        };
        Btn("Folder").Click+=(o,e)=>OpenFolder(null);
        Btn("Go").Click+=(o,e)=>Start();
        Btn("VideoMode").Click+=(o,e)=>SetFormat(false);
        Btn("AudioMode").Click+=(o,e)=>SetFormat(true);
        InitSettings();SetFormat(false);
        UpdateInput();
    }
    void OpenFolder(string file) {
        try {
            Directory.CreateDirectory(Destination);
            if(file!=null && File.Exists(file))
                Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,\""+file+"\"");
            else Process.Start(new ProcessStartInfo(Destination){ UseShellExecute=true });
        }catch(Exception){Report("Couldn’t open the folder. Check your settings.",-2,true);}
    }
    void Start() {
        if(loading || editing)return;
        if(job!=null){job.Cancel(); Txt("ActionText").Text="Cancelling…";return;}
        if(saved!=null){OpenFolder(saved);return;}
        string url=Links.Parse(link.Text,site);
        if(url==null) {
            Report("Paste a link to one "+site+" video.",-2,true);
            link.Focus();link.SelectAll();return;
        }
        BeginSave(url);
    }
    async void BeginSave(string url) {
        int bitrate=AudioOnly?prefs.Audio:0;

        job=new CancellationTokenSource();
        var token=job.Token;
        var current=job;
        SetButton();
        Report(bitrate==0?"Preparing video tools…":"Preparing MP3…",-1);
        try {
            var progress=new Action<string,double>((text,value)=>{
                w.Dispatcher.BeginInvoke(new Action(()=>{if(current==job && !token.IsCancellationRequested)Report(text,value);}));
            });
            saved=await Task.Run(()=>{
                string bin=Bundle.Prepare(Preferences.Root,token);

                return Engine.Run(bin,Destination,"-- \""+url+"\"",token,progress,prefs.Video,bitrate);
            });
            Report("Saved  ·  "+Path.GetFileName(saved));
            link.Focus();link.SelectAll();
        } catch(OperationCanceledException) {Report("Download cancelled.");}
          catch(InvalidOperationException ex){Report(ex.Message,-2,true);}
          catch(InvalidDataException ex){Report(ex.Message,-2,true);}
          catch(UnauthorizedAccessException){Report("Windows denied access. Check your folder permissions.",-2,true);}
          catch(IOException){Report("Couldn’t save the file. Check free space and folder permissions.",-2,true);}
          catch(Exception){Report("Couldn’t start the media tools. Check that the EXE is intact and Windows allows it to run.",-2,true);}
        finally {
            job.Dispose();job=null; SetButton();if(closing)w.Close();
        }
    }
    [STAThread] public static void Main(){
        var app=new Application();
        try {app.Run(new ClipDock().w);}
        catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"ClipDock",MessageBoxButton.OK,MessageBoxImage.Error);}
    }
}
