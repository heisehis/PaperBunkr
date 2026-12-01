using System.Globalization;
using Paperbunkr.App.ViewModels;

namespace Paperbunkr.App.Models;

public sealed record ContinuitySummary(int Id, string Name, string? Publisher, int SeriesCount, bool IsActive = false)
{
    public TwoStepConfirm? DeleteConfirm { get; init; }

    public int IssueCount { get; init; }

    public string IssueCountLabel => IssueCount.ToString("N0", CultureInfo.CurrentCulture);

    public bool HasPublisher => !string.IsNullOrWhiteSpace(Publisher);
}
