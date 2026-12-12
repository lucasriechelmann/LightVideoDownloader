namespace LightVideoDownloader.Models;

public enum MediaKind { Video, Audio }

public enum VideoContainer { Mp4, Mkv, Webm }

public enum VideoQuality { Best, P2160, P1440, P1080, P720, P480, P360 }

public enum AudioFormat { Mp3, M4a, Opus, Flac, Wav }

public enum AudioBitrate { Best, K320, K192, K128 }

/// <summary>Everything yt-dlp needs to know to download a single URL.</summary>
public sealed record DownloadOptions(
    MediaKind Kind,
    VideoContainer Container,
    VideoQuality Quality,
    AudioFormat AudioFormat,
    AudioBitrate Bitrate,
    string OutputFolder,
    string? CookiesBrowser);

public static class FormatNames
{
    public static string Display(VideoQuality q) => q switch
    {
        VideoQuality.Best => "Best available",
        _ => $"{Height(q)}p",
    };

    public static string Display(AudioBitrate b) => b switch
    {
        AudioBitrate.Best => "Best available",
        _ => $"{Kbps(b)} kbps",
    };

    public static string Display(VideoContainer c) => c.ToString().ToUpperInvariant();

    public static string Display(AudioFormat f) => f.ToString().ToUpperInvariant();

    public static int? Height(VideoQuality q) => q switch
    {
        VideoQuality.P2160 => 2160,
        VideoQuality.P1440 => 1440,
        VideoQuality.P1080 => 1080,
        VideoQuality.P720 => 720,
        VideoQuality.P480 => 480,
        VideoQuality.P360 => 360,
        _ => null,
    };

    public static int? Kbps(AudioBitrate b) => b switch
    {
        AudioBitrate.K320 => 320,
        AudioBitrate.K192 => 192,
        AudioBitrate.K128 => 128,
        _ => null,
    };
}
