using System.Diagnostics;
using Paperbunkr.ShellThumbnails.Interop;

namespace Paperbunkr.ShellThumbnails;

internal static class DjvuRenderer
{
    public static string ToolPath => Path.Combine(ModuleLocation.Directory, "Resources", "ddjvu.exe");

    public static bool IsAvailable => File.Exists(ToolPath);

    public static BgraImage? RenderFirstPage(Stream stream, int maxSide, Deadline deadline)
    {
        if (!IsAvailable)
        {
            return null;
        }

        string input = Path.Combine(Path.GetTempPath(), $"pb-thumb-{Guid.NewGuid():N}.djvu");
        string output = Path.ChangeExtension(input, ".tif");
        try
        {
            using (var file = File.Create(input))
            {
                stream.CopyTo(file);
            }

            var start = new ProcessStartInfo(ToolPath, $"-format=tiff -page=1 -size={maxSide}x{maxSide} \"{input}\" \"{output}\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            using var process = Process.Start(start);
            if (process is null)
            {
                return null;
            }

            if (!process.WaitForExit(deadline.Remaining))
            {
                try
                {
                    process.Kill();
                }
                catch (InvalidOperationException)
                {
                }

                return null;
            }

            return process.ExitCode == 0 && File.Exists(output) ? Wic.DecodeScaled(File.ReadAllBytes(output), maxSide) : null;
        }
        finally
        {
            TryDelete(input);
            TryDelete(output);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
