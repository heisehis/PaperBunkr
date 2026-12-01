namespace Paperbunkr.Mobile.Core.Library;

/// <summary>
/// Where the reader is (<see cref="CurrentPage"/>) and the furthest page reached (<see cref="LastPageRead"/>), 0-based, with
/// CE's rules from <c>ComicBook.CurrentPage</c>/<c>LastPageRead</c> (_reference/ComicRackCE/ComicRack.Engine/ComicBook.cs:353-392):
/// both are floored at 0, and moving <see cref="CurrentPage"/> past <see cref="LastPageRead"/> raises it while going back
/// never lowers it. Clamping to the page count follows <c>ComicBook.SetInfo</c> (ComicBook.cs:2662-2667).
/// </summary>
public readonly record struct ReadingProgress(int CurrentPage, int LastPageRead)
{
    public static readonly ReadingProgress Start = new(0, 0);

    /// <param name="pageCount">The comic's page count, or 0 when unknown (no upper clamp then).</param>
    public ReadingProgress WithCurrentPage(int page, int pageCount)
    {
        if (pageCount > 0)
            page = Math.Min(pageCount - 1, page);
        page = Math.Max(0, page);
        return new ReadingProgress(page, Math.Max(Math.Max(0, LastPageRead), page));
    }

    /// <summary>CE <c>SetInfo</c>: <c>LastPageRead = Min(PageCount - 1, LastPageRead)</c>, then the same for
    /// <c>CurrentPage</c>, each floored at 0 by its setter.</summary>
    public ReadingProgress ClampedTo(int pageCount)
    {
        int last = Math.Max(0, Math.Min(pageCount - 1, LastPageRead));
        int current = Math.Max(0, Math.Min(pageCount - 1, CurrentPage));
        return new ReadingProgress(current, Math.Max(last, current));
    }
}
