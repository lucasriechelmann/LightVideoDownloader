using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using LightVideoDownloader.ViewModels;
using LightVideoDownloader.Views;

namespace LightVideoDownloader;

/// <summary>Maps page view models to their views without reflection (trim/AOT safe).</summary>
public class ViewLocator : IDataTemplate
{
    private static readonly Dictionary<Type, Func<Control>> Views = new()
    {
        [typeof(DownloadPageViewModel)] = () => new DownloadPageView(),
        [typeof(SettingsPageViewModel)] = () => new SettingsPageView(),
    };

    public Control? Build(object? param) =>
        param is not null && Views.TryGetValue(param.GetType(), out var factory)
            ? factory()
            : new TextBlock { Text = "View not found: " + param?.GetType().Name };

    public bool Match(object? data) => data is not null && Views.ContainsKey(data.GetType());
}
