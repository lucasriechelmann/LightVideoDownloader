namespace LightVideoDownloader.Models;

public enum AppTheme { System, Light, Dark }

public sealed class AppSettings
{
    public const int MinConcurrent = 1;
    public const int MaxConcurrentLimit = 5;

    public string DownloadFolder { get; set; } = "";
    public MediaKind Kind { get; set; } = MediaKind.Video;
    public VideoContainer Container { get; set; } = VideoContainer.Mp4;
    public VideoQuality Quality { get; set; } = VideoQuality.Best;
    public AudioFormat AudioFormat { get; set; } = AudioFormat.Mp3;
    public AudioBitrate Bitrate { get; set; } = AudioBitrate.K192;
    public int MaxConcurrent { get; set; } = 2;
    public AppTheme Theme { get; set; } = AppTheme.System;

    /// <summary>Browser name passed to yt-dlp's --cookies-from-browser, or null for none.</summary>
    public string? CookiesBrowser { get; set; }
}
