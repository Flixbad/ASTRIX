using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Astrix.Shell.Native;

namespace Astrix.Shell.Desktop;

public static class AcrylicService
{
    private const int DwmWaSystemBackdropType = 38;
    private const int DwmsbtMainWindow = 2;      // Mica
    private const int DwmsbtTransientWindow = 3; // Acrylic
    private const int DwmsbtTabbedWindow = 4;

    public static void TryEnableAcrylic(Window window, bool enable)
    {
        try
        {
            var helper = new WindowInteropHelper(window);
            helper.EnsureHandle();
            var hwnd = helper.Handle;
            if (!enable)
            {
                var none = 1; // DWMSBT_NONE / auto
                NativeMethods.DwmSetWindowAttribute(hwnd, DwmWaSystemBackdropType, ref none, sizeof(int));
                return;
            }

            // Prefer Acrylic for translucent fences; fallback to Mica.
            var acrylic = DwmsbtTransientWindow;
            var hr = NativeMethods.DwmSetWindowAttribute(hwnd, DwmWaSystemBackdropType, ref acrylic, sizeof(int));
            if (hr != 0)
            {
                var mica = DwmsbtMainWindow;
                NativeMethods.DwmSetWindowAttribute(hwnd, DwmWaSystemBackdropType, ref mica, sizeof(int));
            }

            // Also try older accent policy blur for Win10.
            EnableLegacyAcrylic(hwnd);
        }
        catch
        {
            // ignore unsupported hosts
        }
    }

    private static void EnableLegacyAcrylic(IntPtr hwnd)
    {
        try
        {
            var accent = new AccentPolicy
            {
                AccentState = AccentState.AccentEnableBlurBehind,
                GradientColor = unchecked((int)0x990A0A0C)
            };
            var accentStructSize = Marshal.SizeOf<AccentPolicy>();
            var accentPtr = Marshal.AllocHGlobal(accentStructSize);
            Marshal.StructureToPtr(accent, accentPtr, false);

            var data = new WindowCompositionAttributeData
            {
                Attribute = WindowCompositionAttribute.WcaAccentPolicy,
                SizeOfData = accentStructSize,
                Data = accentPtr
            };

            SetWindowCompositionAttribute(hwnd, ref data);
            Marshal.FreeHGlobal(accentPtr);
        }
        catch
        {
            // ignore
        }
    }

    private enum AccentState
    {
        AccentDisabled = 0,
        AccentEnableGradient = 1,
        AccentEnableTransparentGradient = 2,
        AccentEnableBlurBehind = 3,
        AccentEnableAcrylicBlurBehind = 4
    }

    private enum WindowCompositionAttribute
    {
        WcaAccentPolicy = 19
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AccentPolicy
    {
        public AccentState AccentState;
        public int AccentFlags;
        public int GradientColor;
        public int AnimationId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowCompositionAttributeData
    {
        public WindowCompositionAttribute Attribute;
        public IntPtr Data;
        public int SizeOfData;
    }

    [DllImport("user32.dll")]
    private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);
}
