using System;
using FluentIcons.Common;

namespace Paperbunkr.App.Models;

public sealed class ActivitySample
{
    public required string Label { get; init; }
    public required DateTime TimestampUtc { get; init; }
    public required Symbol Icon { get; init; }
}
