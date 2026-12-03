using Astrix.Shell.Native;

namespace Astrix.Shell.Desktop;

public static class DesktopIconService
{
    private static bool? _previousHidden;

    public static void SetDesktopIconsHidden(bool hide)
    {
        if (_previousHidden is null)
        {
            var current = 0;
            NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETHIDEICONS, 0, ref current, 0);
            _previousHidden = current != 0;
        }

        var value = hide ? 1 : 0;
        NativeMethods.SystemParametersInfo(
            NativeMethods.SPI_SETHIDEICONS,
            0,
            new IntPtr(value),
            NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDCHANGE);

        RefreshDesktop();
    }

    public static void RestoreDesktopIcons()
    {
        if (_previousHidden is bool previous)
        {
            SetDesktopIconsHidden(previous);
            _previousHidden = null;
        }
        else
        {
            SetDesktopIconsHidden(false);
        }
    }

    public static void RefreshDesktop()
    {
        var desktop = GetDesktopListView();
        if (desktop != IntPtr.Zero)
        {
            NativeMethods.SetWindowPos(
                desktop,
                IntPtr.Zero,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_SHOWWINDOW);
        }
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
