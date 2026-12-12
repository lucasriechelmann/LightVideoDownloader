using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using LightVideoDownloader.Models;

namespace LightVideoDownloader.Services;

public interface IFolderPicker
{
    Task<string?> PickFolderAsync(string? startFolder);
}

public interface IThemeService
{
    void Apply(AppTheme theme);
}

/// <summary>Folder picker backed by the main window's StorageProvider (native dialog on Windows and Linux portals).</summary>
public sealed class FolderPicker : IFolderPicker
{
    public async Task<string?> PickFolderAsync(string? startFolder)
    {
        var top = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        if (top is null) return null;
        var sp = TopLevel.GetTopLevel(top)!.StorageProvider;

        var start = string.IsNullOrEmpty(startFolder) ? null : await sp.TryGetFolderFromPathAsync(startFolder);
        var result = await sp.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Choose download folder",
            AllowMultiple = false,
            SuggestedStartLocation = start,
        });
        return result.FirstOrDefault()?.TryGetLocalPath();
    }
}

public sealed class ThemeService : IThemeService
{
    public void Apply(AppTheme theme)
    {
        if (Application.Current is null) return;
        Application.Current.RequestedThemeVariant = theme switch
        {
            AppTheme.Light => ThemeVariant.Light,
            AppTheme.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }
}

public static class ShellLauncher
{
    public static void OpenFolder(string path)
    {
        try
        {
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = false });
            else if (OperatingSystem.IsMacOS())
                Process.Start("open", [path]);
            else
                Process.Start("xdg-open", [path]);
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"Could not open folder '{path}': {ex.Message}");
        }
    }
}
