# ClipDock

A compact Windows app for saving individual YouTube and TikTok videos and converting local audio files to MP3.

**[Download ClipDock 1.4 for Windows x64](https://github.com/silent4039/ClipDock/releases/download/v1.4.0/ClipDock-1.4.exe)** · [Release notes and SHA-256](https://github.com/silent4039/ClipDock/releases/tag/v1.4.0)

![The ClipDock window with its monochrome portrait, platform tabs and video link field](docs/preview.png)

## Use ClipDock

Run `ClipDock-1.4.exe` on 64-bit Windows 10 or 11 with .NET Framework 4.8. The executable is unsigned. No installer is needed.

- **YouTube and TikTok** — Paste a link to one public video. Review its thumbnail, title, creator, duration and selected resolution, then choose **Download video**. Availability depends on the platform. A missing thumbnail does not prevent downloading.
- **Spotify** — Paste a track link to see its title and artwork. ClipDock uses Spotify’s [oEmbed endpoint](https://developer.spotify.com/documentation/embeds/reference/oembed) for metadata only. The MP3 comes from an audio file you own on your PC. ClipDock cannot export Spotify streams or offline downloads.
- **Local audio** — On the Spotify tab, select **Choose audio file**. You can skip the link. Check the filename and use the play button to preview up to 15 seconds if Windows supports the format. Select **Save MP3**. Existing MP3s are copied without re-encoding.

## Settings

Select the gear at the top of the window. Choose a save folder, preferred video resolution and MP3 conversion bitrate, then select **Save settings**. The defaults are Downloads, best available quality and 320 kbps. Resolution is a preference and depends on available streams.

To match track links to your files, choose an optional **Local music folder**. ClipDock looks only in that folder for a single filename matching the track title without the extension. For example, a track called *Morning Walk* can match `Morning Walk.flac`. If several files match, select one manually. Check the filename before converting. The file stays on your PC.

![Download folder and quality settings](docs/settings.png)

Choose **Show in folder** to locate a finished file. If the name is taken, ClipDock adds a number to the new copy.

On first use, ClipDock extracts its bundled command-line tools to `%LOCALAPPDATA%\ClipDock`. Allow about 315 MiB for these tools, plus space for your downloads. Use ClipDock only for content you have permission to save.

## Build from source

Open PowerShell 7 in the repository root on Windows x64. You need .NET Framework 4.8 and Windows curl. The first build needs an internet connection.

```powershell
.\build.ps1
```

The script fetches pinned releases of yt-dlp, Deno and FFmpeg, verifies their SHA-256 checksums, then compiles the C# and WPF application with the .NET Framework compiler. The output is `dist\ClipDock-1.4.exe`. Downloaded dependencies are cached in `.build`. Both generated folders can be removed after building.

## Project files

| Path | Contents |
| --- | --- |
| [src/App.cs](src/App.cs) | Window behavior, file selection and progress updates |
| [src/Controls.cs](src/Controls.cs) | Settings, preview controls and local audio playback |
| [src/Preview.cs](src/Preview.cs) | Metadata, artwork, local matching and settings storage |
| [src/Engine.cs](src/Engine.cs) | Link validation, tool extraction, downloads and audio conversion |
| [src/Mono.xaml](src/Mono.xaml) | Interface layout and monochrome theme |
| [notices](notices/README.txt) | Third-party tool versions, source links and license notices |

The portrait depicts Mai Sakurajima from *Rascal Does Not Dream of Bunny Girl Senpai*. The artwork and platform marks belong to their respective owners. ClipDock is an independent project.
