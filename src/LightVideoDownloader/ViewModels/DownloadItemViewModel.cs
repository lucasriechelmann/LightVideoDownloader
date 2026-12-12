using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LightVideoDownloader.Models;
using LightVideoDownloader.Services;

namespace LightVideoDownloader.ViewModels;

public enum DownloadState { Queued, Downloading, Completed, Failed, Canceled }

/// <summary>One card in the download queue.</summary>
public partial class DownloadItemViewModel : ViewModelBase
{
    private readonly CancellationTokenSource _cts = new();

    public DownloadItemViewModel(string url, string title, string? thumbnailUrl, DownloadOptions options)
    {
        Url = url;
        Title = title;
        ThumbnailUrl = thumbnailUrl;
        Options = options;
    }

    public string Url { get; }
    public string Title { get; }
    public string? ThumbnailUrl { get; }
    public DownloadOptions Options { get; }
    public CancellationToken Token => _cts.Token;

    public string FormatLabel => Options.Kind == MediaKind.Video
        ? $"{FormatNames.Display(Options.Container)} · {FormatNames.Display(Options.Quality)}"
        : $"{FormatNames.Display(Options.AudioFormat)} · {FormatNames.Display(Options.Bitrate)}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFinished), nameof(IsActive), nameof(StatusText), nameof(IsIndeterminate),
        nameof(CanOpenFolder))]
    [NotifyCanExecuteChangedFor(nameof(CancelCommand))]
    private DownloadState _state = DownloadState.Queued;

    [ObservableProperty] private double _percent;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private string? _speed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private string? _eta;

    /// <summary>Post-processing phase reported by yt-dlp (merging, converting).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(IsIndeterminate))]
    private string? _phase;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private string? _errorMessage;

    public bool IsFinished => State is DownloadState.Completed or DownloadState.Failed or DownloadState.Canceled;
    public bool IsActive => !IsFinished;
    public bool CanOpenFolder => State == DownloadState.Completed;
    public bool IsIndeterminate => State == DownloadState.Downloading && Phase is not null;

    public string StatusText => State switch
    {
        DownloadState.Queued => "Waiting…",
        DownloadState.Downloading when Phase is not null => Phase,
        DownloadState.Downloading => $"{Percent:0.#}%" + (Speed is null ? "" : $" · {Speed}") +
                                     (Eta is null ? "" : $" · {Eta} left"),
        DownloadState.Completed => "Completed",
        DownloadState.Canceled => "Canceled",
        _ => "Failed: " + ErrorMessage,
    };

    partial void OnPercentChanged(double value) => OnPropertyChanged(nameof(StatusText));

    [RelayCommand(CanExecute = nameof(IsActive))]
    private void Cancel()
    {
        if (State == DownloadState.Queued)
            State = DownloadState.Canceled;
        _cts.Cancel();
    }

    [RelayCommand]
    private void OpenFolder() => ShellLauncher.OpenFolder(Options.OutputFolder);

    internal void ApplyProgress(DownloadProgress p)
    {
        if (IsFinished) return; // late progress callbacks must not overwrite the final state
        Phase = null;
        Percent = p.Percent;
        Speed = p.Speed;
        Eta = p.Eta;
    }

    internal void ApplyPhase(string phase)
    {
        if (!IsFinished) Phase = phase;
    }
}
