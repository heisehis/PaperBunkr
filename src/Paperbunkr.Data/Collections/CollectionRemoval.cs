using System.Collections.Generic;

namespace Paperbunkr.Data.Collections;

public sealed record CollectionRemovedItem(int? SeriesId, int? IssueId, int? BookId, int SortOrder, bool WasCover);

public sealed record CollectionRemoval(int CollectionId, IReadOnlyList<CollectionRemovedItem> Items)
{
    public int Count => Items.Count;
}
