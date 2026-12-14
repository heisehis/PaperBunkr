using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.VirtualTags;

namespace Paperbunkr.App.ViewModels;

public partial class DetailBandViewModel : ViewModelBase, IContextMenuProvider
{
    IReadOnlyList<ContextMenuEntry>? IContextMenuProvider.BuildContextMenu(object? target) =>
        new TagPillContextMenuBuilder().Build(target);


    internal static readonly Regex JunkTagPattern = new(@"^CVDB\d+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly BulkFieldDescriptor WriterField = BulkFieldRegistry.Find("Writer");
    private static readonly BulkFieldDescriptor ArtistField = BulkFieldRegistry.Find("Penciller");
    private static readonly BulkFieldDescriptor TeamsField = BulkFieldRegistry.Find("Teams");
    private static readonly BulkFieldDescriptor LocationsField = BulkFieldRegistry.Find("Locations");

    private readonly Action<string> _goLibraryWithSearch;
    private readonly Action _goToDetailsTab;
    private readonly Action<int, IssueTagField, string, IssueTagWeight>? _reweightTag;
    public Action<ComicMetadataEntityKind, string>? OpenEntity { get; set; }

    public Func<IReadOnlyList<TagPillViewModel>, System.Threading.Tasks.Task>? FillChipImages { get; set; }

    private readonly List<TagPillViewModel> _entityChips = new();

    public DetailBandViewModel(Action<string>? goLibraryWithSearch = null, Action? goToDetailsTab = null, Action<int, IssueTagField, string, IssueTagWeight>? reweightTag = null)
    {
        _goLibraryWithSearch = goLibraryWithSearch ?? (_ => { });
        _goToDetailsTab = goToDetailsTab ?? (() => { });
        _reweightTag = reweightTag;
        Services.EntityChipImages.Changed += () => _ = FillChipImages?.Invoke(_entityChips.ToList());
    }

    [ObservableProperty]
    private string _statusText = string.Empty;

    [ObservableProperty]
    private string _publisherText = string.Empty;

    [ObservableProperty]
    private string _yearText = string.Empty;

    [ObservableProperty]
    private string _formatText = string.Empty;

    [ObservableProperty]
    private string _ageRatingText = string.Empty;

    [ObservableProperty]
    private string? _readingStatusValue;

    [ObservableProperty]
    private string? _languageIso;

    [ObservableProperty]
    private ReadingStatusPickerViewModel? _readingStatusPicker;

    public ObservableCollection<string> SpecialMarks { get; } = new();

    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusText);
    public bool HasPublisher => !string.IsNullOrWhiteSpace(PublisherText);
    public bool HasYear => !string.IsNullOrWhiteSpace(YearText);
    public bool HasFormat => !string.IsNullOrWhiteSpace(FormatText);
    public bool HasAgeRating => !string.IsNullOrWhiteSpace(AgeRatingText);
    public bool HasReadingStatus => !string.IsNullOrWhiteSpace(ReadingStatusValue);
    public bool HasLanguage => !string.IsNullOrWhiteSpace(LanguageIso);

    public bool ShowReadingStatusPicker => ReadingStatusPicker is not null;
    public bool ShowReadingStatusMark => ReadingStatusPicker is null && HasReadingStatus;

    partial void OnStatusTextChanged(string value) => OnPropertyChanged(nameof(HasStatus));
    partial void OnPublisherTextChanged(string value) => OnPropertyChanged(nameof(HasPublisher));
    partial void OnYearTextChanged(string value) => OnPropertyChanged(nameof(HasYear));
    partial void OnFormatTextChanged(string value) => OnPropertyChanged(nameof(HasFormat));
    partial void OnAgeRatingTextChanged(string value) => OnPropertyChanged(nameof(HasAgeRating));
    partial void OnReadingStatusValueChanged(string? value)
    {
        OnPropertyChanged(nameof(HasReadingStatus));
        OnPropertyChanged(nameof(ShowReadingStatusMark));
    }

    partial void OnLanguageIsoChanged(string? value) => OnPropertyChanged(nameof(HasLanguage));

    partial void OnReadingStatusPickerChanged(ReadingStatusPickerViewModel? value)
    {
        OnPropertyChanged(nameof(ShowReadingStatusPicker));
        OnPropertyChanged(nameof(ShowReadingStatusMark));
    }

    public void SetSpecialMarks(Data.Entities.Issue? issue, string? skip = null)
    {
        SpecialMarks.Clear();
        if (issue is not null)
        {
            foreach (var spec in Services.MarkResolver.Instance.ResolveSpecial(issue))
            {
                if (!string.IsNullOrWhiteSpace(spec.Text) && !string.Equals(spec.Text, skip, StringComparison.OrdinalIgnoreCase))
                {
                    SpecialMarks.Add(spec.Text!);
                }
            }
        }
    }

    [ObservableProperty]
    private string _summary = string.Empty;

    [ObservableProperty]
    private bool _isSynopsisExpanded;

    public System.Collections.Generic.IReadOnlyList<Paperbunkr.App.Services.MdBlock> SummaryBlocks => Paperbunkr.App.Services.MarkdownLite.ParseDescription(Summary);

    public bool HasLongSummary => Summary.Length > 180 || Summary.Contains('\n');

    partial void OnSummaryChanged(string value)
    {
        OnPropertyChanged(nameof(SummaryBlocks));
        OnPropertyChanged(nameof(HasLongSummary));
    }

    public double SynopsisMaxHeight => IsSynopsisExpanded ? double.PositiveInfinity : 66;

    public string SynopsisToggleLabel => IsSynopsisExpanded ? "less" : "more";

    partial void OnIsSynopsisExpandedChanged(bool value) { OnPropertyChanged(nameof(SynopsisToggleLabel)); OnPropertyChanged(nameof(SynopsisMaxHeight)); }

    [RelayCommand]
    private void OpenDetails() => _goToDetailsTab();

    [RelayCommand]
    private void ToggleSynopsis() => IsSynopsisExpanded = !IsSynopsisExpanded;

    public ObservableCollection<DetailBandGroupViewModel> Groups { get; } = new();

    public CreditsTagsViewModel Panel { get; } = new();

    public ObservableCollection<string> VirtualTags { get; } = new();

    public bool HasVirtualTags => VirtualTags.Count > 0;

    public bool HasGroups => Groups.Count > 0;

    public void LoadSeries(Series series, IReadOnlyList<VirtualTagDefinition>? virtualTags = null)
    {
        var issues = series.Issues;
        BuildGroups(
            writers: CsvFieldAggregator.Distinct(issues.Select(WriterField.Get)),
            artists: CsvFieldAggregator.Distinct(issues.Select(ArtistField.Get)),
            teams: CsvFieldAggregator.Distinct(issues.Select(TeamsField.Get)),
            locations: CsvFieldAggregator.Distinct(issues.Select(LocationsField.Get)),
            characters: CsvFieldAggregator.Distinct(issues.Select(i => i.Characters)),
            genreTags: issues.SelectMany(i => i.Tags),
            issueId: null,
            credits: CreditsOf(issues.ToList()));
        ReadingStatusValue = series.ReadingStatus == ReadingStatus.Unknown ? null : series.ReadingStatus.ToString();
        var langs = issues.Select(i => i.LanguageISO).Where(l => !string.IsNullOrWhiteSpace(l))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        LanguageIso = langs.Count == 1 ? langs[0] : null;
        FillVirtualTags(issues.Select(i => (i, (Series?)series)), virtualTags);
    }

    public void LoadIssue(Issue issue, IReadOnlyList<VirtualTagDefinition>? virtualTags = null)
    {
        BuildGroups(
            writers: CsvFieldAggregator.Distinct(new[] { WriterField.Get(issue) }),
            artists: CsvFieldAggregator.Distinct(new[] { ArtistField.Get(issue) }),
            teams: CsvFieldAggregator.Distinct(new[] { TeamsField.Get(issue) }),
            locations: CsvFieldAggregator.Distinct(new[] { LocationsField.Get(issue) }),
            characters: CsvFieldAggregator.Distinct(new[] { issue.Characters }),
            genreTags: issue.Tags,
            issueId: issue.Id,
            credits: CreditsOf(new[] { issue }));
        ReadingStatusValue = issue.Series?.ReadingStatus is { } rs && rs != ReadingStatus.Unknown ? rs.ToString() : null;
        LanguageIso = issue.LanguageISO;
        FillVirtualTags(new[] { (issue, issue.Series) }, virtualTags);
    }

    private void BuildGroups(
        IReadOnlyList<string> writers,
        IReadOnlyList<string> artists,
        IReadOnlyList<string> teams,
        IReadOnlyList<string> locations,
        IReadOnlyList<string> characters,
        IEnumerable<IssueTag> genreTags,
        int? issueId,
        IReadOnlyList<(string Label, IReadOnlyList<string> Names)> credits)
    {
        Groups.Clear();
        _entityChips.Clear();

        var writerPills = writers.Select(v => EntityPill(ComicMetadataEntityKind.Creator, v)).ToList();
        var artistPills = artists.Select(v => EntityPill(ComicMetadataEntityKind.Creator, v)).ToList();
        if (writerPills.Count > 0 || artistPills.Count > 0)
        {
            Groups.Add(new DetailBandGroupViewModel(writerPills, artistPills, _goToDetailsTab));
        }

        var tagList = genreTags.ToList();
        var genrePills = TagPills(tagList, IssueTagField.Genre, issueId);
        var teamPills = teams.Select(v => EntityPill(ComicMetadataEntityKind.Team, v)).ToList();
        var locationPills = locations.Select(v => EntityPill(ComicMetadataEntityKind.Location, v)).ToList();
        var characterPills = characters.Select(v => EntityPill(ComicMetadataEntityKind.Character, v)).ToList();
        AddGroup("Genres & Concepts", genrePills);
        AddGroup("Teams", teamPills);
        AddGroup("Locations", locationPills);
        AddGroup("Characters", characterPills);

        var (visibleTagPills, hiddenTagPills) = TagPillsSplitJunk(tagList, IssueTagField.Tags, issueId);
        if (visibleTagPills.Count > 0 || hiddenTagPills.Count > 0)
        {
            Groups.Add(new DetailBandGroupViewModel("Tags", visibleTagPills, hiddenTagPills, hiddenNoun: "hidden"));
        }

        var creators = new Dictionary<string, TagPillViewModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var pill in writerPills.Concat(artistPills))
        {
            creators[pill.Value] = pill;
        }

        CreditLine Line(string label, IReadOnlyList<string> names) =>
            new(label, names.Select(n => creators.TryGetValue(n, out var pill) ? pill : creators[n] = EntityPill(ComicMetadataEntityKind.Creator, n)).ToList());

        var shortCredits = new List<CreditLine>();
        if (writers.Count > 0)
        {
            shortCredits.Add(Line("Writer", writers));
        }

        if (artists.Count > 0)
        {
            shortCredits.Add(Line("Art", artists));
        }

        Panel.Load(
            shortCredits,
            credits.Where(c => c.Names.Count > 0).Select(c => Line(c.Label, c.Names)).ToList(),
            genrePills,
            visibleTagPills,
            hiddenTagPills,
            characterPills,
            teamPills,
            locationPills);

        OnPropertyChanged(nameof(HasGroups));
        _ = FillChipImages?.Invoke(_entityChips.ToList());
    }

    private void AddGroup(string label, IReadOnlyList<TagPillViewModel> chips)
    {
        if (chips.Count > 0)
        {
            Groups.Add(new DetailBandGroupViewModel(label, chips));
        }
    }

    private TagPillViewModel PlainPill(string value) =>
        new(value, category: null, IssueTagWeight.Unset, _goLibraryWithSearch, reweight: null);

    private TagPillViewModel EntityPill(ComicMetadataEntityKind kind, string value)
    {
        var chip = new TagPillViewModel(value, null, IssueTagWeight.Unset, name => { if (OpenEntity is { } open) open(kind, name); else _goLibraryWithSearch(name); }, null)
        {
            EntityKind = kind,
            SearchLibrary = _goLibraryWithSearch,
        };
        _entityChips.Add(chip);
        return chip;
    }

    private List<TagPillViewModel> TagPills(IEnumerable<IssueTag> allTags, IssueTagField field, int? issueId)
    {
        return TagRows(allTags, field)
            .Select(r => MakePill(r, field, issueId))
            .ToList();
    }

    private (List<TagPillViewModel> Visible, List<TagPillViewModel> Hidden) TagPillsSplitJunk(IEnumerable<IssueTag> allTags, IssueTagField field, int? issueId)
    {
        var visible = new List<TagPillViewModel>();
        var hidden = new List<TagPillViewModel>();
        foreach (var row in TagRows(allTags, field))
        {
            var pill = MakePill(row, field, issueId);
            (JunkTagPattern.IsMatch(row.Value) ? hidden : visible).Add(pill);
        }

        return (visible, hidden);
    }

    private static readonly (string Label, string Field)[] CreditRoleFields =
    {
        ("Writer", "Writer"), ("Penciller", "Penciller"), ("Inker", "Inker"), ("Colorist", "Colorist"),
        ("Letterer", "Letterer"), ("Cover Artist", "Cover Artist"), ("Editor", "Editor"), ("Translator", "Translator"),
    };

    private static IReadOnlyList<(string Label, IReadOnlyList<string> Names)> CreditsOf(IReadOnlyList<Issue> issues) =>
        CreditRoleFields.Select(r => (r.Label, (IReadOnlyList<string>)CsvFieldAggregator.Distinct(issues.Select(BulkFieldRegistry.Find(r.Field).Get)))).ToList();

    private static IEnumerable<(string Value, string? Category, IssueTagWeight Weight, bool IsSpoiler)> TagRows(IEnumerable<IssueTag> allTags, IssueTagField field) =>
        allTags
            .Where(t => t.Field == field)
            .GroupBy(t => t.Value, StringComparer.OrdinalIgnoreCase)
            .Select(g => (Value: g.First().Value, Category: g.OrderByDescending(t => (t.Category ?? string.Empty).Length).First().Category, Weight: g.Max(t => t.Weight), IsSpoiler: g.Any(t => t.IsSpoiler)))
            .OrderBy(t => t.Value, StringComparer.OrdinalIgnoreCase);

    private TagPillViewModel MakePill((string Value, string? Category, IssueTagWeight Weight, bool IsSpoiler) row, IssueTagField field, int? issueId)
    {
        Action<IssueTagWeight>? reweight = issueId is int id && _reweightTag is not null
            ? w => _reweightTag(id, field, row.Value, w)
            : null;
        return new TagPillViewModel(row.Value, row.Category, row.Weight, _goLibraryWithSearch, reweight) { IsSpoiler = row.IsSpoiler };
    }

    private void FillVirtualTags(IEnumerable<(Issue Issue, Series? Series)> targets, IReadOnlyList<VirtualTagDefinition>? virtualTags)
    {
        VirtualTags.Clear();
        if (virtualTags is { Count: > 0 })
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (issue, series) in targets)
            {
                foreach (var tag in virtualTags)
                {
                    string value = VirtualTagTemplateEvaluator.Evaluate(tag.CaptionFormat, issue, series);
                    if (!string.IsNullOrWhiteSpace(value) && seen.Add(value))
                    {
                        VirtualTags.Add(value);
                    }
                }
            }
        }

        OnPropertyChanged(nameof(HasVirtualTags));
    }
}
