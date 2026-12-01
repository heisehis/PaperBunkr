using Paperbunkr.Mobile.Core.Archive;

namespace Paperbunkr.Mobile.Core.Library;

/// <summary>
/// Effective reading direction: the reader's choice for this comic, else the book's metadata, else the last direction
/// used, else left-to-right.
/// <list type="bullet">
/// <item>Metadata mapping is CE's <c>ComicBook.CreateNavigator</c> (_reference/ComicRackCE/ComicRack.Engine/ComicBook.cs:
/// 2265-2278): <c>YesAndRightToLeft</c> is right-to-left, <c>Yes</c> and <c>No</c> are left-to-right, <c>Unknown</c> says nothing.</item>
/// <item>"Says nothing" keeps the display's current direction (ComicRack.Engine.Display.Forms/ComicDisplayControl.cs:461-464),
/// and that current direction persists with the workspace (ComicRack/MainForm.cs:2681, 2725): modelled as
/// <see cref="Catalog.LastUsedDirection"/>, updated whenever a comic is opened or the reader toggles direction.</item>
/// <item>The initial direction is left-to-right: CE's <c>ImageDisplayControl.rightToLeftReading</c> field starts false
/// (ComicRack.Engine.Display.Forms/ImageDisplayControl.cs:783) and <c>DisplayWorkspace.RightToLeftReading</c> is
/// <c>[DefaultValue(false)]</c> (ComicRack/Config/DisplayWorkspace.cs:229-235).</item>
/// </list>
/// Deviation: CE stores no per-book choice (its toggle changes the display); mobile has no series in this milestone, so a
/// manual choice is stored per comic (<see cref="CatalogEntry.DirectionOverride"/>) and also becomes the last-used direction.
/// </summary>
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
