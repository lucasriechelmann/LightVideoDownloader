using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightVideoDownloader.Models;
using LightVideoDownloader.Services;

namespace LightVideoDownloader.ViewModels;

public partial class SettingsPageViewModel : ViewModelBase, IPage
{
    public const string NoCookies = "None";

    private readonly ISettingsService _settings;
    private readonly IToolManager _tools;
    private readonly IFolderPicker _folderPicker;
    private readonly IThemeService _themeService;
    private bool _loading;

    public SettingsPageViewModel(ISettingsService settings, IToolManager tools, IFolderPicker folderPicker,
        IThemeService theme)
    {
        _settings = settings;
        _tools = tools;
        _folderPicker = folderPicker;
        _themeService = theme;
        Load();
    }

    public IReadOnlyList<VideoContainer> VideoContainers { get; } = Enum.GetValues<VideoContainer>();
    public IReadOnlyList<VideoQuality> VideoQualities { get; } = Enum.GetValues<VideoQuality>();
    public IReadOnlyList<AudioFormat> AudioFormats { get; } = Enum.GetValues<AudioFormat>();
    public IReadOnlyList<AudioBitrate> AudioBitrates { get; } = Enum.GetValues<AudioBitrate>();
    public IReadOnlyList<AppTheme> Themes { get; } = Enum.GetValues<AppTheme>();

    /// <summary>Browsers yt-dlp can read cookies from.</summary>
    public IReadOnlyList<string> CookieBrowsers { get; } =
        [NoCookies, "chrome", "edge", "firefox", "brave", "chromium", "opera", "vivaldi"];

    public int MinConcurrent => AppSettings.MinConcurrent;
    public int MaxConcurrentLimit => AppSettings.MaxConcurrentLimit;

    [ObservableProperty] private string _downloadFolder = "";
    [ObservableProperty] private VideoContainer _container;
    [ObservableProperty] private VideoQuality _quality;
    [ObservableProperty] private AudioFormat _audioFormat;
    [ObservableProperty] private AudioBitrate _bitrate;
    [ObservableProperty] private decimal _maxConcurrent;
    [ObservableProperty] private AppTheme _theme;
    [ObservableProperty] private string _cookiesBrowser = NoCookies;
    [ObservableProperty] private string? _updateOutput;

    public string ToolsLocation => _tools.IsBundled ? AppPaths.BundledToolsDir : AppPaths.ToolsDir;
    public bool CanUpdateYtDlp => _tools.CanUpdateYtDlp;
    public bool IsStoreEdition => _tools.IsBundled;
    public string YtDlpLocation => _tools.YtDlpPath ?? "Not installed";
    public string FfmpegLocation => _tools.FfmpegDir ?? "Not installed";
    public string DenoLocation => _tools.DenoPath ?? "Not installed";

    public void OnNavigatedTo()
    {
        Load();
        OnPropertyChanged(nameof(YtDlpLocation));
        OnPropertyChanged(nameof(FfmpegLocation));
        OnPropertyChanged(nameof(DenoLocation));
    }

    private void Load()
    {
        _loading = true;
        var s = _settings.Current;
        DownloadFolder = s.DownloadFolder;
        Container = s.Container;
        Quality = s.Quality;
        AudioFormat = s.AudioFormat;
        Bitrate = s.Bitrate;
        MaxConcurrent = s.MaxConcurrent;
        Theme = s.Theme;
        CookiesBrowser = s.CookiesBrowser ?? NoCookies;
        _loading = false;
    }

    partial void OnDownloadFolderChanged(string value) => Save(s => s.DownloadFolder = value);
    partial void OnContainerChanged(VideoContainer value) => Save(s => s.Container = value);
    partial void OnQualityChanged(VideoQuality value) => Save(s => s.Quality = value);
    partial void OnAudioFormatChanged(AudioFormat value) => Save(s => s.AudioFormat = value);
    partial void OnBitrateChanged(AudioBitrate value) => Save(s => s.Bitrate = value);

    partial void OnMaxConcurrentChanged(decimal value) => Save(s =>
        s.MaxConcurrent = Math.Clamp((int)value, AppSettings.MinConcurrent, AppSettings.MaxConcurrentLimit));

    partial void OnCookiesBrowserChanged(string value) =>
        Save(s => s.CookiesBrowser = value == NoCookies ? null : value);

    partial void OnThemeChanged(AppTheme value)
    {
        Save(s => s.Theme = value);
        _themeService.Apply(value);
    }

    private void Save(Action<AppSettings> apply)
    {
        if (_loading) return;
        apply(_settings.Current);
        _settings.Save();
    }

    [RelayCommand]
    private async Task BrowseFolderAsync()
    {
        var picked = await _folderPicker.PickFolderAsync(DownloadFolder);
        if (!string.IsNullOrEmpty(picked)) DownloadFolder = picked;
    }

    [RelayCommand]
    private void OpenFolder() => ShellLauncher.OpenFolder(DownloadFolder);

    [RelayCommand]
    private async Task UpdateYtDlpAsync()
    {
        UpdateOutput = "Checking for updates…";
        try
        {
            UpdateOutput = await _tools.UpdateYtDlpAsync(default);
        }
        catch (Exception ex)
        {
            UpdateOutput = ex.Message;
        }
    }
}
