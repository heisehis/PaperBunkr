using cYo.Common.Text;

namespace Paperbunkr.ShellThumbnails;

internal static class CoverImageRules
{
    private static readonly string[] SupportedExtensions =
    {
        ".jpg", ".jpeg", ".jif", ".jiff", ".gif", ".png", ".tif", ".tiff", ".bmp", ".djvu",
        ".webp", ".heic", ".heif", ".avif", ".jp2", ".j2k", ".jxl",
    };

    private static readonly string[] IgnoredFolders = { ".DS_Store\\", "__MACOSX\\" };

    public static string Normalize(string entryName) => entryName.Replace('/', '\\');

    public static bool IsSupportedImage(string entryName)
    {
        string name = Normalize(entryName);
        if (IgnoredFolders.Any(name.Contains))
        {
            return false;
        }

        string ext = Path.GetExtension(name);
        return SupportedExtensions.Any(e => string.Equals(ext, e, StringComparison.OrdinalIgnoreCase));
    }

    public static string? PickCover(IEnumerable<string> entryNames)
    {
        string? best = null;
        foreach (string entry in entryNames)
        {
            if (!IsSupportedImage(entry))
            {
                continue;
            }

            if (best is null || ExtendedStringComparer.Compare(Normalize(entry), Normalize(best), ExtendedStringComparison.IgnoreCase) < 0)
            {
                best = entry;
            }
        }

        return best;
    }
}
