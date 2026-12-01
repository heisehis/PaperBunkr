using Microsoft.EntityFrameworkCore;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.VirtualTags;

namespace Paperbunkr.Data.SmartLists;

internal static class SmartListQueryBuilder
{
    public sealed class LibrarySnapshot
    {
        public required IReadOnlyList<Issue> Issues { get; init; }
        public HashSet<int>? DuplicateIds { get; init; }
        public Dictionary<int, VirtualTagDefinition>? VirtualTags { get; init; }

        public Dictionary<SeriesStatistics.Key, SeriesStatistics.Stats>? SeriesStats { get; init; }
    }

    private static bool IsSeriesStatField(SmartListField field) =>
        field is SmartListField.SeriesLastNumber or SmartListField.SeriesMaxYear or SmartListField.SeriesMaxCount or SmartListField.SeriesMaxGapSize
            or SmartListField.SeriesLastAddedTime or SmartListField.SeriesLastOpenedTime or SmartListField.SeriesLastPublishedTime or SmartListField.SeriesLastReleasedTime;

    public static LibrarySnapshot LoadSnapshot(PaperbunkrDbContext ctx, IReadOnlyCollection<SmartListCondition> conditions)
    {
        bool needsCustomValues = conditions.Any(c => c.Field is SmartListField.CustomValue or SmartListField.HasCustomValues or SmartListField.SameXDifferentY);

        var query = ctx.Issues
            .Include(i => i.Series)
            .Include(i => i.MetadataProposals)
            .Include(i => i.Tags)
            .AsSplitQuery();

        if (needsCustomValues)
        {
            query = query.Include(i => i.CustomValues).AsSplitQuery();
        }

        var issues = query.ToList();

        if (conditions.Any(c => c.Field == SmartListField.Continuity))
        {
            ctx.Series.Include(s => s.ContinuityMemberships).ThenInclude(m => m.Continuity).AsSplitQuery().Load();
        }

        HashSet<int>? duplicateIds = conditions.Any(c => c.Field == SmartListField.Duplicate)
            ? DuplicateIssueIds(issues)
            : null;

        Dictionary<int, VirtualTagDefinition>? virtualTags = conditions.Any(c => c.Field == SmartListField.VirtualTag)
            ? ctx.VirtualTagDefinitions.Where(v => v.IsEnabled).ToDictionary(v => v.Id)
            : null;

        var seriesStats = conditions.Any(c => IsSeriesStatField(c.Field)) ? SeriesStatistics.Compute(issues) : null;

        return new LibrarySnapshot { Issues = issues, DuplicateIds = duplicateIds, VirtualTags = virtualTags, SeriesStats = seriesStats };
    }

    public static List<Issue> Evaluate(LibrarySnapshot snapshot, SmartList list)
    {
        var evalContext = new EvalContext(snapshot.DuplicateIds, snapshot.VirtualTags, snapshot.SeriesStats, SameXGroups(snapshot.Issues, list.RootGroup));
        return snapshot.Issues.Where(i => EvaluateGroup(i, list.RootGroup, evalContext)).ToList();
    }

    public static List<Issue> Build(PaperbunkrDbContext ctx, SmartList list) =>
        Evaluate(LoadSnapshot(ctx, Flatten(list.RootGroup).ToList()), list);

    public static int MatchCount(PaperbunkrDbContext ctx, SmartList list) => Build(ctx, list).Count;

    public static Dictionary<int, int> MatchCounts(PaperbunkrDbContext ctx, IReadOnlyCollection<SmartList> lists)
    {
        var union = lists.SelectMany(l => Flatten(l.RootGroup)).ToList();
        var snapshot = LoadSnapshot(ctx, union);
        return lists.ToDictionary(l => l.Id, l => Evaluate(snapshot, l).Count);
    }

    public static IEnumerable<SmartListCondition> Flatten(SmartListConditionGroup group)
    {
        foreach (var condition in group.Conditions)
        {
            yield return condition;
        }

        foreach (var child in group.ChildGroups)
        {
            foreach (var condition in Flatten(child))
            {
                yield return condition;
            }
        }
    }

    private sealed record EvalContext(
        HashSet<int>? DuplicateIds,
        Dictionary<int, VirtualTagDefinition>? VirtualTags,
        Dictionary<SeriesStatistics.Key, SeriesStatistics.Stats>? SeriesStats = null,
        Dictionary<object, HashSet<int>>? SameXIds = null);

    private static Dictionary<object, HashSet<int>>? SameXGroups(IReadOnlyList<Issue> issues, SmartListConditionGroup root)
    {
        var conditions = Flatten(root).Where(c => c.Field == SmartListField.SameXDifferentY).ToList();
        if (conditions.Count == 0)
        {
            return null;
        }

        var groups = new Dictionary<object, HashSet<int>>(ReferenceEqualityComparer.Instance);
        foreach (var condition in conditions)
        {
            groups[condition] = SameXDifferentY.Compute(issues, condition.Value, condition.Value2);
        }

        return groups;
    }

    private static bool EvaluateGroup(Issue issue, SmartListConditionGroup group, EvalContext ctx)
    {
        IEnumerable<bool> results = group.Conditions
            .OrderBy(c => c.SortOrder)
            .Select(c => EvaluateCondition(issue, c, ctx) ^ c.Not)
            .Concat(group.ChildGroups
                .OrderBy(g => g.SortOrder)
                .Select(g => EvaluateGroup(issue, g, ctx)));

        return group.Mode == SmartListGroupMode.Or ? results.Any(r => r) : results.All(r => r);
    }

    private static bool EvaluateCondition(Issue issue, SmartListCondition condition, EvalContext ctx)
    {
        if (condition.Field == SmartListField.Duplicate)
        {
            bool isDuplicate = ctx.DuplicateIds?.Contains(issue.Id) ?? false;
            return condition.Operator == SmartListOperator.IsNot ? !isDuplicate : isDuplicate;
        }

        if (IsSeriesStatField(condition.Field))
        {
            if (condition.Field is SmartListField.SeriesLastAddedTime or SmartListField.SeriesLastOpenedTime or SmartListField.SeriesLastPublishedTime or SmartListField.SeriesLastReleasedTime)
                return SmartListLeafEvaluator.EvaluateDate(SeriesDateValue(issue, condition.Field, ctx.SeriesStats), condition);
            return SmartListLeafEvaluator.EvaluateNumber(SeriesStatValue(issue, condition.Field, ctx.SeriesStats), condition);
        }

        if (condition.Field == SmartListField.SameXDifferentY)
        {
            bool flagged = ctx.SameXIds is not null && ctx.SameXIds.TryGetValue(condition, out var ids) && ids.Contains(issue.Id);
            return condition.Operator == SmartListOperator.IsNot ? !flagged : flagged;
        }

        if (condition.Field == SmartListField.HasProposedValue)
        {
            bool has = ProposedValues.Has(issue, ProposedValues.ParseFields(condition.Value));
            return condition.Operator == SmartListOperator.IsNot ? !has : has;
        }

        if (condition.Field == SmartListField.CustomValue)
        {
            return EvaluateCustomValue(issue, condition);
        }

        if (condition.Field == SmartListField.VirtualTag)
        {
            return EvaluateVirtualTag(issue, condition, ctx.VirtualTags);
        }

        if (condition.Field == SmartListField.AllProperties)
        {
            return EvaluateAllProperties(issue, condition);
        }

        var definition = SmartListCatalog.Definitions[condition.Field];
        return definition.DataType switch
        {
            SmartListDataType.Text => SmartListLeafEvaluator.EvaluateText(SmartListCatalog.TextSelectors[condition.Field](issue), condition),
            SmartListDataType.Number => SmartListLeafEvaluator.EvaluateNumber(SmartListCatalog.NumberSelectors[condition.Field](issue), condition),
            SmartListDataType.Toggle => SmartListLeafEvaluator.EvaluateToggle(SmartListCatalog.ToggleSelectors[condition.Field](issue), condition),
            SmartListDataType.Date => SmartListLeafEvaluator.EvaluateDate(SmartListCatalog.DateSelectors[condition.Field](issue), condition),
            _ => false,
        };
    }

    private static bool EvaluateAllProperties(Issue issue, SmartListCondition condition) =>
        SearchFieldBundleCatalog.For(condition.SearchMode)(issue)
            .Any(value => SmartListLeafEvaluator.EvaluateText(value ?? string.Empty, condition));

    private static bool EvaluateCustomValue(Issue issue, SmartListCondition c)
    {
        var match = issue.CustomValues.FirstOrDefault(cv => cv.Name == c.CustomValueName);

        if (PluginFieldTypeRegistry.TryGet(c.CustomValueName, out var pluginField) && pluginField.Type != SmartListDataType.Text)
        {
            string? raw = match?.Value;
            return pluginField.Type switch
            {
                SmartListDataType.Number => float.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n)
                                            && SmartListLeafEvaluator.EvaluateNumber(n, c),
                SmartListDataType.Date => DateTime.TryParseExact(raw, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateTime d)
                                          && SmartListLeafEvaluator.EvaluateDate(d, c),
                SmartListDataType.Toggle => bool.TryParse(raw, out bool b) && SmartListLeafEvaluator.EvaluateToggle(b, c),
                _ => false,
            };
        }

        return SmartListLeafEvaluator.EvaluateText(match?.Value ?? string.Empty, c);
    }

    private static float SeriesStatValue(Issue issue, SmartListField field, Dictionary<SeriesStatistics.Key, SeriesStatistics.Stats>? stats)
    {
        if (stats is null || !stats.TryGetValue(SeriesStatistics.KeyOf(issue), out var s))
        {
            return -1f;
        }

        return field switch
        {
            SmartListField.SeriesLastNumber => s.LastNumber,
            SmartListField.SeriesMaxYear => s.MaxYear,
            SmartListField.SeriesMaxCount => s.MaxCount,
            _ => s.MaxGapSize,
        };
    }

    private static DateTime? SeriesDateValue(Issue issue, SmartListField field, Dictionary<SeriesStatistics.Key, SeriesStatistics.Stats>? stats)
    {
        if (stats is null || !stats.TryGetValue(SeriesStatistics.KeyOf(issue), out var s)) return null;
        return field switch
        {
            SmartListField.SeriesLastAddedTime => s.LastAdded,
            SmartListField.SeriesLastOpenedTime => s.LastOpened,
            SmartListField.SeriesLastPublishedTime => s.LastPublished,
            _ => s.LastReleased,
        };
    }

    private static bool EvaluateVirtualTag(Issue issue, SmartListCondition c, Dictionary<int, VirtualTagDefinition>? virtualTags)
    {
        if (c.VirtualTagId is not int id || virtualTags is null || !virtualTags.TryGetValue(id, out var tag))
        {
            return false;
        }

        string value = VirtualTagTemplateEvaluator.Evaluate(tag.CaptionFormat, issue, issue.Series);
        return SmartListLeafEvaluator.EvaluateText(value, c);
    }

    public static HashSet<int> DuplicateIssueIds(IReadOnlyCollection<Issue> issues)
    {
        var byMetadata = issues
            .GroupBy(i => (i.SeriesId, i.Format, i.Count, i.EffectiveNumber(), i.EffectiveVolume(), i.LanguageISO, i.EffectiveYear(), i.Month, i.Day))
            .Where(g => g.Count() > 1)
            .SelectMany(g => g);

        var byPath = issues
            .Where(i => !string.IsNullOrEmpty(i.FilePath))
            .GroupBy(i => i.FilePath)
            .Where(g => g.Count() > 1)
            .SelectMany(g => g);

        return byMetadata.Concat(byPath).Select(i => i.Id).ToHashSet();
    }

    public static List<List<Issue>> BuildDuplicateGroups(IReadOnlyCollection<Issue> issues)
    {
        var list = issues as IReadOnlyList<Issue> ?? issues.ToList();
        int n = list.Count;
        var parent = new int[n];
        for (int i = 0; i < n; i++)
        {
            parent[i] = i;
        }

        int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }

            return x;
        }

        void Union(int a, int b)
        {
            a = Find(a);
            b = Find(b);
            if (a != b)
            {
                parent[a] = b;
            }
        }

        var byMetadata = new Dictionary<(int, string?, int?, string?, string?, string?, int?, int?, int?), List<int>>();
        var byPath = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < n; i++)
        {
            var issue = list[i];
            var key = (issue.SeriesId, issue.Format, issue.Count, issue.EffectiveNumber(), issue.EffectiveVolume(), issue.LanguageISO, issue.EffectiveYear(), issue.Month, issue.Day);
            if (!byMetadata.TryGetValue(key, out var metaIndexes))
            {
                byMetadata[key] = metaIndexes = new List<int>();
            }

            metaIndexes.Add(i);

            if (!string.IsNullOrEmpty(issue.FilePath))
            {
                if (!byPath.TryGetValue(issue.FilePath, out var pathIndexes))
                {
                    byPath[issue.FilePath] = pathIndexes = new List<int>();
                }

                pathIndexes.Add(i);
            }
        }

        foreach (var indexes in byMetadata.Values.Where(g => g.Count > 1))
        {
            for (int k = 1; k < indexes.Count; k++)
            {
                Union(indexes[0], indexes[k]);
            }
        }

        foreach (var indexes in byPath.Values.Where(g => g.Count > 1))
        {
            for (int k = 1; k < indexes.Count; k++)
            {
                Union(indexes[0], indexes[k]);
            }
        }

        var clusters = new Dictionary<int, List<Issue>>();
        for (int i = 0; i < n; i++)
        {
            int root = Find(i);
            if (!clusters.TryGetValue(root, out var members))
            {
                clusters[root] = members = new List<Issue>();
            }

            members.Add(list[i]);
        }

        return clusters.Values
            .Where(members => members.Count > 1)
            .Select(members => members
                .OrderBy(i => i.FileIsMissing)
                .ThenByDescending(i => i.FileSize ?? -1)
                .ThenBy(i => i.AddedTime ?? DateTime.MaxValue)
                .ThenBy(i => i.Id)
                .ToList())
            .ToList();
    }
}
