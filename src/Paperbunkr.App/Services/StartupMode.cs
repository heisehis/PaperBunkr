using System.IO;
using Paperbunkr.App.Services.Reader;

namespace Paperbunkr.App.Services;

public static class StartupMode
{
    public static bool TryGetReaderPath(string[]? args, out string path)
    {
        path = string.Empty;
        if (args is not { Length: 1 } || !QuickReaderFormats.IsComicArchive(args[0]) || !File.Exists(args[0]))
        {
            return false;
        }

        path = Path.GetFullPath(args[0]);
        return true;
    }
}
