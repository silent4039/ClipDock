# Windows x64, Windows PowerShell 5.1 or PowerShell 7
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression.FileSystem
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Install .NET Framework 4.8 on Windows x64.' }

function Get-ClipDockDependency([string]$Name, [string]$Uri, [string]$SHA256) {
    $target = Join-Path $PSScriptRoot ".build\$Name"
    if (!(Test-Path -LiteralPath $target) -or (Get-FileHash -LiteralPath $target).Hash -ne $SHA256) {
        Write-Host "Fetching $Name"
        & curl.exe --fail --location --silent --show-error --retry 2 --proto '=https' --output $target $Uri
        if ($LASTEXITCODE -ne 0) { throw "Could not download $Name" }
    }
    if ((Get-FileHash -LiteralPath $target).Hash -ne $SHA256) { throw "Checksum mismatch for $Name" }
}

Push-Location $PSScriptRoot
try {
    $stage = Join-Path $PSScriptRoot ('.build\stage-' + [guid]::NewGuid().ToString('N'))
    $bin = Join-Path $stage 'bin'
    New-Item -ItemType Directory -Force -Path $bin,'dist' | Out-Null
    Get-ClipDockDependency 'yt-dlp.exe' 'https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp.exe' '4ecf269cf8d492df9a1e5c8b52658a2b531bb18cb7739045229707fa3d8c76b6'
    Get-ClipDockDependency 'deno.zip' 'https://github.com/denoland/deno/releases/download/v2.9.10/deno-x86_64-pc-windows-msvc.zip' 'a450f28de01bcad49005eb4a1963883e871c19a0a1f642292882e5d079f3482d'
    Get-ClipDockDependency 'ffmpeg.zip' 'https://github.com/yt-dlp/FFmpeg-Builds/releases/download/autobuild-2026-12-29-21-23/ffmpeg-N-131176-g79dde473d1-win64-gpl-shared.zip' '74167d698237e083158e8fc763a759df5dffb6201f4a53d402b8143c27a8d9d1'
    Copy-Item -LiteralPath '.build\yt-dlp.exe' -Destination $bin
    Copy-Item -LiteralPath 'notices' -Destination (Join-Path $bin 'Notices') -Recurse
    foreach ($archive in 'deno.zip','ffmpeg.zip') {
        $zip = [IO.Compression.ZipFile]::OpenRead((Join-Path $PSScriptRoot ".build\$archive"))
        try {
            foreach ($entry in $zip.Entries) {
                if ($entry.FullName -match '^deno\.exe$|^[^/]+/bin/(ffmpeg\.exe|ffprobe\.exe|[\w-]+\.dll)$') {
                    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $bin $entry.Name))
                }
            }
        } finally { $zip.Dispose() }
    }
    foreach ($tool in 'yt-dlp.exe','deno.exe','ffmpeg.exe','ffprobe.exe') {
        if (!(Test-Path -LiteralPath (Join-Path $bin $tool))) { throw "Missing $tool" }
    }
    Write-Host 'Packaging tools and compiling ClipDock'
    Get-ChildItem -LiteralPath $bin -Recurse -File | Sort-Object FullName | ForEach-Object {
        (Get-FileHash -LiteralPath $_.FullName).Hash + ' ' + $_.FullName.Substring($bin.Length + 1).Replace('\','/')
    } | Set-Content -LiteralPath "$stage\manifest.txt" -Encoding Ascii
    [IO.Compression.ZipFile]::CreateFromDirectory($bin,"$stage\tools.zip")
    $options = @(
        '/nologo','/optimize+','/platform:x64','/codepage:65001','/target:winexe',
        "/r:$framework\WPF\PresentationCore.dll","/r:$framework\WPF\PresentationFramework.dll",
        "/r:$framework\WPF\WindowsBase.dll",'/r:System.Xaml.dll','/r:System.IO.Compression.dll',
        '/resource:src\Mono.xaml,Window.xaml','/resource:assets\Portrait.png,Portrait.png',
        "/resource:$stage\tools.zip,tools.zip","/resource:$stage\manifest.txt,manifest.txt",
        '/r:System.Net.Http.dll','/r:System.Web.Extensions.dll','/r:System.Windows.Forms.dll',
        '/win32icon:assets\ClipDock.ico','/win32manifest:src\app.manifest','/out:dist\ClipDock-1.4.1.exe',
        'src\Engine.cs','src\App.cs','src\Controls.cs','src\Preview.cs'
    )
    & $compiler @options
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
    Get-FileHash -LiteralPath 'dist\ClipDock-1.4.1.exe' | Format-List Path,Hash
} finally {
    Pop-Location
}
