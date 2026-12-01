namespace Paperbunkr.Data.Metadata;

public static class ReadingPageMath
{
    public const int EpubCharsPerPage = 1800;

    public static int EstimatePagesFromChars(long characters)
        => characters <= 0 ? 0 : (int)(characters / EpubCharsPerPage);
}
