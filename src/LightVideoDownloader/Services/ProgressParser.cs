using System;
using System.Globalization;
using LightVideoDownloader.Models;

namespace LightVideoDownloader.Services;

public static class ProgressParser
{
    /// <summary>Parses a line produced by <see cref="YtDlpArguments.ProgressTemplate"/>; null for any other output.</summary>
    public static DownloadProgress? Parse(string? line)
    {
        if (line is null || !line.StartsWith(YtDlpArguments.ProgressPrefix, StringComparison.Ordinal))
            return null;

        var parts = line[YtDlpArguments.ProgressPrefix.Length..].Split('|');
        if (parts.Length < 3) return null;

        var pct = parts[0].Trim().TrimEnd('%');
        double.TryParse(pct, NumberStyles.Float, CultureInfo.InvariantCulture, out var percent);

        return new DownloadProgress(Math.Clamp(percent, 0, 100), Clean(parts[1]), Clean(parts[2]));
    }

    private static string? Clean(string s)
    {
        s = s.Trim();
        return s.Length == 0 || s is "N/A" or "Unknown" or "NA" ? null : s;
    }
}
