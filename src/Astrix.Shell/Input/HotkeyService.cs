using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using Astrix.Shell.Native;

namespace Astrix.Shell.Input;

public sealed class HotkeyService : IDisposable
{
    private readonly Window _window;
    private HwndSource? _source;
    private readonly Dictionary<int, Action> _actions = new();
    private int _nextId = 1;
    private bool _disposed;

    public HotkeyService(Window window)
    {
        _window = window;
    }

    public void Start()
    {
        var helper = new WindowInteropHelper(_window);
        helper.EnsureHandle();
        _source = HwndSource.FromHwnd(helper.Handle);
        _source?.AddHook(Hook);
    }

    public int Register(string gesture, Action action)
    {
        if (!TryParse(gesture, out var modifiers, out var key))
        {
            return -1;
        }

        var id = _nextId++;
        var hwnd = new WindowInteropHelper(_window).Handle;
        if (!NativeMethods.RegisterHotKey(hwnd, id, modifiers, (uint)KeyInterop.VirtualKeyFromKey(key)))
        {
            return -1;
        }

        _actions[id] = action;
        return id;
    }

    public void UnregisterAll()
    {
        var hwnd = new WindowInteropHelper(_window).Handle;
        foreach (var id in _actions.Keys.ToList())
        {
            NativeMethods.UnregisterHotKey(hwnd, id);
        }

        _actions.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnregisterAll();
        _source?.RemoveHook(Hook);
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int wmHotkey = 0x0312;
        if (msg == wmHotkey && _actions.TryGetValue(wParam.ToInt32(), out var action))
        {
            action();
            handled = true;
        }

        return IntPtr.Zero;
    }

    public static bool TryParse(string gesture, out uint modifiers, out Key key)
    {
        modifiers = 0;
        key = Key.None;
        if (string.IsNullOrWhiteSpace(gesture)) return false;

        var parts = gesture.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;

        foreach (var part in parts[..^1])
        {
            modifiers |= part.ToLowerInvariant() switch
            {
                "ctrl" or "control" => 0x0002u,
                "alt" => 0x0001u,
                "shift" => 0x0004u,
                "win" or "windows" => 0x0008u,
                _ => 0u
            };
        }

        if (!Enum.TryParse(parts[^1], true, out key) || key == Key.None)
        {
            return false;
        }

        return true;
    }
}
