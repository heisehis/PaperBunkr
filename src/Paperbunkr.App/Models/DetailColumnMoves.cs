using System.Collections.Generic;
using System.Linq;

namespace Paperbunkr.App.Models;

public static class DetailColumnMoves
{
    public static IReadOnlyList<DetailListColumn> Move(IReadOnlyList<DetailListColumn> columns, string field, string targetField)
    {
        var list = columns.ToList();
        int from = list.FindIndex(c => c.Field == field);
        int to = list.FindIndex(c => c.Field == targetField);
        if (from < 0 || to < 0 || from == to)
        {
            return list;
        }

        var moving = list[from];
        list.RemoveAt(from);
        list.Insert(to, moving);
        return list;
    }
}
