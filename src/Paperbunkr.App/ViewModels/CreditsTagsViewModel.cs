using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata.Manga;

namespace Paperbunkr.App.ViewModels;

public sealed record CreditLine(string Label, IReadOnlyList<TagPillViewModel> Chips);

public sealed record TagSubGroup(string Title, IReadOnlyList<TagPillViewModel> Chips);

public sealed record TagCategoryBlock(string Title, IReadOnlyList<TagPillViewModel> Chips, IReadOnlyList<TagSubGroup> SubGroups)
{
    public bool HasChips => Chips.Count > 0;
}

public partial class CreditsTagsViewModel : ViewModelBase
{
    public const int GenreCap = 6;
    public const int CharacterCap = 5;
    public const int TeamCap = 3;
    public const int LocationCap = 2;
    public const int ExpandedEntityCap = 60;

    public const string GenresTitle = "Genres";
    public const string ThemesTitle = "Themes";
    public const string SettingsTitle = "Settings";
    public const string TagsTitle = "Tags";

    private IReadOnlyList<TagPillViewModel> _genres = Array.Empty<TagPillViewModel>();
    private IReadOnlyList<TagPillViewModel> _tags = Array.Empty<TagPillViewModel>();
    private IReadOnlyList<TagPillViewModel> _characters = Array.Empty<TagPillViewModel>();
    private IReadOnlyList<TagPillViewModel> _teams = Array.Empty<TagPillViewModel>();
    private IReadOnlyList<TagPillViewModel> _locations = Array.Empty<TagPillViewModel>();
    private IReadOnlyList<TagPillViewModel> _hidden = Array.Empty<TagPillViewModel>();

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private IssueTagWeight _minimumWeight = IssueTagWeight.Unset;

    [ObservableProperty]
    private bool _showSpoilers;

    [ObservableProperty]
    private bool _showHidden;

    [ObservableProperty]
    private bool _showAllEntities;

    public ObservableCollection<CreditLine> ShortCredits { get; } = new();

    public ObservableCollection<CreditLine> AllCredits { get; } = new();

    public ObservableCollection<TagPillViewModel> ShortTags { get; } = new();

    public ObservableCollection<TagPillViewModel> ShortCharacters { get; } = new();

    public ObservableCollection<TagPillViewModel> ShortPlaces { get; } = new();

    public ObservableCollection<TagCategoryBlock> Categories { get; } = new();

    public ObservableCollection<TagCategoryBlock> EntityBlocks { get; } = new();

    public ObservableCollection<TagPillViewModel> HiddenTags { get; } = new();

    public int MoreTags { get; private set; }

    public int MoreCharacters { get; private set; }

    public int MorePlaces { get; private set; }

    public int MoreEntities { get; private set; }

    public bool HasMoreTags => MoreTags > 0;

    public bool HasMoreCharacters => MoreCharacters > 0;

    public bool HasMorePlaces => MorePlaces > 0;

    public bool HasMoreEntities => MoreEntities > 0;

    public string MoreTagsLabel => $"+{MoreTags} more";

    public string MoreCharactersLabel => $"+{MoreCharacters} more";

    public string MorePlacesLabel => $"+{MorePlaces} more";

    public string MoreEntitiesLabel => $"+{MoreEntities} more";

    public bool HasCredits => AllCredits.Count > 0;

    public bool HasTags => _genres.Count + _tags.Count > 0;

    public bool HasShortTags => ShortTags.Count > 0;

    public bool HasCharacters => _characters.Count > 0;

    public bool HasPlaces => _teams.Count + _locations.Count > 0;

    public bool HasContent => HasCredits || HasTags || HasCharacters || HasPlaces || _hidden.Count > 0;

    public int SpoilerCount => _genres.Concat(_tags).Count(p => p.IsSpoiler);

    public bool HasSpoilers => SpoilerCount > 0;

    public string SpoilerLabel => $"{(ShowSpoilers ? "Hide" : "Show")} {SpoilerCount} spoiler{(SpoilerCount == 1 ? "" : "s")}";

    public bool HasWeights => _genres.Concat(_tags).Any(p => p.IsWeighted);

    public bool IsFilterAll => MinimumWeight == IssueTagWeight.Unset;

    public bool IsFilterRecurrent => MinimumWeight == IssueTagWeight.Recurrent;

    public bool IsFilterDefining => MinimumWeight == IssueTagWeight.Defining;

    public bool IsFilterCore => MinimumWeight == IssueTagWeight.Core;

    public bool HasHiddenTags => _hidden.Count > 0;

    public string HiddenLabel => ShowHidden ? $"Hide {_hidden.Count} import ID{(_hidden.Count == 1 ? "" : "s")}" : $"{_hidden.Count} import ID{(_hidden.Count == 1 ? "" : "s")} hidden";

    public string OpenLabel => IsOpen ? "Show less" : "Show more";

    public void Load(
        IReadOnlyList<CreditLine> shortCredits,
        IReadOnlyList<CreditLine> allCredits,
        IReadOnlyList<TagPillViewModel> genres,
        IReadOnlyList<TagPillViewModel> tags,
        IReadOnlyList<TagPillViewModel> hiddenTags,
        IReadOnlyList<TagPillViewModel> characters,
        IReadOnlyList<TagPillViewModel> teams,
        IReadOnlyList<TagPillViewModel> locations)
    {
        _genres = genres;
        _tags = tags;
        _hidden = hiddenTags;
        _characters = characters;
        _teams = teams;
        _locations = locations;
        ShowHidden = false;
        ShowSpoilers = false;
        ShowAllEntities = false;
        Replace(ShortCredits, shortCredits);
        Replace(AllCredits, allCredits);
        Replace(HiddenTags, Array.Empty<TagPillViewModel>());
        RebuildTags();
        RebuildEntities();
        OnPropertyChanged(nameof(HasCredits));
        OnPropertyChanged(nameof(HasContent));
        OnPropertyChanged(nameof(HasHiddenTags));
        OnPropertyChanged(nameof(HiddenLabel));
    }

    partial void OnIsOpenChanged(bool value) => OnPropertyChanged(nameof(OpenLabel));

    partial void OnMinimumWeightChanged(IssueTagWeight value)
    {
        OnPropertyChanged(nameof(IsFilterAll));
        OnPropertyChanged(nameof(IsFilterRecurrent));
        OnPropertyChanged(nameof(IsFilterDefining));
        OnPropertyChanged(nameof(IsFilterCore));
        RebuildTags();
    }

    partial void OnShowSpoilersChanged(bool value)
    {
        foreach (var pill in _genres.Concat(_tags))
        {
            pill.IsRevealed = value;
        }

        OnPropertyChanged(nameof(SpoilerLabel));
    }

    partial void OnShowHiddenChanged(bool value)
    {
        Replace(HiddenTags, value ? _hidden : Array.Empty<TagPillViewModel>());
        OnPropertyChanged(nameof(HiddenLabel));
    }

    partial void OnShowAllEntitiesChanged(bool value) => RebuildEntities();

    [RelayCommand]
    private void ToggleOpen() => IsOpen = !IsOpen;

    [RelayCommand]
    private void SetFilter(string? weight) =>
        MinimumWeight = Enum.TryParse<IssueTagWeight>(weight, ignoreCase: true, out var parsed) ? parsed : IssueTagWeight.Unset;

    [RelayCommand]
    private void ToggleSpoilers() => ShowSpoilers = !ShowSpoilers;

    [RelayCommand]
    private void ToggleHidden() => ShowHidden = !ShowHidden;

    [RelayCommand]
    private void ShowEveryEntity() => ShowAllEntities = true;

    private void RebuildTags()
    {
        bool Passes(TagPillViewModel pill) => MinimumWeight == IssueTagWeight.Unset || pill.Weight >= MinimumWeight;

        var byCategory = new Dictionary<string, List<(TagPillViewModel Pill, IReadOnlyList<string> Path)>>(StringComparer.OrdinalIgnoreCase);

        void Add(string title, TagPillViewModel pill, IReadOnlyList<string> path)
        {
            if (!byCategory.TryGetValue(title, out var list))
            {
                byCategory[title] = list = new();
            }

            list.Add((pill, path));
        }

        foreach (var pill in _genres.Where(Passes))
        {
            Add(GenresTitle, pill, Array.Empty<string>());
        }

        foreach (var pill in _tags.Where(Passes))
        {
            var path = TagCategoryPath.Split(pill.Category);
            string title = path.Count == 0
                || path[0].Equals(TagCategoryPath.Uncategorized, StringComparison.OrdinalIgnoreCase)
                || path[0].Equals("Genre", StringComparison.OrdinalIgnoreCase)
                    ? TagsTitle
                    : path[0];
            Add(title, pill, title == TagsTitle ? Array.Empty<string>() : path.Skip(1).ToList());
        }

        static int Rank(string title) => title switch
        {
            GenresTitle => 0,
            ThemesTitle => 1,
            SettingsTitle => 2,
            TagsTitle => 4,
            _ => 3,
        };

        var blocks = new List<TagCategoryBlock>();
        foreach (var (title, entries) in byCategory.OrderBy(c => Rank(c.Key)).ThenBy(c => c.Key, StringComparer.OrdinalIgnoreCase))
        {
            var shared = entries
                .Where(e => e.Path.Count > 0)
                .GroupBy(e => e.Path[0], StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var top = new List<TagPillViewModel>();
            var subs = new Dictionary<string, List<TagPillViewModel>>(StringComparer.OrdinalIgnoreCase);
            foreach (var (pill, path) in Ordered(entries))
            {
                if (path.Count > 0 && shared.Contains(path[0]))
                {
                    pill.Parent = path.Count > 1 ? path[^1] : null;
                    if (!subs.TryGetValue(path[0], out var list))
                    {
                        subs[path[0]] = list = new();
                    }

                    list.Add(pill);
                }
                else
                {
                    pill.Parent = path.Count > 0 ? path[^1] : null;
                    top.Add(pill);
                }
            }

            blocks.Add(new TagCategoryBlock(title, top, subs.OrderBy(s => s.Key, StringComparer.OrdinalIgnoreCase).Select(s => new TagSubGroup(s.Key, s.Value)).ToList()));
        }

        Replace(Categories, blocks);

        var shortList = _genres.Concat(_tags.Where(p => TagCategoryPath.Split(p.Category) is [ThemesTitle, ..]))
            .Where(p => !p.IsSpoiler)
            .Where(Passes)
            .OrderByDescending(p => p.Weight)
            .Take(GenreCap)
            .ToList();
        if (shortList.Count < GenreCap)
        {
            shortList.AddRange(_tags.Where(p => !p.IsSpoiler && Passes(p) && !shortList.Contains(p))
                .OrderByDescending(p => p.Weight)
                .Take(GenreCap - shortList.Count));
        }

        Replace(ShortTags, shortList);
        MoreTags = _genres.Count + _tags.Count - shortList.Count;
        OnPropertyChanged(nameof(MoreTags));
        OnPropertyChanged(nameof(HasMoreTags));
        OnPropertyChanged(nameof(MoreTagsLabel));
        OnPropertyChanged(nameof(HasTags));
        OnPropertyChanged(nameof(HasShortTags));
        OnPropertyChanged(nameof(HasWeights));
        OnPropertyChanged(nameof(HasSpoilers));
        OnPropertyChanged(nameof(SpoilerCount));
        OnPropertyChanged(nameof(SpoilerLabel));
    }

    private static IEnumerable<(TagPillViewModel Pill, IReadOnlyList<string> Path)> Ordered(
        IEnumerable<(TagPillViewModel Pill, IReadOnlyList<string> Path)> entries) =>
        entries.OrderByDescending(e => e.Pill.Weight).ThenBy(e => e.Pill.Value, StringComparer.OrdinalIgnoreCase);

    private void RebuildEntities()
    {
        Replace(ShortCharacters, _characters.Take(CharacterCap).ToList());
        MoreCharacters = Math.Max(0, _characters.Count - CharacterCap);
        var places = _teams.Take(TeamCap).Concat(_locations.Take(LocationCap)).ToList();
        Replace(ShortPlaces, places);
        MorePlaces = _teams.Count + _locations.Count - places.Count;

        var blocks = new List<TagCategoryBlock>();
        int hiddenCount = 0;
        foreach (var (title, chips) in new[] { ("Characters", _characters), ("Teams", _teams), ("Locations", _locations) })
        {
            if (chips.Count == 0)
            {
                continue;
            }

            var shown = ShowAllEntities ? chips : chips.Take(ExpandedEntityCap).ToList();
            hiddenCount += chips.Count - shown.Count;
            blocks.Add(new TagCategoryBlock(title, shown, Array.Empty<TagSubGroup>()));
        }

        Replace(EntityBlocks, blocks);
        MoreEntities = hiddenCount;
        OnPropertyChanged(nameof(MoreCharacters));
        OnPropertyChanged(nameof(HasMoreCharacters));
        OnPropertyChanged(nameof(MoreCharactersLabel));
        OnPropertyChanged(nameof(MorePlaces));
        OnPropertyChanged(nameof(HasMorePlaces));
        OnPropertyChanged(nameof(MorePlacesLabel));
        OnPropertyChanged(nameof(MoreEntities));
        OnPropertyChanged(nameof(HasMoreEntities));
        OnPropertyChanged(nameof(MoreEntitiesLabel));
        OnPropertyChanged(nameof(HasCharacters));
        OnPropertyChanged(nameof(HasPlaces));
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        target.Clear();
        foreach (var item in items)
        {
            target.Add(item);
        }
    }
}
