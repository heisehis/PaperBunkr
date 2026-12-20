using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Paperbunkr.App.Services.Reader;

public static class QuickReaderFormats
{
    public static IReadOnlySet<string> Extensions { get; } = FileAssociationService.ComicAssociationExtensions
        .Where(e => !string.Equals(e, ".pdf", StringComparison.OrdinalIgnoreCase))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static bool IsComicArchive(string path) => Extensions.Contains(Path.GetExtension(path));
}
