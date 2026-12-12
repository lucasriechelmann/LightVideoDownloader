using Avalonia.Data.Converters;
using LightVideoDownloader.Models;

namespace LightVideoDownloader.Views;

public static class Converters
{
    /// <summary>Friendly text for the format enums (e.g. P1080 → "1080p", K192 → "192 kbps").</summary>
    public static readonly IValueConverter EnumDisplay = new FuncValueConverter<object?, string>(v => v switch
    {
        VideoContainer c => FormatNames.Display(c),
        VideoQuality q => FormatNames.Display(q),
        AudioFormat f => FormatNames.Display(f),
        AudioBitrate b => FormatNames.Display(b),
        AppTheme.System => "Use system setting",
        null => "",
        _ => v.ToString() ?? "",
    });
}
