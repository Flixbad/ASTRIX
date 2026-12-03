using System.Windows;

namespace Astrix.App;

/// <summary>
/// Invisible window used as hotkey host and application main window.
/// </summary>
public sealed class HiddenHostWindow : Window
{
    public HiddenHostWindow()
    {
        Width = 1;
        Height = 1;
        WindowStyle = WindowStyle.None;
        ShowInTaskbar = false;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        Opacity = 0;
        ShowActivated = false;
        Title = "ASTRIX Host";
        Left = -10000;
        Top = -10000;
    }
}
