using Paperbunkr.Mobile.Core.Archive;

namespace Paperbunkr.Mobile.Core.Library;

public static class DirectionResolver
{
    public const ReadingDirection InitialDirection = ReadingDirection.LeftToRight;

    public static ReadingDirection? FromMetadata(MangaYesNo manga) => manga switch
    {
        MangaYesNo.YesAndRightToLeft => ReadingDirection.RightToLeft,
        MangaYesNo.Yes or MangaYesNo.No => ReadingDirection.LeftToRight,
        _ => null,
    };

    public static ReadingDirection Resolve(ReadingDirection? directionOverride, MangaYesNo manga, ReadingDirection? lastUsed) =>
        directionOverride ?? FromMetadata(manga) ?? lastUsed ?? InitialDirection;
}
