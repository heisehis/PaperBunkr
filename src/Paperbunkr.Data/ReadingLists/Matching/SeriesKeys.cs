using Paperbunkr.Data.Metadata;

namespace Paperbunkr.Data.ReadingLists.Matching;

public static class SeriesKeys
{
    public static string Of(string? name)
    {
        string trimmed = (name ?? string.Empty).Trim();
        string key = TitleNormalizer.StripDown(TitleNormalizer.StripVolume(trimmed)).ToLowerInvariant();

        return key.Length > 0 ? key : trimmed.ToLowerInvariant();
    }
}
