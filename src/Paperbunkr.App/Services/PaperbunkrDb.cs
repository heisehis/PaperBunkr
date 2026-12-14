using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Services;

public static class PaperbunkrDb
{
    public static PaperbunkrDbContext CreateContext() => CreateContext(includeRemote: false);

    public static PaperbunkrDbContext CreateContext(bool includeRemote)
    {
        var options = new DbContextOptionsBuilder<PaperbunkrDbContext>()
            .UseSqlite($"Data Source={PaperbunkrDbContext.GetDefaultDatabasePath()}")
            .Options;
        var context = new PaperbunkrDbContext(options) { IncludeRemote = includeRemote };
        context.Database.OpenConnection();
        context.Database.ExecuteSqlRaw("PRAGMA journal_mode = 'WAL';");
        context.Database.ExecuteSqlRaw("PRAGMA synchronous = 'FULL';");
        context.Database.ExecuteSqlRaw("PRAGMA busy_timeout = 5000;");
        context.Database.ExecuteSqlRaw("PRAGMA foreign_keys = 'ON';");
        return context;
    }

    public static void EnsureCreated()
    {
        using var context = CreateContext();
        context.Database.Migrate();
        SeedSystemSmartLists(context);
        Paperbunkr.Data.Acquisition.TemplateUpgrade.Run(context);
        Paperbunkr.Data.ReadingLists.ReadingListTagReconciler.ReconcileAll(CreateContext);

        context.GetOrCreateAppSettings();
        LibraryLayoutUpgrade.Run(context);
        HomeLayoutUpgrade.Run(context);
    }

    public static bool HasAnySeries()
    {
        using var context = CreateContext();
        context.Database.Migrate();
        return context.Series.Any();
    }

    private static void SeedSystemSmartLists(PaperbunkrDbContext context)
    {
        if (context.SmartLists.Any(s => s.IsSystem))
        {
            return;
        }

        var systemLists = new (string Name, SmartListField Field, SmartListOperator Operator, string Value, string? Value2)[]
        {
            ("My Favorites", SmartListField.Rating, SmartListOperator.GreaterThan, "3", null),
            ("Recently Added", SmartListField.Added, SmartListOperator.WithinLastDays, "14", null),
            ("Recently Read", SmartListField.Opened, SmartListOperator.WithinLastDays, "14", null),
            ("Never Read", SmartListField.ReadPercentage, SmartListOperator.LessThan, "10", null),
            ("Reading", SmartListField.ReadPercentage, SmartListOperator.InRange, "10", "95"),
            ("Read", SmartListField.ReadPercentage, SmartListOperator.GreaterThan, "95", null),
            ("Missing Files", SmartListField.IsMissing, SmartListOperator.Is, "true", null),
            ("Duplicate Candidates", SmartListField.Duplicate, SmartListOperator.Is, "true", null),
        };

        int sortOrder = 0;
        foreach (var (name, field, op, value, value2) in systemLists)
        {
            context.SmartLists.Add(new SmartList
            {
                Name = name,
                IsSystem = true,
                SortOrder = sortOrder++,
                RootGroup = new SmartListConditionGroup
                {
                    Mode = SmartListGroupMode.And,
                    Conditions =
                    {
                        new() { Field = field, Operator = op, Value = value, Value2 = value2, SortOrder = 0 },
                    },
                },
            });
        }

        context.SaveChanges();
    }
}
