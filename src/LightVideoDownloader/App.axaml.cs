using System;
using System.Net.Http;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LightVideoDownloader.Services;
using LightVideoDownloader.ViewModels;
using LightVideoDownloader.Views;
using Microsoft.Extensions.DependencyInjection;

namespace LightVideoDownloader;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        Services = ConfigureServices();
        Services.GetRequiredService<IThemeService>().Apply(Services.GetRequiredService<ISettingsService>().Current.Theme);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var vm = Services.GetRequiredService<MainWindowViewModel>();
            desktop.MainWindow = new MainWindow { DataContext = vm };
            desktop.MainWindow.Opened += (_, _) => vm.EnsureToolsCommand.Execute(null);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static ServiceProvider ConfigureServices()
    {
        var s = new ServiceCollection();

        s.AddSingleton(_ =>
        {
            var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("LightVideoDownloader/1.0");
            return http;
        });
        s.AddSingleton<ISettingsService>(_ => new SettingsService(AppPaths.SettingsFile));
        // The Store build ships its tools inside the package (Store policy: no executable downloads after install).
        s.AddSingleton<IToolManager>(sp => PackageIdentity.IsPackaged
            ? new ToolManager(AppPaths.BundledToolsDir, sp.GetRequiredService<HttpClient>(), bundled: true)
            : new ToolManager(AppPaths.ToolsDir, sp.GetRequiredService<HttpClient>()));
        s.AddSingleton<IYtDlpService, YtDlpService>();
        s.AddSingleton<IFolderPicker, FolderPicker>();
        s.AddSingleton<IThemeService, ThemeService>();
        s.AddSingleton<DownloadQueue>();

        s.AddSingleton<DownloadPageViewModel>();
        s.AddSingleton<SettingsPageViewModel>();
        s.AddSingleton<MainWindowViewModel>();

        return s.BuildServiceProvider();
    }
}
