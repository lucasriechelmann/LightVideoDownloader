using System;
using System.IO;

namespace LightVideoDownloader.Services;

public static class AppPaths
{
    /// <summary>%LOCALAPPDATA%\LightVideoDownloader on Windows, ~/.local/share/LightVideoDownloader on Linux.</summary>
    public static string DataDir { get; } = DebugOverride() ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
        "LightVideoDownloader");

    /// <summary>Debug builds only: LVD_DATA_DIR points settings and tools elsewhere (screenshots, clean-start checks).</summary>
    private static string? DebugOverride()
    {
#if DEBUG
        var dir = Environment.GetEnvironmentVariable("LVD_DATA_DIR");
        return string.IsNullOrWhiteSpace(dir) ? null : dir;
#else
        return null;
#endif
    }

    /// <summary>Where downloaded tools live (unpackaged builds).</summary>
    public static string ToolsDir => Path.Combine(DataDir, "tools");

    /// <summary>Where the Store package carries its tools: next to the executable.</summary>
    public static string BundledToolsDir => Path.Combine(AppContext.BaseDirectory, "tools");

    public static string SettingsFile => Path.Combine(DataDir, "settings.json");

    public static string DefaultDownloadFolder
    {
        get
        {
            var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            if (!string.IsNullOrEmpty(videos)) return videos;

            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var linuxVideos = Path.Combine(home, "Videos");
            return Directory.Exists(linuxVideos) ? linuxVideos : Path.Combine(home, "Downloads");
        }
    }
}
