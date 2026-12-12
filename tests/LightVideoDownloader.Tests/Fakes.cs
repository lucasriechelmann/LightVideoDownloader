using LightVideoDownloader.Models;
using LightVideoDownloader.Services;

namespace LightVideoDownloader.Tests;

internal sealed class FakeSettings : ISettingsService
{
    public AppSettings Current { get; } = new() { DownloadFolder = Path.GetTempPath() };
    public int SaveCount { get; private set; }
    public void Save() => SaveCount++;
}

internal sealed class FakeFolderPicker(string? result) : IFolderPicker
{
    public Task<string?> PickFolderAsync(string? startFolder) => Task.FromResult(result);
}

internal sealed class FakeYtDlp : IYtDlpService
{
    private int _running;
    public int MaxObserved;
    public MediaInfo? AnalyzeResult;
    public Dictionary<string, MediaInfo> AnalyzeByUrl = [];
    public Func<string, Exception?> FailFor = _ => null;
    public TimeSpan Delay = TimeSpan.FromMilliseconds(40);
    public readonly List<(string Url, DownloadOptions Options)> Downloads = [];

    public Task<MediaInfo> AnalyzeAsync(string url, CancellationToken ct) =>
        Task.FromResult(AnalyzeByUrl.GetValueOrDefault(url) ?? AnalyzeResult ?? throw new InvalidOperationException("no result"));

    public async Task DownloadAsync(string url, DownloadOptions options, IProgress<DownloadProgress> progress,
        IProgress<string> status, CancellationToken ct)
    {
        lock (Downloads) Downloads.Add((url, options));
        var now = Interlocked.Increment(ref _running);
        lock (Downloads) MaxObserved = Math.Max(MaxObserved, now);
        try
        {
            progress.Report(new DownloadProgress(50, "1MiB/s", "00:01"));
            await Task.Delay(Delay, ct);
            if (FailFor(url) is { } ex) throw ex;
        }
        finally
        {
            Interlocked.Decrement(ref _running);
        }
    }
}
