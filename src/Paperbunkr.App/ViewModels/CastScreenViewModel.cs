using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels.EntityPages;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public sealed record CastCard(ComicMetadataEntityKind Kind, int Id, string Name, string CountLabel, bool IsPinned, string? ImagePath, string? CoverKey, string Initials, ICommand OpenCommand)
{
    public bool HasImage => ImagePath is not null;
    public bool HasCover => ImagePath is null && CoverKey is not null;
    public bool ShowInitials => ImagePath is null && CoverKey is null;
    public string AccessibleName => $"{Name}, {CountLabel}{(IsPinned ? ", pinned" : string.Empty)}";
}

public partial class CastScreenViewModel : ViewModelBase, IContextMenuProvider
{
    public const string SortByAppearances = "Most appearances";
    public const string SortByName = "Name";
    public const string SortByRecent = "Recently read";

    private readonly Func<PaperbunkrDbContext> _contexts;
    private readonly Func<Action, Task> _dispatch;
    private IReadOnlyList<CastCard> _all = Array.Empty<CastCard>();
    private int _generation;

    public CastScreenViewModel(Func<PaperbunkrDbContext>? contexts = null, Func<Action, Task>? dispatch = null)
    {
        _contexts = contexts ?? PaperbunkrDb.CreateContext;
        _dispatch = dispatch ?? (async action => { if (Dispatcher.UIThread.CheckAccess()) action(); else await Dispatcher.UIThread.InvokeAsync(action); });
    }

    public Action<ComicMetadataEntityKind, int>? OpenEntity { get; set; }
    public Action<string>? ShowInLibrary { get; set; }
    public Action? CommandBoxRequested { get; set; }
    public Task LoadingTask { get; private set; } = Task.CompletedTask;

    public IReadOnlyList<string> SortNames { get; } = new[] { SortByAppearances, SortByName, SortByRecent };

    [ObservableProperty] private ComicMetadataEntityKind _kind = ComicMetadataEntityKind.Character;
    [ObservableProperty] private string _search = string.Empty;
    [ObservableProperty] private string _sortName = SortByAppearances;
    [ObservableProperty] private IReadOnlyList<CastCard> _pinned = Array.Empty<CastCard>();
    [ObservableProperty] private IReadOnlyList<CastCard> _everyone = Array.Empty<CastCard>();
    [ObservableProperty] private bool _isLoading;

    public bool ShowsCharacters => Kind == ComicMetadataEntityKind.Character;
    public bool ShowsTeams => Kind == ComicMetadataEntityKind.Team;
    public bool ShowsCreators => Kind == ComicMetadataEntityKind.Creator;
    public bool ShowsLocations => Kind == ComicMetadataEntityKind.Location;
    public bool HasPinned => Pinned.Count > 0;
    public string EveryoneHeading => HasPinned ? "Everyone" : KindPlural;
    public string EveryoneCount => Everyone.Count.ToString("N0");
    public string KindPlural => Kind switch
    {
        ComicMetadataEntityKind.Team => "Teams",
        ComicMetadataEntityKind.Creator => "Creators",
        ComicMetadataEntityKind.Location => "Locations",
        _ => "Characters",
    };
    public bool IsEmpty => !IsLoading && Everyone.Count == 0;
    public string EmptyText => Search.Trim().Length > 0 ? "No one by that name. Check the spelling or clear the search."
        : $"No {KindPlural.ToLowerInvariant()} yet. Scrape or tag your issues and they appear here.";

    private CastSort Sort => SortName == SortByName ? CastSort.Name : SortName == SortByRecent ? CastSort.RecentlyRead : CastSort.Appearances;

    partial void OnKindChanged(ComicMetadataEntityKind value)
    {
        foreach (string property in new[] { nameof(ShowsCharacters), nameof(ShowsTeams), nameof(ShowsCreators), nameof(ShowsLocations), nameof(KindPlural), nameof(EveryoneHeading), nameof(EmptyText) })
            OnPropertyChanged(property);
        _all = Array.Empty<CastCard>();
        Filter();
        Refresh();
    }

    partial void OnSortNameChanged(string value) => Refresh();
    partial void OnSearchChanged(string value) => Filter();

    public void Refresh()
    {
        int generation = ++_generation;
        var kind = Kind;
        var sort = Sort;
        IsLoading = true;
        LoadingTask = Task.Run(async () =>
        {
            List<CastCard> cards;
            try
            {
                using var context = _contexts();
                cards = CastQuery.List(context, kind, sort).Select(Card).ToList();
            }
            catch (Exception)
            {
                cards = new List<CastCard>();
            }

            await _dispatch(() =>
            {
                if (generation != _generation) return;
                _all = cards;
                IsLoading = false;
                Filter();
            });
        });
    }

    private CastCard Card(CastMember member)
    {
        var image = EntityImageResolver.Choose(member.Name, member.CustomImagePath, member.ImageUrl, member.FirstIssueId);
        return new CastCard(member.Kind, member.Id, member.Name, EntityPageText.Count(member.Count, "issue", "issues"), member.IsPinned, image.Path,
            EntityTileItem.CoverKeyFor(image.CoverIssueId), image.Initials, new RelayCommand(() => OpenEntity?.Invoke(member.Kind, member.Id)));
    }

    private void Filter()
    {
        string query = Search.Trim();
        var shown = query.Length == 0 ? _all : _all.Where(c => c.Name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        Pinned = query.Length == 0 ? shown.Where(c => c.IsPinned).ToList() : Array.Empty<CastCard>();
        Everyone = shown;
        foreach (string property in new[] { nameof(HasPinned), nameof(EveryoneHeading), nameof(EveryoneCount), nameof(IsEmpty), nameof(EmptyText) })
            OnPropertyChanged(property);
    }

    [RelayCommand] private void ShowKind(ComicMetadataEntityKind kind) => Kind = kind;
    [RelayCommand] private void OpenCommandBox() => CommandBoxRequested?.Invoke();

    [RelayCommand]
    private void TogglePin(CastCard? card)
    {
        if (card is null) return;
        using (var context = _contexts()) EntityIdentity.SetPinned(context, card.Kind, card.Id, !card.IsPinned);
        Dispatcher.UIThread.Post(Refresh);
    }

    public IReadOnlyList<ContextMenuEntry>? BuildContextMenu(object? target) => target is CastCard card
        ? new List<ContextMenuEntry>
        {
            ContextMenuEntry.Item($"Open {card.Name}", card.OpenCommand),
            ContextMenuEntry.Item(card.IsPinned ? "Unpin" : "Pin", TogglePinCommand, card),
            ContextMenuEntry.Item("Show in Library", new RelayCommand(() => ShowInLibrary?.Invoke(card.Name))),
        }
        : null;
}
