using LightVideoDownloader.Models;
using LightVideoDownloader.Services;

namespace LightVideoDownloader.Tests;

public class SettingsServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "lvd-tests-" + Guid.NewGuid().ToString("N"));
    private string File_ => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
    }

    [Fact]
    public void MissingFile_GivesDefaults()
    {
        var s = new SettingsService(File_).Current;
        Assert.Equal(2, s.MaxConcurrent);
        Assert.False(string.IsNullOrWhiteSpace(s.DownloadFolder));
        Assert.Equal(AppTheme.System, s.Theme);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var a = new SettingsService(File_);
        a.Current.DownloadFolder = "/some/where";
        a.Current.Kind = MediaKind.Audio;
        a.Current.AudioFormat = AudioFormat.Flac;
        a.Current.MaxConcurrent = 4;
        a.Current.CookiesBrowser = "firefox";
        a.Save();

        var b = new SettingsService(File_).Current;
        Assert.Equal("/some/where", b.DownloadFolder);
        Assert.Equal(MediaKind.Audio, b.Kind);
        Assert.Equal(AudioFormat.Flac, b.AudioFormat);
        Assert.Equal(4, b.MaxConcurrent);
        Assert.Equal("firefox", b.CookiesBrowser);
    }

    [Fact]
    public void CorruptFile_GivesDefaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, "{ not json");
        Assert.Equal(2, new SettingsService(File_).Current.MaxConcurrent);
    }

    [Fact]
    public void OutOfRangeConcurrency_IsClamped()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, """{"MaxConcurrent":99,"DownloadFolder":""}""");
        var s = new SettingsService(File_).Current;
        Assert.Equal(5, s.MaxConcurrent);
        Assert.False(string.IsNullOrWhiteSpace(s.DownloadFolder));
    }

    [Fact]
    public void EnsureFolder_CreatesMissingDirectory()
    {
        var target = Path.Combine(_dir, "a", "b");
        SettingsService.EnsureFolder(target);
        Assert.True(Directory.Exists(target));
    }

    [Fact]
    public void UndefinedEnumValue_FallsBackToDefault()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(File_, """{"Container":9,"Quality":"P720","Theme":42}""");
        var s = new SettingsService(File_).Current;
        Assert.Equal(VideoContainer.Mp4, s.Container);
        Assert.Equal(VideoQuality.P720, s.Quality);
        Assert.Equal(AppTheme.System, s.Theme);
    }

    [Fact]
    public void Save_WhenTargetIsUnwritable_DoesNotThrow()
    {
        // A directory sitting where the file should be makes the write fail on every OS.
        Directory.CreateDirectory(File_);
        var s = new SettingsService(File_);
        var ex = Record.Exception(s.Save);
        Assert.Null(ex);
    }
}
