using System.Collections.Generic;
using System.Linq;
using Avalonia.Input;
using Avalonia.Platform.Storage;

namespace Paperbunkr.App.Views;

internal static class DragDropPaths
{
    public static IReadOnlyList<string> Extract(DragEventArgs e)
    {
        var paths = new List<string>();

        if (e.DataTransfer.Formats.Contains(DataFormat.File) && e.DataTransfer.TryGetFiles() is { } files)
        {
            foreach (var item in files)
            {
                if (item.TryGetLocalPath() is { } path)
                {
                    paths.Add(path);
                }
            }
        }

        return paths;
    }
}
