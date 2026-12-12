using System;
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
    }
}
