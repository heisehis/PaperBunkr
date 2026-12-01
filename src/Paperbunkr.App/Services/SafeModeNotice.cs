using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Paperbunkr.App.Services;

internal static class SafeModeNotice
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

    private const uint MB_OK = 0x0;
    private const uint MB_ICONERROR = 0x10;
    private const uint MB_SYSTEMMODAL = 0x1000;

    public static void ShowGiveUpMessageBox(string logDirectory)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{logDirectory}\"")
            {
                UseShellExecute = true,
            });
        }
        catch
        {
        }

        try
        {
            MessageBoxW(
                IntPtr.Zero,
                "Paperbunkr couldn't start, even with hardware acceleration turned off." + Environment.NewLine + Environment.NewLine +
                "Its diagnostic logs have been opened for you:" + Environment.NewLine + logDirectory + Environment.NewLine + Environment.NewLine +
                "Updating your graphics driver often fixes this. If it keeps happening, reinstall Paperbunkr or report it at" + Environment.NewLine +
                "github.com/heisehis/PaperBunkr/issues",
                "Paperbunkr",
                MB_OK | MB_ICONERROR | MB_SYSTEMMODAL);
        }
        catch
        {
        }
    }
}
