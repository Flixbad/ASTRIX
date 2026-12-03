using System.IO;
using Microsoft.Win32;

namespace Astrix.Shell.Desktop;

public static class WallpaperService
{
    public static string? GetWallpaperPath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop");
            var path = key?.GetValue("WallPaper") as string;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                return path;
            }
        }
        catch
        {
            // ignore
        }

        return null;
    }
}
