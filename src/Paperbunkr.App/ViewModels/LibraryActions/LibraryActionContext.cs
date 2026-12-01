using System;
using System.Collections.Generic;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels.LibraryActions;

public enum LibraryActionSurface
{
    Menu,
    Bar,
}

public sealed record LibraryTarget(bool IsSeries, IReadOnlyList<int> Ids)
{
    public int Count => Ids.Count;

    public static LibraryTarget Issues(IReadOnlyList<int> ids) => new(false, ids);

    public static LibraryTarget Series(IReadOnlyList<int> ids) => new(true, ids);

    public static readonly LibraryTarget None = new(false, Array.Empty<int>());
}

public sealed class LibraryActionContext
{
    public required LibraryActionSurface Surface { get; init; }

    public required LibraryTarget Target { get; init; }

    public IssueListRow? Row { get; init; }

    public SeriesCardSample? Card { get; init; }

    public required int AnchorId { get; init; }

    public bool IsRemote { get; init; }

    public bool HasFile { get; init; }

    public required IReadOnlyList<int> SeriesIds { get; init; }

    public bool IsSeries => Target.IsSeries;

    public int Count => Target.Count;

    public bool IsMulti => Target.Count > 1;

    public bool IsMenu => Surface == LibraryActionSurface.Menu;
}
