using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Automation;
using Forms=System.Windows.Forms;

internal sealed partial class ClipDock {
    Preferences prefs=Preferences.Read(Preferences.Root),draft;
    bool loading,editing,manualAudio,trackReady;
    CancellationTokenSource pending;
    string Destination {get{return prefs.Folder==""?Downloads:prefs.Folder;}}
    MediaPlayer player;
    System.Windows.Threading.DispatcherTimer stopTimer;
    void StopListening(){
        if(stopTimer!=null){stopTimer.Stop();stopTimer=null;}
        if(player!=null){
            var old=player;player=null;old.Close();
            Btn("Listen").Content="\uE768";
        }
    }
    void Listen(){
        if(player!=null){StopListening();return;}
        if(audio==null || job!=null)return;
        try{
            var uri=new Uri(audio,UriKind.Absolute);
            if(!uri.IsFile || !File.Exists(audio))throw new IOException();
            var active=new MediaPlayer();
            player=active;
            active.MediaEnded+=(o,e)=>{if(player==active)StopListening();};
            active.MediaFailed+=(o,e)=>{
                if(player!=active)return;
                StopListening();Report("Windows couldn’t play this local audio format.",-2,true);
            };
            stopTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
            stopTimer.Tick+=(o,e)=>{if(player==active)StopListening();};
            stopTimer.Start();
            Btn("Listen").Content="\uE71A";
            active.Open(uri);active.Play();
        }catch(Exception){StopListening();Report("Couldn’t play the local file.",-2,true);}
    }
    void Layout() {
        bool preview=Get<Border>("PreviewPanel").Visibility==Visibility.Visible;
        int height=editing?550:preview?(site=="Spotify"?582:540):492;
        Get<Grid>("Frame").Height=height;
        Get<Grid>("Art").Clip=new RectangleGeometry(new Rect(0,0,796,height),16,16);
        Get<StackPanel>("MainPanel").Margin=new Thickness(40,preview||site=="Spotify"?92:111,40,0);
        Txt("Caption").Margin=new Thickness(0,preview||site=="Spotify"?17:30,0,10);
    }
    void RefreshSource() {
        bool spotify=site=="Spotify";
        Txt("Quality").Text=spotify?AudioQuality():prefs.Video==0?"Best available quality":prefs.Video+"p preferred";
        Txt("Source").Text=audio==null?"MP3 requires your own audio file.":(manualAudio?"File  ·  ":"Match  ·  ")+Path.GetFileName(audio);
        Txt("Source").ToolTip=audio;
        Show("Browse",audio!=null);Show("Listen",audio!=null);
        string path=Destination;
        string name=Path.GetFileName(path.TrimEnd('\\','/'));
        Txt("FolderName").Text=String.IsNullOrEmpty(name)?path:name;
        Btn("Folder").ToolTip=path;
        SetButton();
    }
    void CancelPreview(){
        if(pending!=null){pending.Cancel();pending=null;}
        loading=false;
    }
    void PaintPreview(string title,string details) {
        Show("PreviewPanel",true);
        var cover=Get<Border>("Cover");
        cover.Width=site=="Spotify"?55:95;
        cover.Background=ColorOf("#272727");
        Txt("CoverIcon").Text=site=="Spotify"?"\uE8D6":"\uE714";
        Show("CoverIcon",true);
        Txt("PreviewTitle").ToolTip=Txt("PreviewTitle").Text=title;
        Txt("PreviewDetails").ToolTip=Txt("PreviewDetails").Text=details;
        Layout();
    }
    void ShowFile(){
        if(audio==null)return;
        string size="";
        try {size="  ·  "+(new FileInfo(audio).Length/1048576.0).ToString("0.##")+" MB";}catch(Exception){}
        PaintPreview(Path.GetFileNameWithoutExtension(audio),"Local file  ·  "+Path.GetExtension(audio).TrimStart('.').ToUpperInvariant()+size);
    }
    void UpdateInput(bool keepFile=false) {
        StopListening();
        CancelPreview();
        trackReady=false;
        if(!keepFile||!manualAudio){audio=null;manualAudio=false;}
        Show("Hint",link.Text.Length==0);
        Show("PreviewPanel",false);
        Reset();RefreshSource();
        string url=Links.Parse(link.Text,site);
        if(url!=null)LoadPreview(url);
        else if(audio!=null)ShowFile();
        else if(site=="Spotify" && !String.IsNullOrWhiteSpace(link.Text))
            PaintPreview("Check this track link","Use an open.spotify.com/track link.");
        Layout();
    }
    async void LoadPreview(string url) {
        bool spotify=site=="Spotify";
        var current=new CancellationTokenSource();
        current.CancelAfter(TimeSpan.FromSeconds(40));
        pending=current;
        var token=current.Token;
        var settings=prefs;
        loading=true;SetButton();
        PaintPreview("Loading preview…",site);
        try {
            await Task.Delay(380,token);
            var result=await Task.Run(()=>spotify?Preview.Track(url,settings.Library,token):
                Preview.Video(Bundle.Prepare(Preferences.Root,token),url,settings.Video,token),token);
            if(current!=pending)return;
            PaintPreview(result.Title,result.Details);
            if(spotify) {
                trackReady=true;
                if(!manualAudio)audio=result.Source;
                if(audio==null)Txt("PreviewDetails").Text="Spotify  ·  Preview only";
            }
            loading=false;RefreshSource();
            if(!String.IsNullOrEmpty(result.ImageUrl)){
                try {
                    var art=await Task.Run(()=>result.Artwork(token),token);
                    if(art!=null && current==pending){
                        Get<Border>("Cover").Background=new ImageBrush(art){Stretch=Stretch.UniformToFill};
                        Show("CoverIcon",false);
                    }
                }catch(Exception){ /* A missing thumbnail never blocks saving. */ }
            }
        } catch(Exception) {
            if(current!=pending)return;
            if(audio!=null)ShowFile();
            else PaintPreview("Preview unavailable",spotify?"Check the track link or choose local audio.":"Check the link or try downloading directly.");
        } finally {
            if(current==pending){pending=null;loading=false;SetButton();}
            current.Dispose();
        }
    }
    void InitSettings(){
        Btn("Settings").Click+=(o,e)=>SettingsPage(!editing);
        Btn("Discard").Click+=(o,e)=>SettingsPage(false);
        Btn("ChooseFolder").Click+=(o,e)=>ChooseFolder(false);
        Btn("ChooseLibrary").Click+=(o,e)=>ChooseFolder(true);
        Btn("ClearLibrary").Click+=(o,e)=>{draft.Library="";ShowPaths();};
        Btn("Apply").Click+=(o,e)=>{
            try {
                if(draft.Folder!=""&&!Directory.Exists(draft.Folder))throw new DirectoryNotFoundException();
                draft.Save(Preferences.Root);
                bool changes=draft.Video!=prefs.Video || draft.Library!=prefs.Library;
                prefs=draft;SettingsPage(false);
                if(changes)UpdateInput(true);
                else {Reset();RefreshSource();}
            }catch(Exception){Txt("SettingsMessage").Text="Couldn’t save. Check the destination folder and permissions.";}
        };
        w.PreviewKeyDown+=(o,e)=>{if(editing&&e.Key==Key.Escape){SettingsPage(false);e.Handled=true;}};
    }
    void SettingsPage(bool open){
        if(job!=null)return;
        StopListening();
        editing=open;
        Show("MainPanel",!open);Show("SettingsPanel",open);
        Txt("Header").Text=open?"Settings":"ClipDock";
        Btn("Settings").ToolTip=open?"Back":"Settings";
        if(open){
            draft=prefs.Copy();
            Txt("SettingsMessage").Text="";
            ShowPaths();Options(true);Options(false);
        }
        Layout();
    }
    void Options(bool video) {
        var grid=Get<UniformGrid>(video?"Resolutions":"Bitrates");
        grid.Children.Clear();
        foreach(int number in video?Preferences.Resolutions:Preferences.Bitrates){
            bool selected=number==(video?draft.Video:draft.Audio);
            var option=new Button{
                Content=video?(number==0?"Best":number+"p"):number+" kbps",
                Background=ColorOf(selected?"#F5F5F5":"#232323"),
                Foreground=ColorOf(selected?"#111111":"#CCCCCC"),
                FontSize=13,Margin=new Thickness(3,0,3,0)
            };
            option.Click+=(o,e)=>{
                if(video)draft.Video=number;else draft.Audio=number;
                Options(video);
            };
            grid.Children.Add(option);
        }
    }
    void ShowPaths(){
        Txt("DestPath").ToolTip=draft.Folder==""?Downloads:draft.Folder;
        Txt("DestPath").Text=draft.Folder==""?"Downloads (default)":draft.Folder;
        Txt("LibraryPath").ToolTip=Txt("LibraryPath").Text=draft.Library==""?"Off":draft.Library;
        Show("ClearLibrary",draft.Library!="");
    }
    class Owner : Forms.IWin32Window {
        public IntPtr Handle{get;set;}
    }
    void ChooseFolder(bool library){
        using(var picker=new Forms.FolderBrowserDialog()) {
            picker.Description=library?"Choose the folder containing your own audio files":"Choose where ClipDock saves files";
            picker.SelectedPath=library?draft.Library:(draft.Folder==""?Downloads:draft.Folder);
            picker.ShowNewFolderButton=!library;
            if(picker.ShowDialog(new Owner{Handle=new System.Windows.Interop.WindowInteropHelper(w).Handle})!=Forms.DialogResult.OK)return;
            if(library)draft.Library=picker.SelectedPath;
            else draft.Folder=picker.SelectedPath;
            ShowPaths();
        }
    }
}
