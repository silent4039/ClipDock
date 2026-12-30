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
    bool loading,editing;
    string videoDetails;
    CancellationTokenSource pending;
    string Destination {get{return prefs.Folder==""?Downloads:prefs.Folder;}}
    void Layout() {
        bool preview=Get<Border>("PreviewPanel").Visibility==Visibility.Visible;
        int height=editing?492:preview?(site=="YouTube"?582:540):492;
        Get<Grid>("Frame").Height=height;
        Get<Grid>("Art").Clip=new RectangleGeometry(new Rect(0,0,796,height),16,16);
        Get<StackPanel>("MainPanel").Margin=new Thickness(40,preview||site=="YouTube"?92:111,40,0);
        Txt("Caption").Margin=new Thickness(0,preview||site=="YouTube"?17:30,0,10);
    }
    void RefreshSource() {
        Txt("Badge").Text=AudioOnly?"MP3":"HQ";
        Txt("Quality").Text=AudioOnly?prefs.Audio+" kbps":prefs.Video==0?"Best available quality":prefs.Video+"p preferred";
        if(videoDetails!=null){
            int last=videoDetails.LastIndexOf("  ·  ",StringComparison.Ordinal);
            string details=videoDetails;
            if(AudioOnly){
                if(last>=0&&details.Substring(last).Contains("×"))details=details.Substring(0,last);
                details+="  ·  MP3";
            }
            Txt("PreviewDetails").ToolTip=Txt("PreviewDetails").Text=details;
        }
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
        cover.Background=ColorOf("#272727");
        Txt("CoverIcon").Text="\uE714";
        Show("CoverIcon",true);
        Txt("PreviewTitle").ToolTip=Txt("PreviewTitle").Text=title;
        Txt("PreviewDetails").ToolTip=Txt("PreviewDetails").Text=details;
        Layout();
    }
    void UpdateInput() {
        CancelPreview();videoDetails=null;
        Show("Hint",link.Text.Length==0);
        Show("PreviewPanel",false);
        Reset();RefreshSource();
        string url=Links.Parse(link.Text,site);
        if(url!=null)LoadPreview(url);
        Layout();
    }
    async void LoadPreview(string url) {
        var current=new CancellationTokenSource();
        current.CancelAfter(TimeSpan.FromSeconds(40));
        pending=current;
        var token=current.Token;
        var settings=prefs;
        loading=true;SetButton();
        PaintPreview("Loading preview…",site);
        try {
            await Task.Delay(380,token);
            var result=await Task.Run(()=>
                Preview.Video(Bundle.Prepare(Preferences.Root,token),url,settings.Video,token),token);
            if(current!=pending)return;
            PaintPreview(result.Title,result.Details);
            videoDetails=result.Details;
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
            PaintPreview("Preview unavailable","Check the link or try downloading directly.");
        } finally {
            if(current==pending){pending=null;loading=false;SetButton();}
            current.Dispose();
        }
    }
    void InitSettings(){
        Btn("Settings").Click+=(o,e)=>SettingsPage(!editing);
        Btn("Discard").Click+=(o,e)=>SettingsPage(false);
        Btn("ChooseFolder").Click+=(o,e)=>ChooseFolder();
        Btn("Apply").Click+=(o,e)=>{
            try {
                if(draft.Folder!=""&&!Directory.Exists(draft.Folder))throw new DirectoryNotFoundException();
                draft.Save(Preferences.Root);
                bool changes=draft.Video!=prefs.Video;
                prefs=draft;SettingsPage(false);
                if(changes)UpdateInput();
                else {Reset();RefreshSource();}
            }catch(Exception){Txt("SettingsMessage").Text="Couldn’t save. Check the destination folder and permissions.";}
        };
        w.PreviewKeyDown+=(o,e)=>{if(editing&&e.Key==Key.Escape){SettingsPage(false);e.Handled=true;}};
    }
    void SettingsPage(bool open){
        if(job!=null)return;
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
    }
    class Owner : Forms.IWin32Window {
        public IntPtr Handle{get;set;}
    }
    void ChooseFolder(){
        using(var picker=new Forms.FolderBrowserDialog()) {
            picker.Description="Choose where ClipDock saves files";
            picker.SelectedPath=(draft.Folder==""?Downloads:draft.Folder);
            picker.ShowNewFolderButton=true;
            if(picker.ShowDialog(new Owner{Handle=new System.Windows.Interop.WindowInteropHelper(w).Handle})!=Forms.DialogResult.OK)return;
            draft.Folder=picker.SelectedPath;
            ShowPaths();
        }
    }
}
