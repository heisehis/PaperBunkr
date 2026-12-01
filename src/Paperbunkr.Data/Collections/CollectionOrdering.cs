using System.Collections.Generic;
using System.Linq;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.Collections;

public static class CollectionOrdering
{
    public static IOrderedQueryable<Collection> Apply(IQueryable<Collection> collections) =>
        collections.OrderByDescending(c => c.IsPinned).ThenBy(c => c.SortOrder).ThenBy(c => c.Id);

    public static IOrderedEnumerable<Collection> Sorted(IEnumerable<Collection> collections) =>
        collections.OrderByDescending(c => c.IsPinned).ThenBy(c => c.SortOrder).ThenBy(c => c.Id);
}
