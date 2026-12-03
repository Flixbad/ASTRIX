using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using Astrix.Shell.Desktop;
using Astrix.Shell.Shell;

namespace Astrix.UI.Fences;

public partial class RecycleBinAnchor : Window
{
    public RecycleBinAnchor()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            DesktopWindowService.PinToDesktop(this);
            try
            {
                // CLSID Corbeille Windows
                IconImage.Source = ShellIconService.GetIcon("::{645FF040-5081-101B-9F08-00AA002F954E}", 48);
            }
            catch
            {
                // fallback: leave empty
            }

            var monitors = MonitorService.GetMonitors();
            var primary = monitors.FirstOrDefault(m => m.IsPrimary) ?? monitors.First();
            Left = primary.X + 16;
            Top = primary.Y + 16;
        };
    }

    private void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount >= 2)
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "shell:RecycleBinFolder",
                UseShellExecute = true
            });
        }
        else
        {
            DragMove();
        }
    }
}
