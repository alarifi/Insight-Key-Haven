using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed class TrayService : IDisposable
{
    private const int TRAY_ICON_ID = 54321;
    private const int WM_USER = 0x0400;
    private const int WM_TRAYICON = WM_USER + 101;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONUP = 0x0205;

    private const int NIM_ADD = 0x00000000;
    private const int NIM_MODIFY = 0x00000001;
    private const int NIM_DELETE = 0x00000002;

    private const int NIF_MESSAGE = 0x00000001;
    private const int NIF_ICON = 0x00000002;
    private const int NIF_TIP = 0x00000004;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public int uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIconW(int dwMessage, ref NOTIFYICONDATAW lpData);

    [DllImport("shell32.dll", EntryPoint = "ExtractIconW", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr ExtractIconW(IntPtr hInst, string pszExeFileName, uint nIconIndex);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    private HwndSource? _source;
    private IntPtr _windowHandle = IntPtr.Zero;
    private IntPtr _hIcon = IntPtr.Zero;
    private bool _isAdded;

    public event Action? OpenMainWindowRequested;
    public event Action? OpenQuickSearchRequested;
    public event Action? LockVaultRequested;
    public event Action? ExitAppRequested;

    public void Initialize(Window mainWindow)
    {
        if (_isAdded || mainWindow == null) return;

        var helper = new WindowInteropHelper(mainWindow);
        _windowHandle = helper.EnsureHandle();
        _source = HwndSource.FromHwnd(_windowHandle);
        _source?.AddHook(HwndHook);

        var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
        if (!string.IsNullOrEmpty(exePath))
        {
            _hIcon = ExtractIconW(IntPtr.Zero, exePath, 0);
        }

        var data = new NOTIFYICONDATAW
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATAW>(),
            hWnd = _windowHandle,
            uID = TRAY_ICON_ID,
            uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
            uCallbackMessage = WM_TRAYICON,
            hIcon = _hIcon,
            szTip = "Insight KeyHaven — الخزنة الآمنة"
        };

        _isAdded = Shell_NotifyIconW(NIM_ADD, ref data);
    }

    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_TRAYICON && wParam.ToInt32() == TRAY_ICON_ID)
        {
            var eventCode = lParam.ToInt32();
            if (eventCode == WM_LBUTTONDBLCLK)
            {
                handled = true;
                OpenMainWindowRequested?.Invoke();
            }
            else if (eventCode == WM_RBUTTONUP)
            {
                handled = true;
                ShowContextMenu();
            }
        }
        return IntPtr.Zero;
    }

    private void ShowContextMenu()
    {
        if (_windowHandle != IntPtr.Zero)
        {
            SetForegroundWindow(_windowHandle);
        }

        GetCursorPos(out var pt);

        var menu = new ContextMenu
        {
            FlowDirection = FlowDirection.RightToLeft
        };

        if (Application.Current.TryFindResource("Brush.Surface") is Brush bg) menu.Background = bg;
        if (Application.Current.TryFindResource("Brush.TextPrimary") is Brush fg) menu.Foreground = fg;
        if (Application.Current.TryFindResource("Brush.Border") is Brush border) menu.BorderBrush = border;
        menu.BorderThickness = new Thickness(1);

        var itemOpen = new MenuItem { Header = "فتح Insight KeyHaven" };
        itemOpen.Click += (_, _) => OpenMainWindowRequested?.Invoke();

        var itemSearch = new MenuItem { Header = "البحث السريع (Ctrl+Alt+K)" };
        itemSearch.Click += (_, _) => OpenQuickSearchRequested?.Invoke();

        var itemLock = new MenuItem { Header = "قفل الخزنة الآن" };
        itemLock.Click += (_, _) => LockVaultRequested?.Invoke();

        var itemExit = new MenuItem { Header = "خروج من البرنامج" };
        itemExit.Click += (_, _) => ExitAppRequested?.Invoke();

        menu.Items.Add(itemOpen);
        menu.Items.Add(itemSearch);
        menu.Items.Add(new Separator());
        menu.Items.Add(itemLock);
        menu.Items.Add(new Separator());
        menu.Items.Add(itemExit);

        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.AbsolutePoint;
        menu.HorizontalOffset = pt.X;
        menu.VerticalOffset = pt.Y;
        menu.IsOpen = true;
    }

    public void Remove()
    {
        if (!_isAdded) return;
        _isAdded = false;

        var data = new NOTIFYICONDATAW
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATAW>(),
            hWnd = _windowHandle,
            uID = TRAY_ICON_ID
        };
        Shell_NotifyIconW(NIM_DELETE, ref data);

        if (_hIcon != IntPtr.Zero)
        {
            DestroyIcon(_hIcon);
            _hIcon = IntPtr.Zero;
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
        Remove();
    }
}
