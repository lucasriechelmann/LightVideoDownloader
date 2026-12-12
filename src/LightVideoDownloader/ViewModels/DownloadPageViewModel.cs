using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightVideoDownloader.Models;
using LightVideoDownloader.Services;

namespace LightVideoDownloader.ViewModels;

public partial class PlaylistEntryViewModel(MediaEntry entry) : ObservableObject
{
    public MediaEntry Entry { get; } = entry;
    public string Title => Entry.Title;
    public string Duration => DurationFormat.Format(Entry.DurationSeconds);

    [ObservableProperty] private bool _isSelected = true;
}

public static class DurationFormat
{
    public static string Format(double? seconds)
    {
        if (seconds is not > 0) return "";
        var t = TimeSpan.FromSeconds(Math.Round(seconds.Value));
        return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
    }
}

public partial class DownloadPageViewModel : ViewModelBase, IPage
{
    private readonly IYtDlpService _ytDlp;
    private readonly ISettingsService _settings;
    private readonly IFolderPicker _folderPicker;
    private bool _loading;

    public DownloadPageViewModel(IYtDlpService ytDlp, ISettingsService settings, DownloadQueue queue,
        IFolderPicker folderPicker)
    {
        _ytDlp = ytDlp;
        _settings = settings;
        _folderPicker = folderPicker;
        Queue = queue;
        LoadFromSettings();
    }

    public DownloadQueue Queue { get; }

    public IReadOnlyList<VideoContainer> VideoContainers { get; } = Enum.GetValues<VideoContainer>();
    public IReadOnlyList<VideoQuality> VideoQualities { get; } = Enum.GetValues<VideoQuality>();
    public IReadOnlyList<AudioFormat> AudioFormats { get; } = Enum.GetValues<AudioFormat>();
    public IReadOnlyList<AudioBitrate> AudioBitrates { get; } = Enum.GetValues<AudioBitrate>();

    public ObservableCollection<PlaylistEntryViewModel> Entries { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnalyzeCommand))]
    private string _url = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasInfo), nameof(IsPlaylist), nameof(InfoSubtitle))]
    [NotifyCanExecuteChangedFor(nameof(DownloadCommand))]
    private MediaInfo? _info;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAudio))]
    private bool _isVideo = true;

    [ObservableProperty] private VideoContainer _selectedContainer;
    [ObservableProperty] private VideoQuality _selectedQuality;
    [ObservableProperty] private AudioFormat _selectedAudioFormat;
    [ObservableProperty] private AudioBitrate _selectedBitrate;
    [ObservableProperty] private string _downloadFolder = "";

    public bool IsAudio
    {
        get => !IsVideo;
        set => IsVideo = !value;
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool HasInfo => Info is not null;
    public bool IsPlaylist => Info?.IsPlaylist == true;

    public string InfoSubtitle => Info switch
    {
        null => "",
        { IsPlaylist: true } i => Join(i.Uploader, $"Playlist · {Entries.Count} videos"),
        var i => Join(i.Uploader, DurationFormat.Format(i.DurationSeconds)),
    };

    public string SelectionSummary => $"{Entries.Count(e => e.IsSelected)} of {Entries.Count} selected";

    public void OnNavigatedTo() => LoadFromSettings();

    private void LoadFromSettings()
    {
        _loading = true;
        var s = _settings.Current;
        IsVideo = s.Kind == MediaKind.Video;
        SelectedContainer = s.Container;
        SelectedQuality = s.Quality;
        SelectedAudioFormat = s.AudioFormat;
        SelectedBitrate = s.Bitrate;
        DownloadFolder = s.DownloadFolder;
        _loading = false;
    }

    // Every choice on this page is remembered as the new default.
    partial void OnIsVideoChanged(bool value) => Remember(s => s.Kind = value ? MediaKind.Video : MediaKind.Audio);
    partial void OnSelectedContainerChanged(VideoContainer value) => Remember(s => s.Container = value);
    partial void OnSelectedQualityChanged(VideoQuality value) => Remember(s => s.Quality = value);
    partial void OnSelectedAudioFormatChanged(AudioFormat value) => Remember(s => s.AudioFormat = value);
    partial void OnSelectedBitrateChanged(AudioBitrate value) => Remember(s => s.Bitrate = value);
    partial void OnDownloadFolderChanged(string value) => Remember(s => s.DownloadFolder = value);

    private void Remember(Action<AppSettings> apply)
    {
        if (_loading) return;
        apply(_settings.Current);
        _settings.Save();
    }

    private bool CanAnalyze() => !string.IsNullOrWhiteSpace(Url);

    [RelayCommand(CanExecute = nameof(CanAnalyze))]
    private async Task AnalyzeAsync()
    {
        ErrorMessage = null;
        Info = null;
        ClearEntries();
        try
        {
            var info = await _ytDlp.AnalyzeAsync(Url.Trim(), default);

            // A channel link lists tabs (Videos, Shorts…) rather than videos: open the first tab (Videos).
            if (info.Entries.Count == 0 && info.NestedPlaylists.Count > 0)
                info = await _ytDlp.AnalyzeAsync(info.NestedPlaylists[0], default);

            foreach (var e in info.Entries)
            {
                var vm = new PlaylistEntryViewModel(e);
                vm.PropertyChanged += OnEntryChanged;
                Entries.Add(vm);
            }
            Info = info;
            if (info.Entries.Count == 0)
                ErrorMessage = "Nothing downloadable was found at this link.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        OnPropertyChanged(nameof(SelectionSummary));
        DownloadCommand.NotifyCanExecuteChanged();
    }

    private void ClearEntries()
    {
        foreach (var e in Entries) e.PropertyChanged -= OnEntryChanged;
        Entries.Clear();
    }

    private void OnEntryChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PlaylistEntryViewModel.IsSelected)) return;
        OnPropertyChanged(nameof(SelectionSummary));
        DownloadCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void SelectAll() => SetAll(true);

    [RelayCommand]
    private void SelectNone() => SetAll(false);

    private void SetAll(bool value)
    {
        foreach (var e in Entries) e.IsSelected = value;
    }

    [RelayCommand]
    private async Task BrowseFolderAsync()
    {
        var picked = await _folderPicker.PickFolderAsync(DownloadFolder);
        if (!string.IsNullOrEmpty(picked)) DownloadFolder = picked;
    }

    private bool CanDownload() => HasInfo && Entries.Any(e => e.IsSelected);

    [RelayCommand(CanExecute = nameof(CanDownload))]
    private void Download()
    {
        var options = new DownloadOptions(
            IsVideo ? MediaKind.Video : MediaKind.Audio,
            SelectedContainer, SelectedQuality, SelectedAudioFormat, SelectedBitrate,
            DownloadFolder, _settings.Current.CookiesBrowser);

        foreach (var e in Entries.Where(e => e.IsSelected))
        {
            Queue.Enqueue(new DownloadItemViewModel(e.Entry.Url, e.Entry.Title,
                e.Entry.ThumbnailUrl ?? Info?.ThumbnailUrl, options));
        }
    }

    [RelayCommand]
    private void ClearFinished() => Queue.ClearFinished();

    private static string Join(params string?[] parts) =>
        string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));
}
