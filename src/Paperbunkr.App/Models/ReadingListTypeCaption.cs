using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public static class ReadingListTypeCaption
{
    public static string? For(ReadingListType type, bool hasSource, bool hasContinuity)
    {
        if (hasContinuity)
        {
            return "CONTINUITY";
        }

        if (hasSource)
        {
            return type == ReadingListType.Event ? "EVENT" : "ARC";
        }

        return type switch
        {
            ReadingListType.User => null,
            ReadingListType.PublicationOrder => "PUBLICATION ORDER",
            _ => type.ToString().ToUpperInvariant(),
        };
    }
}
