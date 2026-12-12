using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentAvalonia.UI.Controls;
using LightVideoDownloader.Services;

namespace LightVideoDownloader.ViewModels;

/// <summary>Implemented by pages that need to refresh when the user navigates to them.</summary>
public interface IPage
{
    void OnNavigatedTo();
}

public sealed record NavPage(string Title, FASymbol Icon, ViewModelBase Page);

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly IToolManager _tools;

    public MainWindowViewModel(DownloadPageViewModel download, SettingsPageViewModel settings, IToolManager tools)
    {
        _tools = tools;
        MenuPages = [new NavPage("Download", FASymbol.Download, download)];
        FooterPages = [new NavPage("Settings", FASymbol.Settings, settings)];
        _selectedPage = MenuPages[0];
    }

    public IReadOnlyList<NavPage> MenuPages { get; }
    public IReadOnlyList<NavPage> FooterPages { get; }

    [ObservableProperty] private NavPage? _selectedPage;

    [ObservableProperty] private bool _isToolsBusy;
    [ObservableProperty] private bool _isToolsMessageOpen;
    [ObservableProperty] private string _toolsMessage = "";
    [ObservableProperty] private FAInfoBarSeverity _toolsSeverity = FAInfoBarSeverity.Informational;

    partial void OnSelectedPageChanged(NavPage? value) => (value?.Page as IPage)?.OnNavigatedTo();

    /// <summary>Called once when the window opens: makes sure yt-dlp/ffmpeg/deno are available.</summary>
    [RelayCommand]
    private async Task EnsureToolsAsync()
    {
        IsToolsBusy = true;
        IsToolsMessageOpen = true;
        ToolsSeverity = FAInfoBarSeverity.Informational;
        ToolsMessage = "Checking download tools…";
        try
        {
            var progress = new Progress<string>(m => ToolsMessage = m);
            // Downloading/extracting ~100 MB of tools must not run on the UI thread.
            // Progress<T> was created here, so its updates still arrive on the UI thread.
            await Task.Run(() => _tools.EnsureToolsAsync(progress, CancellationToken.None));
            if (_tools.IsReady)
            {
                ToolsSeverity = FAInfoBarSeverity.Success;
                ToolsMessage = "yt-dlp and ffmpeg are ready.";
                IsToolsMessageOpen = false;
            }
            else
            {
                ToolsSeverity = FAInfoBarSeverity.Warning;
                ToolsMessage = "Some tools are missing. Downloads may fail.";
            }
        }
        catch (Exception ex)
        {
            ToolsSeverity = FAInfoBarSeverity.Error;
            ToolsMessage = "Could not install download tools: " + ex.Message;
        }
        finally
        {
            IsToolsBusy = false;
        }
    }
}
