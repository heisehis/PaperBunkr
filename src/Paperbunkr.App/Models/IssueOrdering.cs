using System.Collections.Generic;
using System.Linq;
using cYo.Common.Text;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.Models;

public static class IssueOrdering
{
    public static IOrderedEnumerable<Issue> OrderByNumber(this IEnumerable<Issue> issues) =>
        issues.OrderBy(i => new TextNumberFloat(i.EffectiveNumber() ?? string.Empty));

    public static IOrderedEnumerable<Issue> OrderByRun(this IEnumerable<Issue> issues) =>
        issues
            .OrderBy(i => i.VolumeSortKey())
            .ThenBy(i => new TextNumberFloat(i.EffectiveNumber() ?? string.Empty));
}
