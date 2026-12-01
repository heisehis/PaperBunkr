using System.Text;
using cYo.Common.Text;

namespace Paperbunkr.Mobile.Core.Archive;

/// <summary>One entry of an archive, as listed. <see cref="Name"/> is already normalised to the
/// desktop's 7-Zip form (see <see cref="PageList.NormalizeEntryName"/>).</summary>
/// <param name="Ordinal">Position in the archive's own entry list (central directory order).</param>
public sealed record ArchiveEntryInfo(int Ordinal, string Name, long Size);

/// <summary>One page. Its page index is its position in the list <see cref="PageList.Build"/> returns.</summary>
public sealed record PageEntry(int EntryOrdinal, string Name, long Size);

/// <summary>
/// CE's page list: <c>ArchiveComicProvider.OnParse</c> (_reference/ComicRackCE/ComicRack.Engine/IO/Provider/Readers/
/// Archive/ArchiveComicProvider.cs:58-64) filters with <c>ComicProvider.IsSupportedImage</c> (ComicProvider.cs:106-119)
/// and sorts with <c>ExtendedStringComparer.Compare(a, b, IgnoreCase)</c>.
/// </summary>
/// <remarks>
/// Formats Android may not decode (HEIC, JXL, DjVu, TIFF...) are deliberately kept so page indexes match the
/// desktop; the reader shows a per-page "not supported on this device" state for them.
/// </remarks>
public static class PageList
{
    // ComicProvider.cs:11-29, same order.
    private static readonly string[] SupportedTypes =
    {
        "jpg", "jpeg", "jif", "jiff", "gif", "png", "tif", "tiff", "bmp", "djvu", "webp", "heic", "heif", "avif", "jp2", "j2k", "jxl",
    };

    // ComicProvider.IsImageThumbnailFolder (ComicProvider.cs:115-119): ordinal, case-sensitive Contains.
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
        // List<T>.Sort (introsort, unstable) on purpose, not OrderBy: CE uses List.Sort with this comparison, so
        // names the comparer calls equal (e.g. differing only in case) land in the same order as on the desktop.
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

    /// <summary>
    /// Entry names as the desktop's default engine (7-Zip, <c>SevenZipEngine</c> library mode, kpidPath) reports them on
    /// Windows: <c>/</c> becomes <c>\</c>, and a directory entry loses its trailing separator. <c>ZipArchive</c> gives the raw
    /// stored name (normally forward slashes). Separators take part in both the ignore check and the sort, so this matters;
    /// the differential test against <c>SevenZipEngine</c> in Paperbunkr.Mobile.Core.Tests proves it.
    /// </summary>
    public static string NormalizeEntryName(string rawName)
    {
        ArgumentNullException.ThrowIfNull(rawName);
        string name = rawName.Replace('/', '\\');
        return name.TrimEnd('\\');
    }

    /// <summary>
    /// Port of <c>cYo.Common.IO.FileUtility.MakeValidFilename</c> (cYo.Common/IO/FileUtility.cs:129-152), which replaces every
    /// character that Win32 <c>PathGetCharType</c> classes as invalid (GCT_INVALID) or as a wildcard/separator
    /// (GCT_WILD | GCT_SEPARATOR) with '_'. Only its effect on the extension matters here: every replaced character becomes
    /// '_', which is not '.' and is in no supported extension, so it can turn a supported extension into an unsupported one
    /// (a control character inside it) but never the reverse. The differential test checks this against the desktop.
    /// </summary>
    internal static string MakeValidFilename(string name)
    {
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
            sb.Append(IsReplacedByPathGetCharType(c) ? '_' : c);
        return sb.ToString();
    }

    private static bool IsReplacedByPathGetCharType(char c) =>
        c < ' ' || c is '"' or '<' or '>' or '|' // GCT_INVALID
        || c is '*' or '?'                     // GCT_WILD
        || c is '\\' or '/' or ':';           // GCT_SEPARATOR

    /// <summary><c>Path.GetExtension</c> with Windows semantics regardless of the host OS (Android's only treats '/' as a
    /// separator). After <see cref="MakeValidFilename"/> no separator remains, but keep the rule explicit.</summary>
    internal static string GetExtension(string name)
    {
        for (int i = name.Length - 1; i >= 0; i--)
        {
            char c = name[i];
            if (c == '.')
                return i == name.Length - 1 ? string.Empty : name[i..];
            if (c is '\\' or '/') // PathInternal.IsDirectorySeparator on Windows; ':' does not stop the scan
                break;
        }
        return string.Empty;
    }
}
