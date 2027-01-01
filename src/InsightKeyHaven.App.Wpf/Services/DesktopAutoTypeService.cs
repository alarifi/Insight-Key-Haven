using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using InsightKeyHaven.Core.Models;

namespace InsightKeyHaven.App.Wpf.Services;

public sealed record ForegroundWindowInfo(
    IntPtr Handle,
    string WindowTitle,
    string ExecutablePath,
    string ProcessName
);

public static class DesktopAutoTypeService
{
    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;
    private const ushort VK_TAB = 0x09;
    private const ushort VK_RETURN = 0x0D;
    private const int SW_RESTORE = 9;

    public static ForegroundWindowInfo? CaptureForegroundWindow()
    {
        try
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return null;

            _ = GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0 || pid == (uint)Environment.ProcessId) return null;

            string title = GetWindowTitleText(hwnd);
            string exePath = GetProcessExecutablePath(pid);
            string procName = !string.IsNullOrEmpty(exePath)
                ? Path.GetFileNameWithoutExtension(exePath)
                : string.Empty;

            return new ForegroundWindowInfo(hwnd, title, exePath, procName);
        }
        catch
        {
            return null;
        }
    }

    public static bool IsAppMatch(AppRecord app, ForegroundWindowInfo? target)
    {
        if (app == null || target == null) return false;

        if (!string.IsNullOrWhiteSpace(app.ExecutablePath))
        {
            if (string.Equals(app.ExecutablePath.Trim(), target.ExecutablePath, StringComparison.OrdinalIgnoreCase))
                return true;

            string appExeName = Path.GetFileName(app.ExecutablePath.Trim());
            string targetExeName = Path.GetFileName(target.ExecutablePath);
            if (!string.IsNullOrEmpty(appExeName) &&
                string.Equals(appExeName, targetExeName, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        if (!string.IsNullOrWhiteSpace(app.Name))
        {
            if (!string.IsNullOrWhiteSpace(target.ProcessName) &&
                app.Name.Contains(target.ProcessName, StringComparison.OrdinalIgnoreCase))
                return true;

            if (!string.IsNullOrWhiteSpace(target.WindowTitle) &&
                target.WindowTitle.Contains(app.Name, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static async Task<bool> AutoTypeToWindowAsync(IntPtr targetHwnd, string usernameOrEmail, string password, bool pressEnter = true)
    {
        if (targetHwnd != IntPtr.Zero)
        {
            if (IsIconic(targetHwnd))
            {
                _ = ShowWindow(targetHwnd, SW_RESTORE);
            }
            _ = SetForegroundWindow(targetHwnd);
            await Task.Delay(180).ConfigureAwait(false);
        }

        return SendCredentialsKeystrokes(usernameOrEmail, password, pressEnter);
    }

    public static async Task<bool> FocusExeAndAutoTypeAsync(string? executablePath, string usernameOrEmail, string password, bool pressEnter = true)
    {
        if (string.IsNullOrWhiteSpace(executablePath)) return false;

        string targetProcName = Path.GetFileNameWithoutExtension(executablePath.Trim());
        IntPtr targetHwnd = IntPtr.Zero;

        var matchingProc = Process.GetProcessesByName(targetProcName)
            .FirstOrDefault(p => p.MainWindowHandle != IntPtr.Zero);

        if (matchingProc != null)
        {
            targetHwnd = matchingProc.MainWindowHandle;
        }
        else if (File.Exists(executablePath))
        {
            try
            {
                var started = Process.Start(new ProcessStartInfo
                {
                    FileName = executablePath,
                    UseShellExecute = true
                });
                if (started != null)
                {
                    await Task.Delay(1200).ConfigureAwait(false);
                    started.Refresh();
                    targetHwnd = started.MainWindowHandle;
                }
            }
            catch
            {
                return false;
            }
        }

        if (targetHwnd == IntPtr.Zero) return false;
        return await AutoTypeToWindowAsync(targetHwnd, usernameOrEmail, password, pressEnter).ConfigureAwait(false);
    }

    public static bool SendCredentialsKeystrokes(string usernameOrEmail, string password, bool pressEnter = true)
    {
        try
        {
            var inputs = new List<INPUT>();

            if (!string.IsNullOrEmpty(usernameOrEmail))
            {
                AppendUnicodeText(inputs, usernameOrEmail);
                AppendVirtualKey(inputs, VK_TAB);
            }

            if (!string.IsNullOrEmpty(password))
            {
                AppendUnicodeText(inputs, password);
                if (pressEnter)
                {
                    AppendVirtualKey(inputs, VK_RETURN);
                }
            }

            if (inputs.Count == 0) return false;

            var array = inputs.ToArray();
            uint sent = SendInput((uint)array.Length, array, Marshal.SizeOf<INPUT>());
            return sent > 0;
        }
        catch
        {
            return false;
        }
    }

    private static void AppendUnicodeText(List<INPUT> inputs, string text)
    {
        foreach (char c in text)
        {
            inputs.Add(new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = c,
                        dwFlags = KEYEVENTF_UNICODE
                    }
                }
            });
            inputs.Add(new INPUT
            {
                type = INPUT_KEYBOARD,
                U = new InputUnion
                {
                    ki = new KEYBDINPUT
                    {
                        wVk = 0,
                        wScan = c,
                        dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP
                    }
                }
            });
        }
    }

    private static void AppendVirtualKey(List<INPUT> inputs, ushort vk)
    {
        inputs.Add(new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT { wVk = vk, dwFlags = 0 }
            }
        });
        inputs.Add(new INPUT
        {
            type = INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT { wVk = vk, dwFlags = KEYEVENTF_KEYUP }
            }
        });
    }

    private static string GetWindowTitleText(IntPtr hwnd)
    {
        int len = GetWindowTextLengthW(hwnd);
        if (len <= 0) return string.Empty;
        char[] buffer = new char[len + 1];
        int copied = GetWindowTextW(hwnd, buffer, buffer.Length);
        return copied > 0 ? new string(buffer, 0, copied) : string.Empty;
    }

    private static string GetProcessExecutablePath(uint pid)
    {
        IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
        if (hProc == IntPtr.Zero) return string.Empty;
        try
        {
            char[] buffer = new char[1024];
            int size = buffer.Length;
            return QueryFullProcessImageNameW(hProc, 0, buffer, ref size) && size > 0
                ? new string(buffer, 0, size)
                : string.Empty;
        }
        finally
        {
            _ = CloseHandle(hProc);
        }
    }

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int GetWindowTextW(IntPtr hWnd, [Out] char[] lpString, int nMaxCount);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int GetWindowTextLengthW(IntPtr hWnd);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageNameW(IntPtr hProcess, int dwFlags, [Out] char[] lpExeName, ref int lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HARDWAREINPUT
    {
        public uint uMsg;
        public ushort wParamL;
        public ushort wParamH;
    }
}
