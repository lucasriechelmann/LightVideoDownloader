using LightVideoDownloader.Models;
using LightVideoDownloader.Services;
using LightVideoDownloader.ViewModels;

namespace LightVideoDownloader.Tests;

public class DownloadQueueTests
{
    private static readonly DownloadOptions Opts =
        new(MediaKind.Video, VideoContainer.Mp4, VideoQuality.Best, AudioFormat.Mp3, AudioBitrate.Best, "/out", null);

    private static DownloadItemViewModel Item(string url) => new(url, url, null, Opts);

    private static async Task WaitUntil(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            if (DateTime.UtcNow > deadline) throw new TimeoutException();
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task RespectsMaxConcurrent_AndCompletesAll()
    {
        var yt = new FakeYtDlp();
        var settings = new FakeSettings();
        settings.Current.MaxConcurrent = 2;
        var q = new DownloadQueue(yt, settings);

        var items = new[] { Item("a"), Item("b"), Item("c"), Item("d") };
        foreach (var i in items) q.Enqueue(i);

        await WaitUntil(() => items.All(i => i.State == DownloadState.Completed));
        Assert.Equal(2, yt.MaxObserved);
        Assert.All(items, i => Assert.Equal(100, i.Percent));
        Assert.Equal(4, q.Items.Count);
    }

    [Fact]
    public async Task Failure_IsReportedOnItem()
    {
        var yt = new FakeYtDlp { FailFor = u => u == "bad" ? new InvalidOperationException("Video unavailable") : null };
        var q = new DownloadQueue(yt, new FakeSettings());
        var bad = Item("bad");
        var good = Item("good");
        q.Enqueue(bad);
        q.Enqueue(good);

        await WaitUntil(() => bad.IsFinished && good.IsFinished);
        Assert.Equal(DownloadState.Failed, bad.State);
        Assert.Equal("Video unavailable", bad.ErrorMessage);
        Assert.Equal(DownloadState.Completed, good.State);
    }

    [Fact]
    public async Task Cancel_RunningAndQueued()
    {
        var yt = new FakeYtDlp { Delay = TimeSpan.FromSeconds(10) };
        var settings = new FakeSettings();
        settings.Current.MaxConcurrent = 1;
        var q = new DownloadQueue(yt, settings);
        var running = Item("r");
        var queued = Item("q");
        q.Enqueue(running);
        q.Enqueue(queued);

        await WaitUntil(() => running.State == DownloadState.Downloading);
        queued.CancelCommand.Execute(null);
        running.CancelCommand.Execute(null);

        await WaitUntil(() => running.IsFinished && queued.IsFinished);
        Assert.Equal(DownloadState.Canceled, running.State);
        Assert.Equal(DownloadState.Canceled, queued.State);
        Assert.Single(yt.Downloads); // queued item never started
    }

    [Fact]
    public async Task ClearFinished_RemovesOnlyFinished()
    {
        var yt = new FakeYtDlp { Delay = TimeSpan.FromSeconds(10) };
        var settings = new FakeSettings();
        settings.Current.MaxConcurrent = 1;
        var q = new DownloadQueue(yt, settings);
        var a = Item("a");
        var b = Item("b");
        q.Enqueue(a);
        q.Enqueue(b);
        await WaitUntil(() => a.State == DownloadState.Downloading);
        b.CancelCommand.Execute(null);

        q.ClearFinished();
        Assert.Equal([a], q.Items);
        a.CancelCommand.Execute(null);
    }
}
