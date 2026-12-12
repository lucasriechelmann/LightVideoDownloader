using System;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using LightVideoDownloader.Models;

namespace LightVideoDownloader.Services;

public interface ISettingsService
{
    AppSettings Current { get; }
    void Save();
}

public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _filePath;

    public SettingsService(string filePath)
    {
        _filePath = filePath;
        Current = Load();
    }

    public AppSettings Current { get; }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            var tmp = _filePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Current, Json));
            File.Move(tmp, _filePath, overwrite: true); // atomic-ish replace so a crash never leaves half a file
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Losing a preference is better than crashing (e.g. file briefly locked by antivirus/indexer).
            Trace.WriteLine($"Could not save settings: {ex.Message}");
        }
    }

    public static void EnsureFolder(string path) => Directory.CreateDirectory(path);

    private AppSettings Load()
    {
        AppSettings s;
        try
        {
            s = File.Exists(_filePath)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_filePath), Json) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            s = new AppSettings();
        }

        // The enum converter also accepts numbers, so a hand-edited file can hold undefined values.
        var d = new AppSettings();
        if (!Enum.IsDefined(s.Kind)) s.Kind = d.Kind;
        if (!Enum.IsDefined(s.Container)) s.Container = d.Container;
        if (!Enum.IsDefined(s.Quality)) s.Quality = d.Quality;
        if (!Enum.IsDefined(s.AudioFormat)) s.AudioFormat = d.AudioFormat;
        if (!Enum.IsDefined(s.Bitrate)) s.Bitrate = d.Bitrate;
        if (!Enum.IsDefined(s.Theme)) s.Theme = d.Theme;

        s.MaxConcurrent = Math.Clamp(s.MaxConcurrent, AppSettings.MinConcurrent, AppSettings.MaxConcurrentLimit);
        if (string.IsNullOrWhiteSpace(s.DownloadFolder))
            s.DownloadFolder = AppPaths.DefaultDownloadFolder;
        return s;
    }
}
