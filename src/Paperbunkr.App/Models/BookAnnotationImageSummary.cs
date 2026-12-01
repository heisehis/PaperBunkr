using System;

namespace Paperbunkr.App.Models;

public sealed class BookAnnotationImageSummary
{
    public int Id { get; init; }

    public int PageIndex { get; init; }

    public string ImagePath { get; init; } = string.Empty;

    public string? Note { get; init; }

    public DateTime CreatedTime { get; init; }
}
