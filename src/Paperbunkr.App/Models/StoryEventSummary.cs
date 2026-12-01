using System.Globalization;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Models;

public class StoryEventSummary
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public int MemberCount { get; init; }
    public string EventTypesLabel { get; init; } = string.Empty;
    public bool HasEventTypes => !string.IsNullOrWhiteSpace(EventTypesLabel);

    public int? StartYear { get; init; }

    public bool IsActive { get; init; }

    public string MetaLabel => StartYear is int year
        ? $"{year.ToString(CultureInfo.InvariantCulture)} · {MemberCount.ToString("N0", CultureInfo.CurrentCulture)}"
        : MemberCount.ToString("N0", CultureInfo.CurrentCulture);

    public required TwoStepConfirm DeleteConfirm { get; init; }
}
