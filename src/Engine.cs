using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

internal static class Links {
    internal static string Parse(string input, string site) {
        var s = input.Trim();
        if (s.Length == 0 || s.Length > 4096 || Regex.IsMatch(s, @"[\s""\\<>]")) return null;
        if (!s.Contains("://")) s="https://"+s;
        Uri u;
        if (!Uri.TryCreate(s,UriKind.Absolute,out u) || !u.IsDefaultPort || u.UserInfo.Length>0 ||
            (u.Scheme!="http" && u.Scheme!="https")) return null;
        string host=u.IdnHost.ToLowerInvariant(), path=u.AbsolutePath.TrimEnd('/');
        string clean="https://"+host+path;
        if (site=="Spotify") {
            var track=Regex.Match(path,@"^/(?:intl-[a-zA-Z-]+/)?(?:embed/)?track/([a-zA-Z0-9]{22})$");
            if(host=="open.spotify.com" && track.Success)
                return "https://open.spotify.com/track/"+track.Groups[1].Value;
            if(host=="spotify.link" && Regex.IsMatch(path,@"^/[a-zA-Z0-9_-]{4,60}$"))return clean;
        }
        if (site=="YouTube") {
            string id="";
            if (Regex.IsMatch(host,@"^(www\.)?youtu\.be$")) id=path.TrimStart('/');
            else if (Regex.IsMatch(host,@"^((m|www|music)\.)?youtube\.com$")) {
                if (path=="/watch") id=Regex.Match(u.Query,@"[?&]v=([^&]+)").Groups[1].Value;
                else id=Regex.Match(path,@"^/(?:shorts|embed|live|v)/([^/]+)$").Groups[1].Value;
            }
            if (Regex.IsMatch(id,@"^[A-Za-z0-9_-]{11}$")) return "https://www.youtube.com/watch?v="+id;
        }
        if (site=="TikTok") {
            if (Regex.IsMatch(host,@"^(?:(?:www|m|vm|vt)\.)?tiktok\.com$") &&
                (Regex.IsMatch(path,@"^/@[a-zA-Z0-9_.-]+/video/\d{6,25}$") ||
                 Regex.IsMatch(path,@"^/t/[\w-]{4,50}$") ||
                 ((host=="vm.tiktok.com" || host=="vt.tiktok.com") && Regex.IsMatch(path,@"^/[\w-]{4,50}$"))))
                return clean+(path.Contains("/video/")?"":"/");
        }
        return null;
    }
}

internal static class Bundle {
    static string Hash(Stream stream) {
        using (var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }
    internal static string Prepare(string parent, CancellationToken ct) {
        var asm=Assembly.GetExecutingAssembly();
        string manifest;
        using(var reader=new StreamReader(asm.GetManifestResourceStream("manifest.txt"))) manifest=reader.ReadToEnd();
        string dir=Path.Combine(parent,"tools-"+Hash(new MemoryStream(Encoding.UTF8.GetBytes(manifest))).Substring(0,14));
        using(var gate=new Mutex(false,"Local\\ClipDock-Bundle-1")) {
            try { while(!gate.WaitOne(200)) ct.ThrowIfCancellationRequested(); } catch (AbandonedMutexException) {}
            try {
                using(var zip=new ZipArchive(asm.GetManifestResourceStream("tools.zip"),ZipArchiveMode.Read)) {
                    foreach(string entry in manifest.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)) {
                        ct.ThrowIfCancellationRequested();
                        string path=entry.Substring(65), dest=Path.Combine(dir,path);
                        string expected=entry.Substring(0,64);
                        if(File.Exists(dest)) using(var f=File.OpenRead(dest)) if(Hash(f)==expected) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        string tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
                        try {
                            using(var src=zip.GetEntry(path.Replace('\\','/')).Open())
                            using(var output=File.Open(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                                byte[] buf=new byte[131072]; int n;
                                while((n=src.Read(buf,0,buf.Length))>0) {ct.ThrowIfCancellationRequested();output.Write(buf,0,n);}
                            }
                            using(var f=File.OpenRead(tmp)) if(Hash(f)!=expected) throw new InvalidDataException("The bundled tools are damaged.");
                            if (File.Exists(dest)) File.Delete(dest);
                            File.Move(tmp,dest);
                        } finally {if (File.Exists(tmp)) File.Delete(tmp);}
                    }
                }
                return dir;
            } finally {gate.ReleaseMutex();}
        }
    }
}

internal sealed class ProcessGroup : IDisposable {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a,string name);
    [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr proc);
    [DllImport("kernel32.dll")] static extern bool TerminateJobObject(IntPtr job,uint exitCode);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    IntPtr job=CreateJobObject(IntPtr.Zero,null);
    internal void Attach(Process p) {
        if (job==IntPtr.Zero || !AssignProcessToJobObject(job,p.Handle)) {
            if(!p.HasExited) p.Kill();
            throw new InvalidOperationException("Windows could not start the video tools.");
        }
    }
    internal void Stop() {TerminateJobObject(job,1);}
    public void Dispose(){ Stop();CloseHandle(job); }
}

internal static class Engine {
    static string Q(string s) {return "\""+s+"\"";}
    internal static string SaveAudio(string bin,string dest,string source,CancellationToken ct,Action<string,double> update,int bitrate=320) {
        if(Array.IndexOf(Preferences.Bitrates,bitrate)<0)throw new ArgumentOutOfRangeException("bitrate");
        ct.ThrowIfCancellationRequested();
        if (!File.Exists(source) || !Path.IsPathRooted(source) ||
            !Regex.IsMatch(Path.GetExtension(source),@"^\.(mp3|flac|m4a|wav|aac|ogg|opus|wma|aiff?|alac|webm)$",RegexOptions.IgnoreCase))
            throw new InvalidOperationException("Choose an audio file stored on this PC.");
        Directory.CreateDirectory(dest);
        string name=Path.GetFileNameWithoutExtension(source);
        string output=Path.Combine(dest,name+".mp3");
        bool copy=Path.GetExtension(source).Equals(".mp3",StringComparison.OrdinalIgnoreCase);
        if(copy && string.Equals(source,output,StringComparison.OrdinalIgnoreCase))return source;
        string temp=Path.Combine(dest,".clipdock-"+Guid.NewGuid().ToString("N")+".part");
        try {
            if(copy) {
                update("Copying MP3…",-1);
                using(var input=File.OpenRead(source))
                using(var result=File.Open(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    byte[] buffer=new byte[131072];int count;
                    while((count=input.Read(buffer,0,buffer.Length))>0) {
                        ct.ThrowIfCancellationRequested();result.Write(buffer,0,count);
                    }
                }
            } else {
                update("Converting to MP3 at "+bitrate+" kbps…",-1);
                using(var group=new ProcessGroup())
                using(var p=new Process()) {
                    p.StartInfo=new ProcessStartInfo(Path.Combine(bin,"ffmpeg.exe"),
                        "-nostdin -n -v error -xerror -protocol_whitelist file -i "+Q(source)+
                        " -map 0:a:0 -map_metadata 0 -vn -c:a libmp3lame -b:a "+bitrate+"k -ar 44100 -ac 2 -f mp3 "+Q(temp)){
                        WorkingDirectory=bin,UseShellExecute=false,CreateNoWindow=true
                    };
                    p.Start();group.Attach(p);
                    using(ct.Register(group.Stop))p.WaitForExit();
                    ct.ThrowIfCancellationRequested();
                    if(p.ExitCode!=0)throw new InvalidOperationException("Couldn’t convert this file. Choose an unprotected audio file, such as WAV, FLAC or M4A.");
                }
            }
            ct.ThrowIfCancellationRequested();
            if(!File.Exists(temp)||new FileInfo(temp).Length==0)throw new InvalidDataException("This audio file is empty.");
            for(int i=2;File.Exists(output)||Directory.Exists(output);i++)output=Path.Combine(dest,name+" ("+i+").mp3");
            File.Move(temp,output);
            return output;
        } finally {
            try { if(File.Exists(temp))File.Delete(temp); }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    internal static string Options(string bin,int resolution,bool preview=false) {
        if(Array.IndexOf(Preferences.Resolutions,resolution)<0)throw new ArgumentOutOfRangeException("resolution");
        string sort=resolution==0?"res":"res:"+resolution;
        return "--ignore-config --no-plugin-dirs --no-remote-components --no-cache-dir --no-update --no-playlist --playlist-end 1 "+
          "--use-extractors Youtube,TikTok,vm.tiktok --match-filters \"!is_live\" --abort-on-unavailable-fragments "+
          "--encoding utf-8 --no-color --no-warnings --newline "+
          "--socket-timeout 25 --retries 3 --extractor-retries 2 --windows-filenames --trim-filenames 135 "+
          "--ffmpeg-location "+Q(bin)+" --js-runtimes "+Q("deno:"+Path.Combine(bin,"deno.exe"))+
          " -f \"bv*+ba/b/bv\" -S \""+sort+",fps,quality,br\" "+
          (preview?"--simulate --no-progress --print \"%(.{title,thumbnail,uploader,duration_string,resolution})j\" ":
          "--no-simulate --progress --progress-delta 0.3 -o \"%(title).95s [%(id)s].%(ext)s\" "+
          "--print \"before_dl:READY:%(resolution)s\" --progress-template \"download:GET:%(progress._percent_str)s:%(info.vcodec)s\" "+
          "--print \"after_move:DONE:%(filepath)s\" ");
    }
    internal static string Run(string bin,string dest,string arguments,CancellationToken ct,Action<string,double> update,int resolution=0) {
        Directory.CreateDirectory(dest);
        string folder=Path.Combine(dest,".clipdock-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try {
            string saved=null,err="",size="";
            using (var group=new ProcessGroup())
            using (var p=new Process()) {
                p.StartInfo=new ProcessStartInfo(Path.Combine(bin,"yt-dlp.exe"),Options(bin,resolution)+arguments) {
                    WorkingDirectory=folder, UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true,
                    RedirectStandardError=true, StandardOutputEncoding=Encoding.UTF8, StandardErrorEncoding=Encoding.UTF8
                };
                p.StartInfo.EnvironmentVariables["DENO_NO_UPDATE_CHECK"]="1";
                p.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e) {
                    string line=e.Data;
                    if(string.IsNullOrEmpty(line)) return;
                    if(line.StartsWith("DONE:")) saved=line.Substring(5);
                    else if(line.StartsWith("READY:")) {
                        size=line.Substring(6).Replace("x"," × ");
                        if(size=="NA") size="";
                        update("Starting download…   "+size,-1);
                    } else if(line.StartsWith("GET:")) {
                        string[] f=line.Split(':');
                        double v;
                        if(f.Length>=3 && double.TryParse(f[1].Trim().TrimEnd('%'),System.Globalization.NumberStyles.Float,
                          System.Globalization.CultureInfo.InvariantCulture,out v))
                            update(v>=100?"Finishing…   "+size:("Downloading "+(f[2]=="none"?"audio":"video")+"   "+f[1].Trim()+"     "+size),v);
                        else update("Downloading…   "+size,-1);
                    }
                };
                p.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e) {
                    if(!string.IsNullOrWhiteSpace(e.Data)) err=e.Data;
                };
                update("Checking available quality…",-1);
                ct.ThrowIfCancellationRequested();
                p.Start();
                group.Attach(p);
                using(ct.Register(group.Stop)) {
                    p.BeginOutputReadLine(); p.BeginErrorReadLine(); p.WaitForExit();
                }
                ct.ThrowIfCancellationRequested();
                if(p.ExitCode!=0 || saved==null) {
                    if(Regex.IsMatch(err,"sign in|log in|private|login|bot|age.restricted",RegexOptions.IgnoreCase))
                        throw new InvalidOperationException("This video needs sign-in or access verification. Try a different public video.");
                    if(Regex.IsMatch(err,"timed out|connect|resolve|network|SSL",RegexOptions.IgnoreCase))
                        throw new InvalidOperationException("Couldn’t reach the platform. Check your connection and try again.");
                    if(Regex.IsMatch(err,"space left|disk full",RegexOptions.IgnoreCase))
                        throw new InvalidOperationException("There isn’t enough free space to save this video.");
                    throw new InvalidOperationException("Couldn’t download this video. Check that it’s public, available in your region and no longer live.");
                }
            }
            string file=Path.Combine(folder,Path.GetFileName(saved));
            string ext=Path.GetExtension(file);
            if(!Regex.IsMatch(ext,@"^\.(?:mp4|webm|mkv|mov|m4v|3gp|flv|ts)$",RegexOptions.IgnoreCase) ||
                !File.Exists(file) || new FileInfo(file).Length==0) throw new InvalidDataException("No complete video was returned.");
            string output=Path.Combine(dest,Path.GetFileName(file));
            for(int i=2;File.Exists(output)||Directory.Exists(output);i++)
                output=Path.Combine(dest,Path.GetFileNameWithoutExtension(file)+" ("+i+")"+ext);
            ct.ThrowIfCancellationRequested();
            File.Move(file,output);
            return output;
        } finally {
            try {Directory.Delete(folder,true);} catch(IOException) {} catch(UnauthorizedAccessException) {}
        }
    }
}
