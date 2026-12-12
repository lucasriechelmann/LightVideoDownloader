using LightVideoDownloader.Models;
using LightVideoDownloader.Services;
using LightVideoDownloader.ViewModels;

namespace LightVideoDownloader.Tests;

public class DownloadPageViewModelTests
{
    private static MediaInfo Playlist() => new("My List", true, null, null, "Chan",
    [
        new MediaEntry("1", "One", "https://y/1", 10, null),
        new MediaEntry("2", "Two", "https://y/2", 20, null),
        new MediaEntry("3", "Three", "https://y/3", 30, null),
    ]);

    private static (DownloadPageViewModel Vm, FakeYtDlp Yt, FakeSettings Settings) Create(MediaInfo info)
    {
        var yt = new FakeYtDlp { AnalyzeResult = info, Delay = TimeSpan.Zero };
        var settings = new FakeSettings();
        var vm = new DownloadPageViewModel(yt, settings, new DownloadQueue(yt, settings), new FakeFolderPicker("/picked"));
        return (vm, yt, settings);
    }

    [Fact]
    public async Task AnalyzePlaylist_ListsAllEntriesSelected()
    {
        var (vm, _, _) = Create(Playlist());
        vm.Url = "https://y/playlist";
        await vm.AnalyzeCommand.ExecuteAsync(null);

        Assert.True(vm.IsPlaylist);
        Assert.Equal(3, vm.Entries.Count);
        Assert.All(vm.Entries, e => Assert.True(e.IsSelected));
        Assert.Equal("3 of 3 selected", vm.SelectionSummary);
    }

    [Fact]
    public async Task SelectNone_DisablesDownload()
    {
        var (vm, yt, _) = Create(Playlist());
        vm.Url = "https://y/playlist";
        await vm.AnalyzeCommand.ExecuteAsync(null);
        vm.SelectNoneCommand.Execute(null);

        Assert.False(vm.DownloadCommand.CanExecute(null));
        Assert.Empty(yt.Downloads);
    }

    [Fact]
    public async Task Download_EnqueuesOnlySelectedEntries_WithAudioOptions()
    {
        var (vm, _, settings) = Create(Playlist());
        vm.Url = "https://y/playlist";
        await vm.AnalyzeCommand.ExecuteAsync(null);
        vm.Entries[1].IsSelected = false;
        vm.IsAudio = true;
        vm.SelectedAudioFormat = AudioFormat.Opus;
        vm.SelectedBitrate = AudioBitrate.K128;

        vm.DownloadCommand.Execute(null);

        Assert.Equal(["https://y/1", "https://y/3"], vm.Queue.Items.Select(i => i.Url));
        var o = vm.Queue.Items[0].Options;
        Assert.Equal(MediaKind.Audio, o.Kind);
        Assert.Equal(AudioFormat.Opus, o.AudioFormat);
        Assert.Equal(AudioBitrate.K128, o.Bitrate);
        // choices are remembered as the new defaults
        Assert.Equal(MediaKind.Audio, settings.Current.Kind);
        Assert.Equal(AudioFormat.Opus, settings.Current.AudioFormat);
        Assert.True(settings.SaveCount > 0);
    }

    [Fact]
    public async Task AnalyzeFailure_ShowsError()
    {
        var yt = new FakeYtDlp(); // AnalyzeResult null => throws
        var settings = new FakeSettings();
        var vm = new DownloadPageViewModel(yt, settings, new DownloadQueue(yt, settings), new FakeFolderPicker(null));
        vm.Url = "https://bad";
        await vm.AnalyzeCommand.ExecuteAsync(null);

        Assert.Equal("no result", vm.ErrorMessage);
        Assert.False(vm.HasInfo);
    }

    [Fact]
    public async Task BrowseFolder_UpdatesFolderAndSettings()
    {
        var (vm, _, settings) = Create(Playlist());
        await vm.BrowseFolderCommand.ExecuteAsync(null);
        Assert.Equal("/picked", vm.DownloadFolder);
        Assert.Equal("/picked", settings.Current.DownloadFolder);
    }

    [Fact]
    public void Analyze_DisabledForEmptyUrl()
    {
        var (vm, _, _) = Create(Playlist());
        vm.Url = "   ";
        Assert.False(vm.AnalyzeCommand.CanExecute(null));
    }

    [Fact]
    public async Task ChannelLink_ExpandsFirstTab()
    {
        var channel = new MediaInfo("Chan", true, null, null, "Chan", [], ["https://y/@chan/videos", "https://y/@chan/shorts"]);
        var (vm, yt, _) = Create(Playlist());
        yt.AnalyzeByUrl["https://y/@chan"] = channel;
        vm.Url = "https://y/@chan";
        await vm.AnalyzeCommand.ExecuteAsync(null);

        Assert.Null(vm.ErrorMessage);
        Assert.Equal(3, vm.Entries.Count); // "videos" tab falls through to Playlist()
    }
}
