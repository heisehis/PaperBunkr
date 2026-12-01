using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.Data.SmartLists;

internal static class SmartListTreeLoader
{
    public static SmartList? LoadWithTree(PaperbunkrDbContext ctx, int smartListId)
    {
        var list = ctx.SmartLists
            .Include(s => s.RootGroup)
            .FirstOrDefault(s => s.Id == smartListId);
        if (list is null)
        {
            return null;
        }

        LoadGroup(ctx, list.RootGroup);
        return list;
    }

    public static void LoadTree(PaperbunkrDbContext ctx, SmartListConditionGroup rootGroup) => LoadGroup(ctx, rootGroup);

    private static void LoadGroup(PaperbunkrDbContext ctx, SmartListConditionGroup group)
    {
        ctx.Entry(group).Collection(g => g.Conditions).Load();
        ctx.Entry(group).Collection(g => g.ChildGroups).Load();
        foreach (var child in group.ChildGroups)
        {
            LoadGroup(ctx, child);
        }
    }
}
