using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Astrix.Shell.Native;

namespace Astrix.Shell.Shell;

public static class ShellIconService
{
    private static readonly Dictionary<string, ImageSource> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static ImageSource GetIcon(string path, int size = 48)
    {
        var key = $"{path}|{size}";
        if (Cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        var image = ExtractIcon(path, size) ?? CreateFallback(size);
        Cache[key] = image;
        return image;
    }

    public static string GetDisplayName(string path)
    {
        var info = new NativeMethods.SHFILEINFO();
        var attrs = Directory.Exists(path)
            ? NativeMethods.FILE_ATTRIBUTE_DIRECTORY
            : NativeMethods.FILE_ATTRIBUTE_NORMAL;
        NativeMethods.SHGetFileInfo(
            path,
            attrs,
            ref info,
            (uint)Marshal.SizeOf<NativeMethods.SHFILEINFO>(),
            NativeMethods.SHGFI_DISPLAYNAME | NativeMethods.SHGFI_USEFILEATTRIBUTES);

        if (!string.IsNullOrWhiteSpace(info.szDisplayName))
        {
            return info.szDisplayName;
        }

        return Path.GetFileNameWithoutExtension(path);
    }

    private static ImageSource? ExtractIcon(string path, int size)
    {
        try
        {
            var info = new NativeMethods.SHFILEINFO();
            var attrs = Directory.Exists(path)
                ? NativeMethods.FILE_ATTRIBUTE_DIRECTORY
                : NativeMethods.FILE_ATTRIBUTE_NORMAL;
            var flags = NativeMethods.SHGFI_ICON | NativeMethods.SHGFI_USEFILEATTRIBUTES |
                        (size <= 32 ? NativeMethods.SHGFI_SMALLICON : NativeMethods.SHGFI_LARGEICON);

            NativeMethods.SHGetFileInfo(path, attrs, ref info, (uint)Marshal.SizeOf<NativeMethods.SHFILEINFO>(), flags);
            if (info.hIcon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var source = Imaging.CreateBitmapSourceFromHIcon(
                    info.hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromWidthAndHeight(size, size));
                source.Freeze();
                return source;
            }
            finally
            {
                NativeMethods.DestroyIcon(info.hIcon);
            }
        }
        catch
        {
            return null;
        }
    }

    private static ImageSource CreateFallback(int size)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 174, 239)), null, new Rect(0, 0, size, size));
        }

        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }
}
