using System.Collections.Generic;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.Models;

public partial class SmartListSummary : ObservableObject
{
    public int Id { get; init; }

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private int _matchCount;

    [ObservableProperty]
    private bool _isActive;

    [ObservableProperty]
    private bool _isDirty;

    public SmartListTargetKind TargetKind { get; init; }

    public bool IsSystem { get; init; }

    public bool IsPinned { get; init; }

    public bool IsPlugin => Id < 0;

    public IBrush ChipBrush { get; init; } = Brushes.Gray;

    public string Description { get; init; } = string.Empty;

    public string CountNoun { get; init; } = "issues";

    public IReadOnlyList<SmartResultCard> Covers { get; init; } = [];

    public SmartResultCard? FrontCover => Covers.Count > 0 ? Covers[0] : null;

    public SmartResultCard? MiddleCover => Covers.Count > 1 ? Covers[1] : null;

    public SmartResultCard? BackCover => Covers.Count > 2 ? Covers[2] : null;

    public bool IsNewTile { get; init; }

    public bool IsListTile => !IsNewTile;
}
