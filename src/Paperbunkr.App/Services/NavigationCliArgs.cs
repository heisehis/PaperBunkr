using System;
using System.IO;
using System.Linq;
using cYo.Projects.ComicRack.Engine.IO.Provider;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public sealed record NavigationCliTarget(string Kind, int Id);

public static class NavigationCliArgs
{
    private static readonly string[] KnownKinds = { "series", "issue", "book", "collection" };

    public static bool TryParseOpenArg(string[] args, out NavigationCliTarget? target)
    {
        target = null;

        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] != "--open")
            {
                continue;
            }

            string value = args[i + 1];
            int separatorIndex = value.IndexOf(':');
            if (separatorIndex <= 0 || separatorIndex == value.Length - 1)
            {
                return false;
            }

            string kind = value[..separatorIndex];
            string idText = value[(separatorIndex + 1)..];

            if (!KnownKinds.Contains(kind) || !int.TryParse(idText, out int id))
            {
                return false;
            }

            target = new NavigationCliTarget(kind, id);
            return true;
        }

        return false;
    }

    public static bool TryParseFilePathArg(string[] args, out string? path)
    {
        path = null;

        if (args.Length != 1 || args[0] == "--open" || !File.Exists(args[0]))
        {
            return false;
        }

        var supportedExtensions = Providers.Readers.GetFileExtensions();
        string extension = Path.GetExtension(args[0]);
        if (!supportedExtensions.Any(e => string.Equals(e, extension, System.StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        path = args[0];
        return true;
    }

    public static bool TryParseBookFilePathArg(string[] args, out string? path, out BookFormat format)
    {
        path = null;
        format = default;

        if (args.Length != 1 || args[0] == "--open" || !File.Exists(args[0]))
        {
            return false;
        }

        string extension = Path.GetExtension(args[0]);
        if (string.Equals(extension, ".epub", StringComparison.OrdinalIgnoreCase))
        {
            format = BookFormat.Epub;
        }
        else if (string.Equals(extension, ".fb2", StringComparison.OrdinalIgnoreCase))
        {
            format = BookFormat.Fb2;
        }
        else if (string.Equals(extension, ".mobi", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".azw", StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, ".azw3", StringComparison.OrdinalIgnoreCase))
        {
            format = BookFormat.Mobi;
        }
        else
        {
            return false;
        }

        path = args[0];
        return true;
    }
}
