namespace Paperbunkr.Mobile.Core.Library;

public readonly record struct ReadingProgress(int CurrentPage, int LastPageRead)
{
    public static readonly ReadingProgress Start = new(0, 0);

    public ReadingProgress WithCurrentPage(int page, int pageCount)
    {
        if (pageCount > 0)
            page = Math.Min(pageCount - 1, page);
        page = Math.Max(0, page);
        return new ReadingProgress(page, Math.Max(Math.Max(0, LastPageRead), page));
    }

    public ReadingProgress ClampedTo(int pageCount)
    {
        int last = Math.Max(0, Math.Min(pageCount - 1, LastPageRead));
        int current = Math.Max(0, Math.Min(pageCount - 1, CurrentPage));
        return new ReadingProgress(current, Math.Max(last, current));
    }
}
