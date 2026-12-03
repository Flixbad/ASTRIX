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
    public const string RecycleBinParsingName = "::{645FF040-5081-101B-9F08-00AA002F954E}";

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

    public static ImageSource GetRecycleBinIcon(int size = 48)
    {
        var key = $"recycle-bin|{size}";
        if (Cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        // 1) Shell CLSID without USEFILEATTRIBUTES (real recycle icon)
        var image = ExtractShellItemIcon(RecycleBinParsingName, size)
                    // 2) imageres.dll known recycle indices (Win10/11)
                    ?? ExtractFromDll(Path.Combine(Environment.SystemDirectory, "imageres.dll"), 50, size)
                    ?? ExtractFromDll(Path.Combine(Environment.SystemDirectory, "imageres.dll"), 49, size)
                    ?? ExtractFromDll(Path.Combine(Environment.SystemDirectory, "shell32.dll"), 31, size)
                    ?? CreateRecycleFallback(size);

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
        if (path.StartsWith("::", StringComparison.Ordinal) ||
            path.Contains("645FF040-5081-101B-9F08-00AA002F954E", StringComparison.OrdinalIgnoreCase))
        {
            return ExtractShellItemIcon(path, size);
        }

        try
        {
            var info = new NativeMethods.SHFILEINFO();
            var attrs = Directory.Exists(path)
                ? NativeMethods.FILE_ATTRIBUTE_DIRECTORY
                : NativeMethods.FILE_ATTRIBUTE_NORMAL;
            var flags = NativeMethods.SHGFI_ICON |
                        (size <= 32 ? NativeMethods.SHGFI_SMALLICON : NativeMethods.SHGFI_LARGEICON);

            // Prefer real item icon (shortcuts, overlays). Fall back to type icon.
            var result = NativeMethods.SHGetFileInfo(path, 0, ref info, (uint)Marshal.SizeOf<NativeMethods.SHFILEINFO>(), flags);
            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
            {
                result = NativeMethods.SHGetFileInfo(
                    path,
                    attrs,
                    ref info,
                    (uint)Marshal.SizeOf<NativeMethods.SHFILEINFO>(),
                    flags | NativeMethods.SHGFI_USEFILEATTRIBUTES);
            }

            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                return HIconToImageSource(info.hIcon, size);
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

    private static ImageSource? ExtractShellItemIcon(string parsingName, int size)
    {
        try
        {
            var info = new NativeMethods.SHFILEINFO();
            var flags = NativeMethods.SHGFI_ICON |
                        (size <= 32 ? NativeMethods.SHGFI_SMALLICON : NativeMethods.SHGFI_LARGEICON);
            var result = NativeMethods.SHGetFileInfo(
                parsingName,
                0,
                ref info,
                (uint)Marshal.SizeOf<NativeMethods.SHFILEINFO>(),
                flags);

            if (result == IntPtr.Zero || info.hIcon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                return HIconToImageSource(info.hIcon, size);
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

    private static ImageSource? ExtractFromDll(string dllPath, int index, int size)
    {
        try
        {
            if (!File.Exists(dllPath)) return null;
            var count = NativeMethods.ExtractIconEx(dllPath, index, out var large, out var small, 1);
            if (count <= 0) return null;
            var handle = size <= 32 ? small : large;
            var other = size <= 32 ? large : small;
            if (other != IntPtr.Zero && other != handle)
            {
                NativeMethods.DestroyIcon(other);
            }

            if (handle == IntPtr.Zero) return null;
            try
            {
                return HIconToImageSource(handle, size);
            }
            finally
            {
                NativeMethods.DestroyIcon(handle);
            }
        }
        catch
        {
            return null;
        }
    }

    private static ImageSource HIconToImageSource(IntPtr hIcon, int size)
    {
        var source = Imaging.CreateBitmapSourceFromHIcon(
            hIcon,
            Int32Rect.Empty,
            BitmapSizeOptions.FromWidthAndHeight(size, size));
        source.Freeze();
        return source;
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

    private static ImageSource CreateRecycleFallback(int size)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            var pen = new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(200, 210, 220)), Math.Max(1.5, size / 24.0));
            var body = new SolidColorBrush(System.Windows.Media.Color.FromRgb(180, 190, 200));
            var lid = new SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 230, 240));
            var margin = size * 0.18;
            dc.DrawRoundedRectangle(body, pen, new Rect(margin, size * 0.32, size - margin * 2, size * 0.52), 3, 3);
            dc.DrawRectangle(lid, pen, new Rect(margin * 0.7, size * 0.22, size - margin * 1.4, size * 0.12));
            dc.DrawLine(pen, new System.Windows.Point(size * 0.35, size * 0.42), new System.Windows.Point(size * 0.35, size * 0.72));
            dc.DrawLine(pen, new System.Windows.Point(size * 0.5, size * 0.42), new System.Windows.Point(size * 0.5, size * 0.72));
            dc.DrawLine(pen, new System.Windows.Point(size * 0.65, size * 0.42), new System.Windows.Point(size * 0.65, size * 0.72));
        }

        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }
}
