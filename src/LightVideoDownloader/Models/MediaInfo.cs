using System.Collections.Generic;

namespace LightVideoDownloader.Models;

public sealed record MediaEntry(string Id, string Title, string Url, double? DurationSeconds, string? ThumbnailUrl);

public sealed record MediaInfo(
    string Title,
    bool IsPlaylist,
    string? ThumbnailUrl,
    double? DurationSeconds,
    string? Uploader,
    IReadOnlyList<MediaEntry> Entries,
    IReadOnlyList<string>? NestedPlaylists = null)
{
    /// <summary>Sub-playlists (e.g. a YouTube channel's Videos/Shorts tabs) found instead of videos.</summary>
    public IReadOnlyList<string> NestedPlaylists { get; init; } = NestedPlaylists ?? [];
}

public sealed record DownloadProgress(double Percent, string? Speed, string? Eta);
