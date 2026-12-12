using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Microsoft.Extensions.DependencyInjection;

namespace LightVideoDownloader.Views;

/// <summary>An <see cref="Image"/> that loads (and caches) a thumbnail from a URL.</summary>
public class RemoteImage : Image
{
    public static readonly StyledProperty<string?> UrlProperty =
        AvaloniaProperty.Register<RemoteImage, string?>(nameof(Url));

    private static readonly ConcurrentDictionary<string, Task<Bitmap?>> Cache = new();

    static RemoteImage()
    {
        UrlProperty.Changed.AddClassHandler<RemoteImage>((img, _) => img.Load());
    }

    protected override Type StyleKeyOverride => typeof(Image);

    public string? Url
    {
        get => GetValue(UrlProperty);
        set => SetValue(UrlProperty, value);
    }

    private async void Load()
    {
        var url = Url;
        Source = null;
        if (string.IsNullOrWhiteSpace(url)) return;

        var bitmap = await Cache.GetOrAdd(url, Fetch);
        if (url == Url) Source = bitmap; // ignore results for a URL that's no longer current
    }

    private static async Task<Bitmap?> Fetch(string url)
    {
        try
        {
            var http = App.Services.GetRequiredService<HttpClient>();
            var bytes = await http.GetByteArrayAsync(url);
            using var ms = new MemoryStream(bytes);
            return Bitmap.DecodeToWidth(ms, 320);
        }
        catch (Exception)
        {
            return null; // thumbnails are decoration; a failure just shows the placeholder
        }
    }
}
