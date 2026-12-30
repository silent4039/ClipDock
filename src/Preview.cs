using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

internal sealed class Preferences {
    internal static readonly int[] Resolutions={0,2160,1080,720,480};
    internal static readonly int[] Bitrates={320,256,192,128};
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClipDock");
    public int Video {get;set;}
    public int Audio {get;set;}
    public string Folder {get;set;}
    public string Library {get;set;}
    public Preferences(){ Audio=320; Folder=""; Library=""; }
    internal Preferences Copy(){return (Preferences)MemberwiseClone();}
    internal static Preferences Read(string root) {
        try {
            var p=new JavaScriptSerializer().Deserialize<Preferences>(File.ReadAllText(Path.Combine(root,"settings.json")));
            if(Array.IndexOf(Resolutions,p.Video)<0)p.Video=0;
            if(Array.IndexOf(Bitrates,p.Audio)<0)p.Audio=320;
            if(String.IsNullOrWhiteSpace(p.Folder)||!Path.IsPathRooted(p.Folder))p.Folder="";
            if(String.IsNullOrWhiteSpace(p.Library)||!Path.IsPathRooted(p.Library))p.Library="";
            return p;
        }catch(Exception){return new Preferences();}
    }
    internal void Save(string root) {
        Directory.CreateDirectory(root);
        string path=Path.Combine(root,"settings.json");
        string tmp=path+"."+Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this));
            if(File.Exists(path))File.Replace(tmp,path,null);
            else File.Move(tmp,path);
        } finally {if(File.Exists(tmp))File.Delete(tmp);}
    }
}

internal sealed class Preview {
    internal string Title, Details, ImageUrl, Source;
    static readonly HttpClient http=CreateClient();
    static HttpClient CreateClient() {
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false});
        client.Timeout=TimeSpan.FromSeconds(12);
        client.MaxResponseContentBufferSize=5*1024*1024;
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ClipDock/1.4");
        return client;
    }
    static byte[] Read(Uri uri,CancellationToken token) {
        using(var response=http.GetAsync(uri,token).GetAwaiter().GetResult()) {
            response.EnsureSuccessStatusCode();
            return response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
        }
    }
    internal BitmapSource Artwork(CancellationToken token) {
        Uri uri;
        if(!Uri.TryCreate(ImageUrl,UriKind.Absolute,out uri) || uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo!="") return null;
        foreach(var domain in new[]{"ytimg.com","ggpht.com","tiktokcdn.com","tiktokcdn-eu.com","tiktokcdn-us.com","tiktok.com","spotifycdn.com","scdn.co","spotify.com"}) {
            if(uri.Host!=domain && !uri.Host.EndsWith("."+domain,StringComparison.OrdinalIgnoreCase))continue;
            using(var data=new MemoryStream(Read(uri,token))) {
                var bmp=new BitmapImage();
                bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=data;
                bmp.DecodePixelWidth=240;bmp.EndInit();bmp.Freeze();return bmp;
            }
        }
        return null;
    }
    static string Field(Dictionary<string,object> obj,string name) {
        object v;
        return obj.TryGetValue(name,out v)&&v!=null?v.ToString().Replace('\n',' ').Replace('\r',' ').Trim():"";
    }
    static Dictionary<string,object> Parse(string json) {
        var obj=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);
        if(obj==null||Field(obj,"title")=="")throw new InvalidDataException();
        return obj;
    }
    internal static string Match(string library,string title,CancellationToken token) {
        if(String.IsNullOrWhiteSpace(library)||String.IsNullOrWhiteSpace(title))return null;
        string candidate=null;
        try {
            foreach(string file in Directory.EnumerateFiles(library)) {
                token.ThrowIfCancellationRequested();
                if(!String.Equals(Path.GetFileNameWithoutExtension(file),title,StringComparison.OrdinalIgnoreCase))continue;
                if(!System.Text.RegularExpressions.Regex.IsMatch(Path.GetExtension(file),@"^\.(mp3|flac|m4a|wav|aac|ogg|opus|wma|aiff?|alac|webm)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))continue;
                if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)continue;
                if(candidate!=null)return null;
                candidate=file;
            }
        }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
        return candidate;
    }
    internal static Preview Track(string url,string library,CancellationToken token) {
        if(Links.Parse(url,"Spotify")!=url)throw new InvalidDataException();
        var uri=new Uri("https://open.spotify.com/oembed?url="+Uri.EscapeDataString(url));
        var info=Parse(Encoding.UTF8.GetString(Read(uri,token)));
        var name=Field(info,"title");
        return new Preview{Title=name,Details="Spotify  ·  Track preview",ImageUrl=Field(info,"thumbnail_url"),Source=Match(library,name,token)};
    }
    internal static Preview Video(string bin,string url,int quality,CancellationToken token) {
        using(var group=new ProcessGroup())
        using(var p=new Process()) {
            p.StartInfo=new ProcessStartInfo(Path.Combine(bin,"yt-dlp.exe"),Engine.Options(bin,quality,true)+"-- \""+url+"\""){
                WorkingDirectory=bin,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,
                RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
            };
            p.StartInfo.EnvironmentVariables["DENO_NO_UPDATE_CHECK"]="1";
            token.ThrowIfCancellationRequested();
            p.Start();group.Attach(p);
            using(token.Register(group.Stop)) {
                p.BeginErrorReadLine();
                string json=p.StandardOutput.ReadToEnd();
                p.WaitForExit();token.ThrowIfCancellationRequested();
                if(p.ExitCode!=0)throw new InvalidDataException();
                var info=Parse(json);
                string length=Field(info,"duration_string");
                int seconds;
                if(int.TryParse(length,out seconds))length=(seconds/60)+":"+(seconds%60).ToString("00");
                var parts=new List<string>{Field(info,"uploader"),length,Field(info,"resolution").Replace("x"," × ")};
                parts.RemoveAll(String.IsNullOrWhiteSpace);
                return new Preview{Title=Field(info,"title"),Details=String.Join("  ·  ",parts),ImageUrl=Field(info,"thumbnail")};
            }
        }
    }
}
