using System.IO;
using Microsoft.VisualBasic.FileIO;

namespace Paperbunkr.App.Services;

public static class RecycleBinHelper
{
    public static void SendToRecycleBin(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }
        catch (System.Exception ex) when (ex is IOException or System.UnauthorizedAccessException or System.PlatformNotSupportedException)
        {
        }
    }
}
