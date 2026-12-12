# Light Video Downloader

A small Windows 11–style desktop app for downloading videos and audio from **YouTube, Facebook, Instagram, TikTok and X**, including whole playlists. Runs on Windows and Linux.

Built with Avalonia 12, FluentAvalonia (Windows 11 controls, Mica) and CommunityToolkit.Mvvm. Downloading is done by [yt-dlp](https://github.com/yt-dlp/yt-dlp), with ffmpeg for merging/converting.

## Features

- Paste a link → **Analyze** → preview (title, thumbnail, duration).
- Playlists: pick which entries to download (Select all / none).
- **Video**: MP4, MKV, WEBM — Best, 2160p, 1440p, 1080p, 720p, 480p, 360p.
- **Audio**: MP3, M4A, OPUS, FLAC, WAV — Best, 320, 192, 128 kbps.
- Choose and remember the download folder.
- Download queue with progress, speed, ETA, cancel, open folder; 1–5 simultaneous downloads.
- Settings: default formats, theme (System/Light/Dark), cookies from your browser (for private / logged-in content), update yt-dlp.

## First run

The app downloads the tools it needs into its data folder automatically:

| Tool | Why | Source |
|---|---|---|
| yt-dlp | does the downloading | github.com/yt-dlp/yt-dlp releases |
| ffmpeg / ffprobe | merges video+audio, converts audio | github.com/BtbN/FFmpeg-Builds releases |
| Deno | JavaScript runtime yt-dlp needs for full YouTube support | github.com/denoland/deno releases |

Tools folder: `%LOCALAPPDATA%\LightVideoDownloader\tools` (Windows) or `~/.local/share/LightVideoDownloader/tools` (Linux).
The app always uses its own yt-dlp (so it can keep it current); if ffmpeg or deno are already on your `PATH` they are used instead (on Linux the system ffmpeg is preferred). On Linux, `tar` with xz support is required to unpack ffmpeg (present on all mainstream distros).

If a site stops working, use **Settings → yt-dlp → Check for updates**.

## Microsoft Store edition

`build/build-msix.ps1` builds an MSIX for the Microsoft Store (`-Install` also registers it locally for testing;
needs Developer Mode). The Store edition **ships yt-dlp, the LGPL build of FFmpeg and Deno inside the package**,
because Store policy forbids downloading executable code after install. At runtime the app detects it's packaged
(`PackageIdentity`) and then never downloads tools or offers "Check for updates": new yt-dlp versions arrive as Store
updates (rebuild with `-RefreshTools` before each release). Licence notices for the bundled tools are written to
`tools\THIRD-PARTY-NOTICES.txt` in the package.

- Partner Center identity: `build/store/identity.json`
- Listing text, certification notes and IARC answers: `build/store/listing.md`
- Privacy policy and website: `docs/` (GitHub Pages)
- Icons: `python -I build/make-icons.py` renders the app `.ico`, every Store logo and the Linux icons from `src/LightVideoDownloader/Assets/app-icon.svg` (needs Inkscape)

## Debian / Ubuntu / Linux Mint package

`python -I build/build-deb.py` builds `artifacts/deb/light-video-downloader_<version>_amd64.deb` (add `--arch arm64`
for 64-bit ARM, `--skip-tests` to skip the test run). It runs on Windows or Linux and needs only the .NET 10 SDK, not
dpkg. The package is self-contained (no .NET install needed) and adds a menu entry and icon. Install it with:

```bash
sudo apt install ./light-video-downloader_1.0.0_amd64.deb
```

It installs to `/opt/light-video-downloader` with `light-video-downloader` on the `PATH`. As with the other builds,
yt-dlp and Deno are downloaded on first run; `ffmpeg` is a recommended dependency, so apt installs the distribution's
FFmpeg, which the app prefers. Remove with `sudo apt remove light-video-downloader`; your settings and tools stay in
`~/.local/share/LightVideoDownloader`. Tested on Ubuntu 26.04; the dependencies also cover Ubuntu 22.04/24.04, Linux
Mint 21/22 and Debian 12/13.

## Build & run

Requires the .NET 10 SDK.

```powershell
dotnet run --project src/LightVideoDownloader
dotnet test
```

Publish a self-contained build:

```powershell
dotnet publish src/LightVideoDownloader -c Release -r win-x64 --self-contained
dotnet publish src/LightVideoDownloader -c Release -r linux-x64 --self-contained
```

## Project layout

```
src/LightVideoDownloader/
  Models/        options, media info, settings
  Services/      yt-dlp argument builder, output parsers, tool manager, process runner, queue, settings
  ViewModels/    MVVM Toolkit view models (Main, Download page, Settings page, queue items)
  Views/         Avalonia/FluentAvalonia XAML
tests/LightVideoDownloader.Tests/   xUnit tests for the core logic and view models
```

Please only download content you have the right to download.

## License

[MIT](LICENSE) © 2026 Lucas Riechelmann Ramos

The tools the app downloads at first run are not part of this repository and keep their own licenses:
yt-dlp ([Unlicense](https://github.com/yt-dlp/yt-dlp/blob/master/LICENSE)),
FFmpeg builds from BtbN ([GPL](https://github.com/BtbN/FFmpeg-Builds)),
Deno ([MIT](https://github.com/denoland/deno/blob/main/LICENSE.md)).
