using System;
using System.Runtime.InteropServices;

namespace Paperbunkr.App.Services;

internal enum NativeMessageBoxResult
{
    Wait,
    ForceExit,
}

internal static class NativeMessageBox
{
    private const uint MB_RETRYCANCEL = 0x00000005;
    private const uint MB_ICONWARNING = 0x00000030;
    private const uint MB_TOPMOST = 0x00040000;
    private const int IDRETRY = 4;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    public static NativeMessageBoxResult ShowNotResponding()
    {
        int result = MessageBoxW(
            IntPtr.Zero,
            "Paperbunkr isn't responding.\n\nClick Retry to keep waiting, or Cancel to force it to quit.",
            "Paperbunkr",
            MB_RETRYCANCEL | MB_ICONWARNING | MB_TOPMOST);

        return result == IDRETRY ? NativeMessageBoxResult.Wait : NativeMessageBoxResult.ForceExit;
    }
}
