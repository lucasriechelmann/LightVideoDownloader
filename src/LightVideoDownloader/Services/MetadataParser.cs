using System;
using System.Collections.Generic;
using System.Text.Json;
using LightVideoDownloader.Models;

namespace LightVideoDownloader.Services;

/// <summary>Turns the output of <c>yt-dlp -J --flat-playlist</c> into a <see cref="MediaInfo"/>.</summary>
public static class MetadataParser
{
    public static MediaInfo Parse(string json, string sourceUrl)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var isPlaylist = Str(root, "_type") is "playlist" or "multi_video"
                         && root.TryGetProperty("entries", out var e) && e.ValueKind == JsonValueKind.Array;

        var title = Str(root, "title") ?? sourceUrl;
        var uploader = Str(root, "uploader") ?? Str(root, "channel");

        if (!isPlaylist)
        {
            var thumb = Thumbnail(root);
            var entry = new MediaEntry(Str(root, "id") ?? "", title, sourceUrl, Num(root, "duration"), thumb);
            return new MediaInfo(title, false, thumb, entry.DurationSeconds, uploader, [entry]);
        }

        var entries = new List<MediaEntry>();
        var nested = new List<string>();
        foreach (var item in root.GetProperty("entries").EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var id = Str(item, "id");
            var t = Str(item, "title");
            var type = Str(item, "_type");

            // Flat entries ("url" type) point at a page; fully extracted entries carry a direct, expiring media
            // URL in "url", so their page URL ("webpage_url") is what must be downloaded.
            var isFlat = type is "url" or "url_transparent" or null;
            var url = (isFlat ? Str(item, "url") ?? Str(item, "webpage_url") : Str(item, "webpage_url") ?? Str(item, "url"))
                      ?? BuildUrl(Str(item, "ie_key"), id);

            // A channel URL lists its tabs (Videos, Shorts, Live) rather than videos.
            if (type is "playlist" || Str(item, "ie_key") is "YoutubeTab")
            {
                if (url is not null) nested.Add(url);
                continue;
            }

            // Deleted/private entries come back without a usable URL or with a placeholder title.
            if (url is null || t is "[Private video]" or "[Deleted video]") continue;

            entries.Add(new MediaEntry(id ?? url, t ?? url, url, Num(item, "duration"), Thumbnail(item)));
        }

        return new MediaInfo(title, true, Thumbnail(root) ?? (entries.Count > 0 ? entries[0].ThumbnailUrl : null),
            null, uploader, entries, nested);
    }

    private static string? BuildUrl(string? ieKey, string? id)
    {
        if (id is null) return null;
        return ieKey?.ToLowerInvariant() switch
        {
            "youtube" => $"https://www.youtube.com/watch?v={id}",
            _ => null,
        };
    }

    private static string? Thumbnail(JsonElement el)
    {
        var t = Str(el, "thumbnail");
        if (t is not null) return t;
        if (el.TryGetProperty("thumbnails", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            string? last = null;
            foreach (var th in arr.EnumerateArray())
                last = Str(th, "url") ?? last;
            return last; // yt-dlp sorts thumbnails ascending by preference
        }
        return null;
    }

    private static string? Str(JsonElement el, string name) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static double? Num(JsonElement el, string name) =>
        el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
}
