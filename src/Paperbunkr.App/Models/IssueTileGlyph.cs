namespace Paperbunkr.App.Models;

public enum IssueTileGlyph
{
    None,

    Read,

    InProgress,

    Unread,

    New,
}

public static class IssueTileGlyphs
{
    public static readonly System.TimeSpan RecentWindow = System.TimeSpan.FromDays(7);

    public static IssueTileGlyph Resolve(bool isRead, bool isInProgress, System.DateTime? addedUtc = null, System.DateTime? nowUtc = null)
    {
        if (isRead)
        {
            return IssueTileGlyph.Read;
        }

        if (isInProgress)
        {
            return IssueTileGlyph.InProgress;
        }

        return addedUtc is { } added && (nowUtc ?? System.DateTime.UtcNow) - added <= RecentWindow
            ? IssueTileGlyph.New
            : IssueTileGlyph.Unread;
    }
}
