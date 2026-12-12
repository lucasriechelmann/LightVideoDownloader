using System;
using System.IO;

namespace LightVideoDownloader.Services;

public static class AppPaths
{
    /// <summary>%LOCALAPPDATA%\LightVideoDownloader on Windows, ~/.local/share/LightVideoDownloader on Linux.</summary>
    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
        "LightVideoDownloader");

    public static string ToolsDir => Path.Combine(DataDir, "tools");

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
