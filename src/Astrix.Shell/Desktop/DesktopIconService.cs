using Microsoft.Win32;
using Astrix.Shell.Native;

namespace Astrix.Shell.Desktop;

public static class DesktopIconService
{
    private const string AdvancedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
    private const string RecycleBinClsid = "{645FF040-5081-101B-9F08-00AA002F954E}";
    private static int? _previousHideIcons;
    private static bool _hiding;

    public static bool IsHiding => _hiding;

    public static void SetDesktopIconsHidden(bool hide)
    {
        _hiding = hide;

        using var key = Registry.CurrentUser.OpenSubKey(AdvancedKey, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(AdvancedKey);

        if (_previousHideIcons is null)
        {
            _previousHideIcons = key.GetValue("HideIcons") as int? ?? 0;
        }

        key.SetValue("HideIcons", hide ? 1 : 0, RegistryValueKind.DWord);

        // Keep Recycle Bin marked as visible in shell policy (our overlay uses it too).
        try
        {
            using var startPanel = Registry.CurrentUser.CreateSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel");
            startPanel.SetValue(RecycleBinClsid, 0, RegistryValueKind.DWord);
        }
        catch
        {
            // ignore
        }

        ApplyListViewVisibility(hide);
        NotifyShell();
    }

    public static void RestoreDesktopIcons()
    {
        _hiding = false;
        var restore = _previousHideIcons ?? 0;
        using var key = Registry.CurrentUser.OpenSubKey(AdvancedKey, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(AdvancedKey);
        key.SetValue("HideIcons", restore, RegistryValueKind.DWord);
        _previousHideIcons = null;
        ApplyListViewVisibility(restore != 0);
        NotifyShell();
    }

    /// <summary>
    /// Re-apply hide after Explorer restart / WorkerW rebuild.
    /// </summary>
    public static void ReapplyIfNeeded()
    {
        if (_hiding)
        {
            ApplyListViewVisibility(true);
        }
    }

    private static void ApplyListViewVisibility(bool hide)
    {
        var listView = GetDesktopListView();
        if (listView == IntPtr.Zero) return;

        // Direct hide/show — more reliable than WM_COMMAND toggle (0x7402).
        NativeMethods.ShowWindow(listView, hide ? NativeMethods.SW_HIDE : NativeMethods.SW_SHOW);
    }

    private static void NotifyShell()
    {
        try
        {
            // SHCNE_ASSOCCHANGED | SHCNF_IDLIST | SHCNF_FLUSH
            NativeMethods.SHChangeNotify(0x08000000, 0x1000, IntPtr.Zero, IntPtr.Zero);
        }
        catch
        {
            // ignore
        }

        NativeMethods.SystemParametersInfo(
            NativeMethods.SPI_SETDESKWALLPAPER,
            0,
            IntPtr.Zero,
            NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDCHANGE);
    }

    public static IntPtr GetDesktopListView()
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
