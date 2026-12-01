using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Paperbunkr.App.Models;

public sealed partial class ActivityAlert : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();

    public required ActivityAlertSeverity Severity { get; init; }

    public required string Title { get; init; }

    public string? Detail { get; init; }

    public string? ActionLabel { get; init; }

    public ActivityLink? ActionLink { get; init; }

    public string DedupeKey { get; init; } = Guid.NewGuid().ToString();

    [ObservableProperty]
    private DateTime _createdUtc = DateTime.UtcNow;
}
