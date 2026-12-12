using System.Collections.Generic;
using LightVideoDownloader.Models;

namespace LightVideoDownloader.Services;

/// <summary>Pure translation of <see cref="DownloadOptions"/> into yt-dlp command-line arguments.</summary>
public static class YtDlpArguments
{
    public const string ProgressPrefix = "LVD|";

    public const string ProgressTemplate =
        "download:" + ProgressPrefix + "%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s";

    // Title capped at 150 bytes: TikTok/Instagram "titles" are whole captions and exceed filename limits.
    public const string OutputTemplate = "%(title).150B [%(id)s].%(ext)s";

    public static IReadOnlyList<string> ForAnalyze(string url, string? cookiesBrowser, string? denoPath = null)
    {
        var a = new List<string> { "-J", "--flat-playlist", "--no-warnings" };
        AddJsRuntime(a, denoPath);
        AddCookies(a, cookiesBrowser);
        a.Add("--");
        a.Add(url);
        return a;
    }

    public static IReadOnlyList<string> ForDownload(string url, DownloadOptions o, string? ffmpegDir, string? denoPath = null)
    {
        var a = new List<string>
        {
            "--newline", "--no-playlist", "--windows-filenames", "--no-mtime",
            "--progress-template", ProgressTemplate,
            "-P", o.OutputFolder,
            "-o", OutputTemplate,
        };

        if (o.Kind == MediaKind.Video)
        {
            var h = FormatNames.Height(o.Quality);
            var container = o.Container.ToString().ToLowerInvariant();
            a.Add("-f");
            // "<=?" keeps formats whose height is unknown (common on Facebook/Instagram/X); final "/b" is a last resort.
            a.Add(h is null ? "bv*+ba/b" : $"bv*[height<=?{h}]+ba/b[height<=?{h}]/b");
            a.Add("--merge-output-format");
            a.Add(container);
            // Also remux single-file downloads, which skip the merge step, into the chosen container.
            a.Add("--remux-video");
            a.Add(container);

            // Prefer codecs that fit the container. "res" must come first, or yt-dlp trades resolution for codec
            // (e.g. picks YouTube's 360p H.264 combined format over 4K VP9).
            var sort = o.Container switch
            {
                VideoContainer.Mp4 => "res,vcodec:h264,acodec:aac",
                VideoContainer.Webm => "res,vcodec:vp9,acodec:opus",
                _ => null,
            };
            if (sort is not null)
            {
                a.Add("-S");
                a.Add(sort);
            }
        }
        else
        {
            var k = FormatNames.Kbps(o.Bitrate);
            a.Add("-f");
            a.Add("ba/b");
            a.Add("-x");
            a.Add("--audio-format");
            a.Add(o.AudioFormat.ToString().ToLowerInvariant());
            a.Add("--audio-quality");
            a.Add(k is null ? "0" : $"{k}K");
        }

        if (!string.IsNullOrEmpty(ffmpegDir))
        {
            a.Add("--ffmpeg-location");
            a.Add(ffmpegDir);
        }

        AddJsRuntime(a, denoPath);
        AddCookies(a, o.CookiesBrowser);
        a.Add("--");
        a.Add(url);
        return a;
    }

    /// <summary>yt-dlp needs a JS runtime to solve YouTube's signature challenges.</summary>
    private static void AddJsRuntime(List<string> a, string? denoPath)
    {
        if (string.IsNullOrEmpty(denoPath)) return;
        a.Add("--js-runtimes");
        a.Add("deno:" + denoPath);
    }

    private static void AddCookies(List<string> a, string? browser)
    {
        if (string.IsNullOrWhiteSpace(browser)) return;
        a.Add("--cookies-from-browser");
        a.Add(browser);
    }
}
