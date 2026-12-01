namespace Paperbunkr.ShellThumbnails;

internal static class HandlerTrace
{
    public static readonly string Folder = Path.Combine(Path.GetTempPath(), "Paperbunkr");

    private static readonly bool Enabled = File.Exists(Path.Combine(Folder, "thumbnails.trace"));
    private static readonly object Gate = new();

    public static void Write(string message)
    {
        if (!Enabled)
        {
            return;
        }

        try
        {
            lock (Gate)
            {
                File.AppendAllText(Path.Combine(Folder, "thumbnails.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{Environment.ProcessId}] {message}{Environment.NewLine}");
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
