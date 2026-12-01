using System.Text;
using cYo.Common.Text;

namespace Paperbunkr.Mobile.Core.Archive;

public sealed record ArchiveEntryInfo(int Ordinal, string Name, long Size);

public sealed record PageEntry(int EntryOrdinal, string Name, long Size);

public static class PageList
{
    private static readonly string[] SupportedTypes =
    {
        "jpg", "jpeg", "jif", "jiff", "gif", "png", "tif", "tiff", "bmp", "djvu", "webp", "heic", "heif", "avif", "jp2", "j2k", "jxl",
    };

    private static readonly string[] IgnoredFolders = { ".DS_Store\\", "__MACOSX\\" };

    public static IReadOnlyList<PageEntry> Build(IEnumerable<ArchiveEntryInfo> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var list = new List<PageEntry>();
        foreach (var e in entries)
        {
            if (IsSupportedImage(e.Name))
                list.Add(new PageEntry(e.Ordinal, e.Name, e.Size));
        }
        list.Sort((a, b) => ExtendedStringComparer.Compare(a.Name, b.Name, ExtendedStringComparison.IgnoreCase));
        return list;
    }

    public static bool IsSupportedImage(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        foreach (var folder in IgnoredFolders)
        {
            if (name.Contains(folder, StringComparison.Ordinal))
                return false;
        }
        string ext = GetExtension(MakeValidFilename(name));
        foreach (var type in SupportedTypes)
        {
            if (ext.Length == type.Length + 1 && ext.EndsWith(type, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static string NormalizeEntryName(string rawName)
    {
        ArgumentNullException.ThrowIfNull(rawName);
        string name = rawName.Replace('/', '\\');
        return name.TrimEnd('\\');
    }

    internal static string MakeValidFilename(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
            sb.Append(IsReplacedByPathGetCharType(c) ? '_' : c);
        return sb.ToString();
    }

    private static bool IsReplacedByPathGetCharType(char c) =>
        c < ' ' || c is '"' or '<' or '>' or '|'
        || c is '*' or '?'
        || c is '\\' or '/' or ':';

    internal static string GetExtension(string name)
    {
        for (int i = name.Length - 1; i >= 0; i--)
        {
            char c = name[i];
            if (c == '.')
                return i == name.Length - 1 ? string.Empty : name[i..];
            if (c is '\\' or '/')
                break;
        }
        return string.Empty;
    }
}
