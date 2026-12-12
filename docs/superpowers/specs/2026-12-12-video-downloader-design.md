# LightVideoDownloader — Design

## Intent
A personal "paste a link, pick a format, done" desktop downloader for YouTube, Facebook,
Instagram, TikTok and X that looks like a Windows 11 app and runs the same on Linux.

## Goals
- Avalonia (.NET 10) + CommunityToolkit.Mvvm, strict MVVM (no logic in code-behind beyond view wiring).
- Windows 11 look: Fluent theme, Mica/acrylic on Windows 11, solid fallback on Linux.
- Configurable download folder (persisted).
- Video formats: MP4 / MKV / WEBM, quality Best / 2160p / 1440p / 1080p / 720p / 480p / 360p.
- Audio formats: MP3 / M4A / OPUS / FLAC / WAV, bitrate Best / 320k / 192k / 128k.
- Playlists: analyze, show checklist of entries, select all/none, queue selected.
- Queue with progress, speed, ETA, cancel; configurable concurrency (default 2).
- Settings: default folder, default formats, concurrency, theme (System/Light/Dark), cookies-from-browser.

## Non-goals
- No built-in browser / login UI. No DRM content. No scheduling. No installer in v1.

## Approaches considered
- **A. Auto-download yt-dlp + ffmpeg on first run into app data, with "Update yt-dlp" (chosen).**
  Zero setup, stays current as sites change.
- B. Require tools on PATH — simpler but manual setup per machine.
- C. Bundle binaries — large and goes stale.

Engine: yt-dlp (process), ffmpeg for merge/convert. No pure-C# library covers all five sites.

## Decided how
- Tool location: `%LOCALAPPDATA%/LightVideoDownloader/tools` (Windows) / `~/.local/share/LightVideoDownloader/tools` (Linux).
  If found on PATH, PATH copy is used as a fallback.
- yt-dlp from GitHub releases (`yt-dlp.exe` / `yt-dlp_linux`). ffmpeg: Windows from BtbN builds (zip),
  Linux from BtbN builds (tar.xz); on Linux system ffmpeg on PATH is preferred if present.
- Metadata via `yt-dlp -J --flat-playlist`; progress via `--newline --progress-template`.
- Settings JSON in app data folder.

## Left to the builder
Exact control styling, icons, error message wording.
