using Avalonia.Media;

namespace Paperbunkr.App.Models;

public sealed class ContinuityPosterItem
{
    public SeriesCardSample? Card { get; init; }

    public required string Name { get; init; }

    public required string Years { get; init; }

    public bool IsPlaceholder { get; init; }

    public string? Url { get; init; }

    public bool ArrowBefore { get; init; }

    public bool IsSeries => Card is not null;

    public bool HasYears => !string.IsNullOrEmpty(Years);

    public IBrush CoverBrush => Card?.CoverBrush ?? SeriesCardSample.CoverBrushFor(Name);

    public string AutomationName => IsPlaceholder ? $"{Name}, not in your library, open on comics.org" : Name;
}

public sealed class ContinuityRunRow
{
    public required string Label { get; init; }

    public required System.Collections.Generic.IReadOnlyList<ContinuityPosterItem> Posters { get; init; }
}
