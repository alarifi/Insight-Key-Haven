using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed class GlobalHotkeyService : IDisposable
{
    private const int HOTKEY_ID = 9182;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_K = 0x4B;
    private const int WM_HOTKEY = 0x0312;

    private HwndSource? _source;
    private IntPtr _windowHandle = IntPtr.Zero;
    private bool _isRegistered;

    public event Action? HotkeyPressed;

    [DllImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    public bool Register(Window window)
    {
        if (_isRegistered || window == null) return _isRegistered;

        var helper = new WindowInteropHelper(window);
        _windowHandle = helper.EnsureHandle();
        _source = HwndSource.FromHwnd(_windowHandle);
        _source?.AddHook(HwndHook);

        _isRegistered = RegisterHotKey(_windowHandle, HOTKEY_ID, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_K);
        return _isRegistered;
    }

    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
        {
            handled = true;
            HotkeyPressed?.Invoke();
        }
        return IntPtr.Zero;
    }

    public void Unregister()
    {
        if (!_isRegistered) return;
        _isRegistered = false;

        if (_windowHandle != IntPtr.Zero)
        {
            UnregisterHotKey(_windowHandle, HOTKEY_ID);
        }

        if (_source != null)
        {
            _source.RemoveHook(HwndHook);
            _source = null;
        }
        _windowHandle = IntPtr.Zero;
    }

    public void Dispose()
    {
        Unregister();
    }
}
