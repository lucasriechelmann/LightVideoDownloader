# LightVideoDownloader Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A cross-platform (Windows/Linux) Avalonia desktop app that downloads videos, audio and playlists from YouTube, Facebook, Instagram, TikTok and X via yt-dlp.

**Architecture:** Pure, unit-tested core (argument building, progress/metadata parsing, settings) behind small service interfaces; process-level services wrap yt-dlp/ffmpeg, which `ToolManager` downloads on first run. ViewModels use CommunityToolkit.Mvvm source generators and are wired with Microsoft.Extensions.DependencyInjection. Views use FluentAvalonia (NavigationView, InfoBar, SettingsExpander) for a Windows 11 look, with Mica on Windows 11 and a solid fallback elsewhere.

**Tech Stack:** .NET 10, Avalonia 12.2.1, FluentAvaloniaUI 3.1.0, CommunityToolkit.Mvvm 8.4.2, Microsoft.Extensions.DependencyInjection, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-12-video-downloader-design.md`

## Global Constraints
- Target `net10.0`; must build and run on Windows and Linux (no Windows-only APIs outside `OperatingSystem.IsWindows()` guards).
- No logic in view code-behind beyond window wiring.
- Video: MP4/MKV/WEBM × Best/2160p/1440p/1080p/720p/480p/360p. Audio: MP3/M4A/OPUS/FLAC/WAV × Best/320k/192k/128k.
- Concurrency default 2, range 1–5. Theme System/Light/Dark.
- Tools dir: `<LocalApplicationData>/LightVideoDownloader/tools`; settings: `<LocalApplicationData>/LightVideoDownloader/settings.json`.
- yt-dlp assets: `yt-dlp.exe` (Windows), `yt-dlp_linux` (Linux x64), `yt-dlp_linux_aarch64` (Linux arm64) from `https://github.com/yt-dlp/yt-dlp/releases/latest/download/`.
- ffmpeg: Windows `ffmpeg-master-latest-win64-gpl.zip`, Linux `ffmpeg-master-latest-linux64-gpl.tar.xz` / `linuxarm64` from `https://github.com/BtbN/FFmpeg-Builds/releases/latest/download/`; prefer ffmpeg on PATH if present.
- No commits without user's say-so (repo is initialized but commits are left to the user).

## Review Focus
- Filenames with characters illegal on Windows (`<>:"/\|?*`) — yt-dlp `--windows-filenames` always passed; test in Task 2.
- Playlist with private/deleted entries (null title/url) — parser skips them, not crash; test in Task 2.
- Download folder that no longer exists — created before download; test in Task 3 (`EnsureFolder`).
- Corrupt/missing settings.json — defaults returned; test in Task 3.
- Progress lines that are not progress (warnings, `[Merger]`) — parser returns null; test in Task 2.

---

### Task 1: Scaffold solution

**Files:**
- Create: `LightVideoDownloader.slnx`, `src/LightVideoDownloader/LightVideoDownloader.csproj`, `tests/LightVideoDownloader.Tests/LightVideoDownloader.Tests.csproj`, `.gitignore`, `README.md`

- [ ] **Step 1:** `git init`; `dotnet new avalonia.mvvm -o src/LightVideoDownloader`; `dotnet new xunit -o tests/LightVideoDownloader.Tests`; `dotnet new sln`; add both; test project references app project.
- [ ] **Step 2:** Add packages: FluentAvaloniaUI 3.1.0, Microsoft.Extensions.DependencyInjection; ensure CommunityToolkit.Mvvm 8.4.2 and Avalonia 12.2.1.
- [ ] **Step 3:** Run `dotnet build` — Expected: Build succeeded.

### Task 2: Core models and parsers

**Files:**
- Create: `src/.../Models/DownloadOptions.cs`, `Models/MediaInfo.cs`, `Models/DownloadProgress.cs`, `Services/YtDlpArguments.cs`, `Services/ProgressParser.cs`, `Services/MetadataParser.cs`
- Test: `tests/.../YtDlpArgumentsTests.cs`, `ProgressParserTests.cs`, `MetadataParserTests.cs`

**Interfaces (Produces):**
- `enum MediaKind { Video, Audio }`, `enum VideoContainer { Mp4, Mkv, Webm }`, `enum VideoQuality { Best, P2160, P1440, P1080, P720, P480, P360 }`, `enum AudioFormat { Mp3, M4a, Opus, Flac, Wav }`, `enum AudioBitrate { Best, K320, K192, K128 }`
- `record DownloadOptions(MediaKind Kind, VideoContainer Container, VideoQuality Quality, AudioFormat AudioFormat, AudioBitrate Bitrate, string OutputFolder, string? CookiesBrowser)`
- `record MediaEntry(string Id, string Title, string Url, double? DurationSeconds, string? ThumbnailUrl)`; `record MediaInfo(string Title, bool IsPlaylist, string? ThumbnailUrl, double? DurationSeconds, string? Uploader, IReadOnlyList<MediaEntry> Entries)`
- `record DownloadProgress(double Percent, string? Speed, string? Eta)`
- `static IReadOnlyList<string> YtDlpArguments.ForDownload(string url, DownloadOptions o, string? ffmpegDir)`; `static IReadOnlyList<string> YtDlpArguments.ForAnalyze(string url, string? cookiesBrowser)`
- `static DownloadProgress? ProgressParser.Parse(string line)` — template line `LVD|<percent>|<speed>|<eta>`
- `static MediaInfo MetadataParser.Parse(string json, string sourceUrl)`

- [ ] **Step 1: Write failing tests**
  - Video MP4 1080p → contains `-f`, `bv*[height<=1080]+ba/b[height<=1080]`, `--merge-output-format`, `mp4`, `--windows-filenames`, `--newline`, `--no-playlist` absent, `-P`, folder, `-o`, `%(title)s [%(id)s].%(ext)s`; Best → `bv*+ba/b`.
  - MP4 container also adds `-S`, `vcodec:h264,acodec:m4a` (plays everywhere).
  - Audio MP3 192k → `-x`, `--audio-format`, `mp3`, `--audio-quality`, `192K`; Best → `--audio-quality`, `0`.
  - ffmpegDir non-null → `--ffmpeg-location`, dir. Cookies "firefox" → `--cookies-from-browser`, `firefox`.
  - Playlist output template: `-o` value `%(playlist_title|)s/%(title)s [%(id)s].%(ext)s` is NOT used; entries are queued individually, so `--no-playlist` IS passed on download.
  - ForAnalyze → `-J`, `--flat-playlist`, `--no-warnings`, url.
  - ProgressParser: `LVD| 45.3%|2.10MiB/s|00:12` → (45.3,"2.10MiB/s","00:12"); `[Merger] Merging...` → null; `LVD|N/A|N/A|N/A` → (0,null,null).
  - MetadataParser: single video JSON → IsPlaylist false, 1 entry using sourceUrl; playlist JSON with `_type: "playlist"` and 3 entries where one has `title:"[Private video]"` and null url → 2 entries; entry without `url` but with `id` and `ie_key:"Youtube"` → url `https://www.youtube.com/watch?v=<id>`.
- [ ] **Step 2:** `dotnet test` — Expected: FAIL (types missing).
- [ ] **Step 3:** Implement with `System.Text.Json` `JsonDocument`.
- [ ] **Step 4:** `dotnet test` — Expected: PASS.

### Task 3: Settings and paths

**Files:**
- Create: `Models/AppSettings.cs`, `Services/AppPaths.cs`, `Services/ISettingsService.cs`, `Services/SettingsService.cs`
- Test: `tests/.../SettingsServiceTests.cs`

**Interfaces (Produces):**
- `class AppSettings { string DownloadFolder; MediaKind Kind; VideoContainer Container; VideoQuality Quality; AudioFormat AudioFormat; AudioBitrate Bitrate; int MaxConcurrent = 2; AppTheme Theme = System; string? CookiesBrowser }`, `enum AppTheme { System, Light, Dark }`
- `static class AppPaths { string DataDir; string ToolsDir; string SettingsFile; string DefaultDownloadFolder }` (Videos folder, fallback `~/Videos`, fallback home)
- `interface ISettingsService { AppSettings Current { get; } void Save(); static void EnsureFolder(string) }` — implemented as `SettingsService(string filePath)`.

- [ ] **Step 1: Failing tests:** missing file → defaults (MaxConcurrent 2, DownloadFolder non-empty); save then new instance loads same values; garbage JSON → defaults; MaxConcurrent 99 on disk → clamped to 5; `EnsureFolder` on non-existent temp path creates it.
- [ ] **Step 2:** run → FAIL. **Step 3:** implement (JSON with `JsonStringEnumConverter`). **Step 4:** run → PASS.

### Task 4: Tool manager and yt-dlp runner

**Files:**
- Create: `Services/IToolManager.cs`, `Services/ToolManager.cs`, `Services/IYtDlpService.cs`, `Services/YtDlpService.cs`
- Test: `tests/.../ToolManagerTests.cs` (asset-name selection only)

**Interfaces (Produces):**
- `interface IToolManager { string? YtDlpPath { get; } string? FfmpegDir { get; } bool IsReady { get; } Task EnsureToolsAsync(IProgress<string> status, CancellationToken ct); Task<string> UpdateYtDlpAsync(CancellationToken ct); }`
- `static string ToolManager.YtDlpAssetName(OSPlatform-ish: bool isWindows, Architecture arch)`, `static string? ToolManager.FfmpegAssetName(bool isWindows, Architecture arch)`
- `interface IYtDlpService { Task<MediaInfo> AnalyzeAsync(string url, CancellationToken ct); Task DownloadAsync(string url, DownloadOptions o, IProgress<DownloadProgress> progress, IProgress<string> status, CancellationToken ct); }`

- [ ] **Step 1: Failing tests:** (true, X64) → `yt-dlp.exe`; (false, X64) → `yt-dlp_linux`; (false, Arm64) → `yt-dlp_linux_aarch64`; ffmpeg (true,X64) → `ffmpeg-master-latest-win64-gpl.zip`; (false,X64) → `ffmpeg-master-latest-linux64-gpl.tar.xz`.
- [ ] **Step 2:** run → FAIL. **Step 3:** implement. Downloads via `HttpClient` to temp then move; Windows zip via `ZipFile`, Linux tar.xz via `tar -xf` process; extract `ffmpeg`/`ffprobe` from `*/bin/`; `chmod +x` via `File.SetUnixFileMode` on Linux. `UpdateYtDlpAsync` runs `yt-dlp -U`. `YtDlpService` uses `Process` with `ArgumentList`, UTF-8 stdout/stderr, `--progress-template download:LVD|%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s`, kills process tree on cancel, throws `InvalidOperationException` with last stderr `ERROR:` line on non-zero exit. **Step 4:** run → PASS.

### Task 5: ViewModels

**Files:**
- Create: `ViewModels/MainWindowViewModel.cs`, `DownloadPageViewModel.cs`, `PlaylistEntryViewModel.cs`, `DownloadItemViewModel.cs`, `SettingsPageViewModel.cs`, `Services/DownloadQueue.cs`, `Services/IFolderPicker.cs`, `Services/FolderPicker.cs`
- Test: `tests/.../DownloadQueueTests.cs`, `DownloadPageViewModelTests.cs`

**Interfaces (Produces):**
- `DownloadItemViewModel : ObservableObject` — `Title, ThumbnailUrl, Url, Percent, Speed, Eta, Status (enum DownloadState { Queued, Downloading, Completed, Failed, Canceled }), ErrorMessage, CancelCommand, OpenFolderCommand`.
- `DownloadQueue(IYtDlpService, ISettingsService)` — `ObservableCollection<DownloadItemViewModel> Items`, `void Enqueue(DownloadItemViewModel item, DownloadOptions o)`, concurrency via `SemaphoreSlim` sized from settings at start of each item (`SetMaxConcurrent(int)`).
- `DownloadPageViewModel` — `Url`, `AnalyzeCommand` (async, CanExecute when Url non-empty and not busy), `Info`, `Entries: ObservableCollection<PlaylistEntryViewModel{IsSelected,Title,Duration}>`, `SelectAll/SelectNoneCommand`, `IsVideo/IsAudio`, option collections + selected values (initialized from settings), `DownloadFolder`, `BrowseFolderCommand`, `DownloadCommand` (enqueues selected entries; single video → one), `ErrorMessage`, `ToolsStatus`.
- `SettingsPageViewModel` — mirrors AppSettings, saves on change, `UpdateYtDlpCommand`, applies theme via `Application.Current.RequestedThemeVariant`.

- [ ] **Step 1: Failing tests** with fake `IYtDlpService`: queue with max 2 and 3 items never runs >2 concurrently and all end Completed; fake throwing → Failed with message; cancel → Canceled. ViewModel: analyze playlist of 3 → 3 entries selected; SelectNone then Download → nothing enqueued; Download for audio uses settings bitrate.
- [ ] **Step 2:** run → FAIL. **Step 3:** implement (`[ObservableProperty]`, `[RelayCommand]`). **Step 4:** run → PASS.

### Task 6: Views and app wiring

**Files:**
- Modify: `App.axaml(.cs)`, `Program.cs`, `Views/MainWindow.axaml(.cs)`
- Create: `Views/DownloadPage.axaml(.cs)`, `Views/SettingsPage.axaml(.cs)`, `Converters/*`

- [ ] **Step 1:** `App.axaml` uses `sty:FluentAvaloniaTheme`; DI container in `App.OnFrameworkInitializationCompleted`; `ViewLocator` maps VM→View.
- [ ] **Step 2:** MainWindow: `TransparencyLevelHint="Mica AcrylicBlur None"`, extended client area title bar, FluentAvalonia `NavigationView` (Download, Settings footer). On startup runs `EnsureToolsAsync` with an InfoBar showing status.
- [ ] **Step 3:** DownloadPage: URL card + Analyze; preview card (thumbnail via async image loader, title, uploader, duration); playlist list with checkboxes; options card with Video/Audio segmented toggle and ComboBoxes; folder row; Download button; queue list of item cards with ProgressBar, speed/ETA, Cancel/Open folder.
- [ ] **Step 4:** SettingsPage: `SettingsExpander` rows for folder, defaults, concurrency (NumericUpDown 1–5), theme, cookies browser (None/chrome/edge/firefox/brave/chromium/opera/vivaldi), yt-dlp update.
- [ ] **Step 5:** `dotnet build` → succeeded, `dotnet test` → all pass; run app, verify window shows, tools download, analyze + download a short public video in MP4 and MP3.
