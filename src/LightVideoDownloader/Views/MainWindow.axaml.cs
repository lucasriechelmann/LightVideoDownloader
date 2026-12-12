using System;
using Avalonia;
using Avalonia.Controls;

namespace LightVideoDownloader.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // On Windows 11 draw our own title bar over Mica, like native Windows 11 apps.
        // Linux window managers keep their own decorations.
        if (OperatingSystem.IsWindows())
        {
            ExtendClientAreaToDecorationsHint = true;
            ExtendClientAreaTitleBarHeightHint = 40;
            TitleBar.IsVisible = true;
        }
        else
        {
            // Mica is Windows-only. On X11 with a compositor (GNOME, Cinnamon, WSLg) the window's Transparent
            // background really is see-through and TransparencyBackgroundFallback is never painted, even with no
            // transparency requested. Paint the theme's solid window colour ourselves.
            TransparencyLevelHint = [WindowTransparencyLevel.None];
            Bind(BackgroundProperty, this.GetResourceObservable("SolidBackgroundFillColorBaseBrush"));
        }
    }
}
