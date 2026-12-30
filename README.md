# ClipDock

A compact Windows app for saving YouTube and TikTok videos. YouTube also supports audio-only MP3 output.

**[Download ClipDock 1.4.1 for Windows x64](https://github.com/silent4039/ClipDock/releases/download/v1.4.1/ClipDock-1.4.1.exe)** · [Release notes and SHA-256](https://github.com/silent4039/ClipDock/releases/tag/v1.4.1)

![The ClipDock window with its monochrome portrait, platform tabs and video link field](docs/preview.png)

## Use ClipDock

Run `ClipDock-1.4.1.exe` on 64-bit Windows 10 or 11 with .NET Framework 4.8. The executable is unsigned. No installer is needed.

1. Select **YouTube** or **TikTok** and paste a link to one public video you have permission to save.
2. Review the thumbnail, title, creator and duration. In video mode, the preview also shows the selected resolution when available.
3. On YouTube, choose **Video** or **Audio only**, then click **Download video** or **Download MP3**. TikTok supports video downloads only.

## Settings

Select the gear at the top of the window. Choose a save folder, preferred video resolution and MP3 conversion bitrate, then select **Save settings**. The defaults are Downloads, best available quality and 320 kbps. Resolution is a preference and depends on available streams.

For YouTube audio, choose 128, 192, 256 or 320 kbps. A higher output bitrate cannot restore detail missing from the source.

![Download folder and quality settings](docs/settings.png)

Choose **Show in folder** to locate a finished file. If the name is taken, ClipDock adds a number to the new copy.

On first use, ClipDock extracts its bundled command-line tools to `%LOCALAPPDATA%\ClipDock`. Allow about 315 MiB for these tools, plus space for your downloads. Use ClipDock only for content you have permission to save.

## Build from source

Open PowerShell 7 in the repository root on Windows x64. You need .NET Framework 4.8 and Windows curl. The first build needs an internet connection.

```powershell
.\build.ps1
```

The script fetches pinned releases of yt-dlp, Deno and FFmpeg, verifies their SHA-256 checksums, then compiles the C# and WPF application with the .NET Framework compiler. The output is `dist\ClipDock-1.4.1.exe`. Downloaded dependencies are cached in `.build`. Both generated folders can be removed after building.

## Project files

| Path | Contents |
| --- | --- |
| [src/App.cs](src/App.cs) | Window behavior, file selection and progress updates |
| [src/Controls.cs](src/Controls.cs) | Settings and media previews |
| [src/Preview.cs](src/Preview.cs) | Video metadata, thumbnails and settings storage |
| [src/Engine.cs](src/Engine.cs) | Link validation, tool extraction, downloads and audio conversion |
| [src/Mono.xaml](src/Mono.xaml) | Interface layout and monochrome theme |
| [notices](notices/README.txt) | Third-party tool versions, source links and license notices |

The portrait depicts Mai Sakurajima from *Rascal Does Not Dream of Bunny Girl Senpai*. The artwork and platform marks belong to their respective owners. ClipDock is an independent project.
