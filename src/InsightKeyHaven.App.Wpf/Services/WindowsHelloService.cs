using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace InsightKeyHaven.App.Wpf.Services;

/// <summary>
/// Optional Windows Hello / OS Credential UI verification helper using native credui.dll.
/// Zero third-party dependencies and zero network calls.
/// </summary>
public static class WindowsHelloService
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CREDUI_INFO
    {
        public int cbSize;
        public IntPtr hwndParent;
        public string pszMessageText;
        public string pszCaptionText;
        public IntPtr hbmBanner;
    }

    [DllImport("credui.dll", CharSet = CharSet.Unicode)]
    private static extern uint CredUIPromptForWindowsCredentials(
        ref CREDUI_INFO pUiInfo,
        uint dwAuthError,
        ref uint pulAuthPackage,
        IntPtr pvInAuthBuffer,
        uint ulInAuthBufferSize,
        out IntPtr ppvOutAuthBuffer,
        out uint pulOutAuthBufferSize,
        ref bool pfSave,
        uint dwFlags);

    [DllImport("ole32.dll")]
    private static extern void CoTaskMemFree(IntPtr pv);

    private const uint CREDUIWIN_GENERIC = 0x1;

    public static Task<bool> PromptVerifyAsync(string caption, string message, IntPtr ownerHwnd = default)
    {
        return Task.Run(() =>
        {
            var info = new CREDUI_INFO
            {
                cbSize = Marshal.SizeOf<CREDUI_INFO>(),
                hwndParent = ownerHwnd,
                pszCaptionText = caption,
                pszMessageText = message,
                hbmBanner = IntPtr.Zero
            };

            uint authPackage = 0;
            bool save = false;
            uint result = CredUIPromptForWindowsCredentials(
                ref info,
                0,
                ref authPackage,
                IntPtr.Zero,
                0,
                out IntPtr outBuf,
                out uint outSize,
                ref save,
                CREDUIWIN_GENERIC);

            if (outBuf != IntPtr.Zero)
            {
                CoTaskMemFree(outBuf);
            }

            return result == 0;
        });
    }
}
