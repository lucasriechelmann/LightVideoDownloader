using LightVideoDownloader.Models;
using LightVideoDownloader.Services;

namespace LightVideoDownloader.Tests;

public class YtDlpArgumentsTests
{
    private static DownloadOptions Video(VideoContainer c = VideoContainer.Mp4, VideoQuality q = VideoQuality.P1080) =>
        new(MediaKind.Video, c, q, AudioFormat.Mp3, AudioBitrate.Best, "/out", null);

    private static DownloadOptions Audio(AudioFormat f = AudioFormat.Mp3, AudioBitrate b = AudioBitrate.K192) =>
        new(MediaKind.Audio, VideoContainer.Mp4, VideoQuality.Best, f, b, "/out", null);

    private static string ValueAfter(IReadOnlyList<string> args, string flag) => args[args.ToList().IndexOf(flag) + 1];

    [Fact]
    public void Video1080Mp4_LimitsHeightAndMerges()
    {
        var a = YtDlpArguments.ForDownload("https://x/v", Video(), null);
        // "?" keeps formats with unknown height (Facebook/Instagram/X); final "/b" is a last resort.
        Assert.Equal("bv*[height<=?1080]+ba/b[height<=?1080]/b", ValueAfter(a, "-f"));
        Assert.Equal("mp4", ValueAfter(a, "--merge-output-format"));
        Assert.Equal("mp4", ValueAfter(a, "--remux-video"));
        // resolution must rank first, otherwise yt-dlp picks the 360p H.264 combined format
        Assert.Equal("res,vcodec:h264,acodec:aac", ValueAfter(a, "-S"));
        Assert.Contains("--windows-filenames", a);
        Assert.Contains("--newline", a);
        Assert.Contains("--no-playlist", a);
        Assert.Equal("/out", ValueAfter(a, "-P"));
        // byte-limited title: TikTok/Instagram captions exceed filename limits
        Assert.Equal("%(title).150B [%(id)s].%(ext)s", ValueAfter(a, "-o"));
        Assert.Equal("https://x/v", a[^1]);
    }

    [Fact]
    public void VideoBestMkv_NoHeightLimitNoCodecSort()
    {
        var a = YtDlpArguments.ForDownload("u", Video(VideoContainer.Mkv, VideoQuality.Best), null);
        Assert.Equal("bv*+ba/b", ValueAfter(a, "-f"));
        Assert.Equal("mkv", ValueAfter(a, "--merge-output-format"));
        Assert.Equal("mkv", ValueAfter(a, "--remux-video"));
        Assert.DoesNotContain("-S", a);
    }

    [Fact]
    public void VideoWebm_PrefersWebmCodecs()
    {
        var a = YtDlpArguments.ForDownload("u", Video(VideoContainer.Webm, VideoQuality.P720), null);
        Assert.Equal("res,vcodec:vp9,acodec:opus", ValueAfter(a, "-S"));
        Assert.Equal("webm", ValueAfter(a, "--remux-video"));
    }

    [Fact]
    public void AudioMp3_192()
    {
        var a = YtDlpArguments.ForDownload("u", Audio(), null);
        Assert.Contains("-x", a);
        Assert.Equal("mp3", ValueAfter(a, "--audio-format"));
        Assert.Equal("192K", ValueAfter(a, "--audio-quality"));
        Assert.Equal("ba/b", ValueAfter(a, "-f"));
    }

    [Fact]
    public void AudioBest_QualityZero()
    {
        var a = YtDlpArguments.ForDownload("u", Audio(AudioFormat.Flac, AudioBitrate.Best), null);
        Assert.Equal("flac", ValueAfter(a, "--audio-format"));
        Assert.Equal("0", ValueAfter(a, "--audio-quality"));
    }

    [Fact]
    public void FfmpegAndCookies_Passed()
    {
        var o = Video() with { CookiesBrowser = "firefox" };
        var a = YtDlpArguments.ForDownload("u", o, "/tools");
        Assert.Equal("/tools", ValueAfter(a, "--ffmpeg-location"));
        Assert.Equal("firefox", ValueAfter(a, "--cookies-from-browser"));
    }

    [Fact]
    public void DenoRuntime_PassedToBothCommands()
    {
        var d = YtDlpArguments.ForDownload("u", Video(), null, "/tools/deno");
        Assert.Equal("deno:/tools/deno", ValueAfter(d, "--js-runtimes"));
        var a = YtDlpArguments.ForAnalyze("u", null, "/tools/deno");
        Assert.Equal("deno:/tools/deno", ValueAfter(a, "--js-runtimes"));
        Assert.DoesNotContain("--js-runtimes", YtDlpArguments.ForAnalyze("u", null));
    }

    [Fact]
    public void Analyze_FlatPlaylistJson()
    {
        var a = YtDlpArguments.ForAnalyze("u", null);
        Assert.Contains("-J", a);
        Assert.Contains("--flat-playlist", a);
        Assert.Contains("--no-warnings", a);
        Assert.Equal("u", a[^1]);
        Assert.DoesNotContain("--cookies-from-browser", a);
    }
}
