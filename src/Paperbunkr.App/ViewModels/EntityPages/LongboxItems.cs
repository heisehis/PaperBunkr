using System.Collections.Generic;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels.EntityPages;

public sealed record FactChip(string Label, ICommand? Command, string? ImagePath, string Initials, bool HasAvatar, string Tip = "")
{
    public bool HasImage => ImagePath is not null;
    public bool ShowInitials => HasAvatar && !HasImage;
}

public sealed record FactGroup(string Title, IReadOnlyList<FactChip> Chips, bool Grows);

public sealed record DebutFact(string Title, string Name, string Detail, string? CoverKey, string? ImageUrl, ICommand? Command)
{
    public bool HasCover => CoverKey is not null;
    public bool HasImage => CoverKey is not null || ImageUrl is not null;
    public bool HasRemote => CoverKey is null && ImageUrl is not null;
}

public sealed record CardRow(string Label, string Value);

public sealed record TimelineCover(int IssueId, string Title, string? CoverKey, bool IsRead, double Progress, bool IsNext, ICommand OpenCommand)
{
    public bool IsPartial => !IsRead && Progress > 0;
    public int Layer => IsNext ? 1 : 0;
    public double ProgressPercent => Progress * 100;
    public string AccessibleName => $"{Title}, {(IsRead ? "read" : IsPartial ? "in progress" : "unread")}";
}

public sealed record TimelineYear(string Label, string ReadLabel, IReadOnlyList<TimelineCover> Covers, int Missing, string MissingTip, ICommand? MissingCommand, string GapLabel)
{
    public bool IsGap => GapLabel.Length > 0;
    public bool HasMissing => Missing > 0;
}

public sealed partial class MissingItem : ObservableObject
{
    public MissingItem(EntityCatalogEntry entry, string title, string caption, ICommand toggle, ICommand view)
    {
        Entry = entry;
        Title = title;
        Caption = caption;
        ToggleCommand = toggle;
        ViewCommand = view;
        _isWanted = entry.IsWanted;
    }

    public EntityCatalogEntry Entry { get; }
    public string Title { get; }
    public string Caption { get; }
    public string? ImageUrl => Entry.Issue.ImageUrl;
    public ICommand ToggleCommand { get; }
    public ICommand ViewCommand { get; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(ActionName))] private bool _isWanted;
    public string ActionName => IsWanted ? $"Remove {Title} from Wanted" : $"Add {Title} to Wanted";
}

public enum MissingFilter { All, MainSeries, Elsewhere, Wanted }

public enum GraphRelation { None, Ally, Enemy }

public sealed record GraphNode(EntityTileItem Tile, int Shared, GraphRelation Relation);

public sealed record SharedIssueRow(int IssueId, string Title, string Detail, string? CoverKey, ICommand OpenCommand);

public sealed record MergeCandidate(int Id, string Name, string Detail, ICommand ChooseCommand);
