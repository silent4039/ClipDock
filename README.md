# ClipDock

A compact Windows app for saving individual YouTube and TikTok videos and converting local audio files to MP3.

**[Download ClipDock 1.3 for Windows x64](https://github.com/silent4039/ClipDock/releases/download/v1.3.0/ClipDock-1.3.exe)** · [Release notes and SHA-256](https://github.com/silent4039/ClipDock/releases/tag/v1.3.0)

![The ClipDock window with its monochrome portrait, platform tabs and video link field](docs/preview.png)

## Use ClipDock

Run `ClipDock-1.3.exe` on 64-bit Windows 10 or 11 with .NET Framework 4.8. The executable is unsigned. No installer is needed.

- **YouTube and TikTok** — Paste a link to one public video and select **Download video**. ClipDock requests the best available streams. The resulting format and resolution depend on what the platform makes available.
- **Spotify tab** — Select **Browse**, choose a local audio file, then select **Save MP3**. Other formats are converted at 320 kbps. Existing MP3s are copied without re-encoding. Spotify links and protected offline downloads are unsupported.

Files go to your **Downloads** folder. Choose **Show in folder** to locate a finished file. If the name is taken, ClipDock adds a number to the new copy.

On first use, ClipDock extracts its bundled command-line tools to `%LOCALAPPDATA%\ClipDock`. Allow about 315 MiB for these tools, plus space for your downloads. Use ClipDock only for content you have permission to save.

## Build from source

Open PowerShell 7 in the repository root on Windows x64. You need .NET Framework 4.8 and Windows curl. The first build needs an internet connection.

```powershell
.\build.ps1
```

The script fetches pinned releases of yt-dlp, Deno and FFmpeg, verifies their SHA-256 checksums, then compiles the C# and WPF application with the .NET Framework compiler. The output is `dist\ClipDock-1.3.exe`. Downloaded dependencies are cached in `.build`. Both generated folders can be removed after building.

## Project files

| Path | Contents |
| --- | --- |
| [src/App.cs](src/App.cs) | Window behavior, file selection and progress updates |
| [src/Engine.cs](src/Engine.cs) | Link validation, tool extraction, downloads and audio conversion |
| [src/Mono.xaml](src/Mono.xaml) | Interface layout and monochrome theme |
| [notices](notices/README.txt) | Third-party tool versions, source links and license notices |

The portrait depicts Mai Sakurajima from *Rascal Does Not Dream of Bunny Girl Senpai*. The artwork and platform marks belong to their respective owners. ClipDock is an independent project.
