using System.Windows;
using Astrix.Core.Services;

namespace Astrix.Shell.Desktop;

public static class MonitorService
{
    public static IReadOnlyList<MonitorInfo> GetMonitors()
    {
        var list = new List<MonitorInfo>();
        var index = 0;
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            list.Add(new MonitorInfo
            {
                Id = screen.DeviceName,
                X = screen.WorkingArea.X,
                Y = screen.WorkingArea.Y,
                Width = screen.WorkingArea.Width,
                Height = screen.WorkingArea.Height,
                IsPrimary = screen.Primary
            });
            index++;
        }

        if (list.Count == 0)
        {
            list.Add(new MonitorInfo
            {
                Id = "primary",
                X = 0,
                Y = 0,
                Width = SystemParameters.PrimaryScreenWidth,
                Height = SystemParameters.PrimaryScreenHeight,
                IsPrimary = true
            });
        }

        return list;
    }
}
