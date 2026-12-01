using Paperbunkr.App.ViewModels;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public class SmartListSummary
{
    public int Id { get; init; }

    public string Name { get; init; } = string.Empty;

    public int MatchCount { get; init; }

    public bool IsActive { get; init; }

    public SmartListTargetKind TargetKind { get; init; }

    public TwoStepConfirm? DeleteConfirm { get; init; }
}
