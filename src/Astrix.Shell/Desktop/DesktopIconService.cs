using Microsoft.Win32;
using Astrix.Shell.Native;

namespace Astrix.Shell.Desktop;

public static class DesktopIconService
{
    private const string AdvancedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private static int? _previousHideIcons;

    public static void SetDesktopIconsHidden(bool hide)
    {
        using var key = Registry.CurrentUser.OpenSubKey(AdvancedKey, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(AdvancedKey);

        if (_previousHideIcons is null)
        {
            _previousHideIcons = key.GetValue("HideIcons") as int? ?? 0;
        }

        key.SetValue("HideIcons", hide ? 1 : 0, RegistryValueKind.DWord);
        RefreshDesktop();

        // Also try classic SPI path used by some Windows builds.
        var value = hide ? 1 : 0;
        NativeMethods.SystemParametersInfo(
            NativeMethods.SPI_SETHIDEICONS,
            0,
            new IntPtr(value),
            NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDCHANGE);
    }

    public static void RestoreDesktopIcons()
    {
        if (_previousHideIcons is int previous)
        {
            using var key = Registry.CurrentUser.OpenSubKey(AdvancedKey, writable: true)
                            ?? Registry.CurrentUser.CreateSubKey(AdvancedKey);
            key.SetValue("HideIcons", previous, RegistryValueKind.DWord);
            _previousHideIcons = null;
            RefreshDesktop();
            return;
        }

        SetDesktopIconsHidden(false);
    }

    public static void RefreshDesktop()
    {
        var desktop = GetDesktopListView();
        if (desktop != IntPtr.Zero)
        {
            // Redraw list view
            NativeMethods.SetWindowPos(
                desktop,
                IntPtr.Zero,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_SHOWWINDOW);
        }

        // Notify explorer of settings change
        NativeMethods.SendMessageTimeout(
            NativeMethods.FindWindow("Progman", null),
            0x111,
            new IntPtr(0x7402),
            IntPtr.Zero,
            0,
            1000,
            out _);

        // Broadcast setting change
        NativeMethods.SystemParametersInfo(
            NativeMethods.SPI_SETDESKWALLPAPER,
            0,
            IntPtr.Zero,
            NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDCHANGE);
    }

    private static IntPtr GetDesktopListView()
    {
        var progman = NativeMethods.FindWindow("Progman", null);
        var defView = NativeMethods.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        if (defView == IntPtr.Zero)
        {
            var worker = IntPtr.Zero;
            do
            {
                worker = NativeMethods.FindWindowEx(IntPtr.Zero, worker, "WorkerW", null);
                defView = NativeMethods.FindWindowEx(worker, IntPtr.Zero, "SHELLDLL_DefView", null);
            } while (worker != IntPtr.Zero && defView == IntPtr.Zero);
        }

        return NativeMethods.FindWindowEx(defView, IntPtr.Zero, "SysListView32", "FolderView");
    }
}
