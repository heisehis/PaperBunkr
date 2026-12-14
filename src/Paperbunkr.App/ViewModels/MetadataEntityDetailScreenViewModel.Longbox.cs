using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.App.ViewModels.EntityPages;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class MetadataEntityDetailScreenViewModel
{
    private const int WantBatch = 50;
    private const int FactChipLimit = 2;
    private const int CoversPerYear = 12;
    private static readonly TimeSpan CatalogRedrawEvery = TimeSpan.FromSeconds(15);

    private sealed record LongboxData(IReadOnlyList<EntityFact> Facts, EntityPageState? State, IReadOnlyList<EntityCatalogEntry> Catalog,
        IReadOnlyList<string> MergedNames, IReadOnlyList<string> Created, string? Publisher, bool ShowFacts, bool ShowMissing, bool SpoilerSafe, bool CatalogSupported,
        IReadOnlyDictionary<(ComicMetadataEntityKind Kind, string Name), (int Id, string? ImagePath)> Linked);

    private IReadOnlyList<EntityFact> _facts = Array.Empty<EntityFact>();
    private IReadOnlyList<EntityCatalogEntry> _catalog = Array.Empty<EntityCatalogEntry>();
    private IReadOnlyDictionary<(ComicMetadataEntityKind Kind, string Name), (int Id, string? ImagePath)> _linked =
        new Dictionary<(ComicMetadataEntityKind, string), (int, string?)>();
    private EntityPageState? _state;
    private string? _publisher;
    private bool _catalogSupported;
    private bool _bioRevealed;
    private EntityCatalog _catalogService = null!;

    public Action? OpenCast { get; set; }
    public Action? OpenLibrary { get; set; }
    public Action<int>? EnqueueWriteBack { get; set; }
    public Action<string>? OpenUrl { get; set; }
    public Action? CommandBoxRequested { get; set; }
    public Func<ComicMetadataEntityKind, IReadOnlyList<int>>? CastOrder { get; set; }
    public Task CatalogTask { get; private set; } = Task.CompletedTask;

    [ObservableProperty] private bool _isPinned;
    [ObservableProperty] private bool _showFactsRow = true;
    [ObservableProperty] private bool _showMissingOnTimeline = true;
    [ObservableProperty] private bool _spoilerSafeBio;
    [ObservableProperty] private IReadOnlyList<FactGroup> _factGroups = Array.Empty<FactGroup>();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasDebut))] private DebutFact? _debut;
    [ObservableProperty] private IReadOnlyList<CardRow> _cardRows = Array.Empty<CardRow>();
    [ObservableProperty] private IReadOnlyList<CardRow> _cardStats = Array.Empty<CardRow>();
    [ObservableProperty] private IReadOnlyList<TimelineYear> _timeline = Array.Empty<TimelineYear>();
    [ObservableProperty] private IReadOnlyList<MissingItem> _missing = Array.Empty<MissingItem>();
    [ObservableProperty] private MissingFilter _missingFilter;
    [ObservableProperty] private bool _isCatalogLoading;
    [ObservableProperty] private string _catalogNote = string.Empty;
    [ObservableProperty] private bool _starringOnly;
    [ObservableProperty] private string _appearanceSearch = string.Empty;
    [ObservableProperty] private IReadOnlyList<GraphNode> _graphNodes = Array.Empty<GraphNode>();
    [ObservableProperty] private GraphRelation _graphFilter = GraphRelation.None;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSelectedNode), nameof(SharedHeading))] private GraphNode? _selectedNode;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(SharedHeading))] private IReadOnlyList<SharedIssueRow> _sharedIssues = Array.Empty<SharedIssueRow>();
    [ObservableProperty] private bool _isImageDialogOpen;
    [ObservableProperty] private bool _isEditDialogOpen;
    [ObservableProperty] private bool _isMergeDialogOpen;
    [ObservableProperty] private bool _isWantAllDialogOpen;
    [ObservableProperty] private bool _isShortcutsOpen;
    [ObservableProperty] private string _editName = string.Empty;
    [ObservableProperty] private string _editRealName = string.Empty;
    [ObservableProperty] private string _editAliases = string.Empty;
    [ObservableProperty] private string _editDescription = string.Empty;
    [ObservableProperty] private string _editError = string.Empty;
    [ObservableProperty] private string _mergeSearch = string.Empty;
    [ObservableProperty] private IReadOnlyList<MergeCandidate> _mergeCandidates = Array.Empty<MergeCandidate>();
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasMergeChoice))] private EntityMergePreview? _mergePreview;
    [ObservableProperty] private string _mergeSummary = string.Empty;
    [ObservableProperty] private string _wantAllSummary = string.Empty;
    [ObservableProperty] private IReadOnlyList<string> _mergedNames = Array.Empty<string>();

    public bool HasDebut => Debut is not null;
    public string? FanCoverA => _page?.Appearances.Count > 0 ? EntityTileItem.CoverKeyFor(_page.Appearances[0].Id) : null;
    public string? FanCoverB => _page?.Appearances.Count > 0 ? EntityTileItem.CoverKeyFor(_page.Appearances[^1].Id) : null;
    public string CrumbKind => Kind switch
    {
        ComicMetadataEntityKind.Team => "Teams",
        ComicMetadataEntityKind.Location => "Locations",
        ComicMetadataEntityKind.Creator => "Creators",
        ComicMetadataEntityKind.Publisher => "Publishers",
        _ => "Characters",
    };

    public string Eyebrow
    {
        get
        {
            var years = _page?.ByYear.Where(y => y.Year is not null).Select(y => y.Year!.Value).ToList() ?? new List<int>();
            return EntityPageText.JoinDetail(Profile.Overline.ToUpperInvariant(), _publisher?.ToUpperInvariant(), years.Count == 0 ? null : EntityPageText.YearSpan(years.Min(), years.Max()));
        }
    }

    public bool HasFacts => ShowFactsRow && !IsPublisher && (Debut is not null || FactGroups.Count > 0);
    public bool IsCreator => Kind == ComicMetadataEntityKind.Creator;
    public bool IsLocation => Kind == ComicMetadataEntityKind.Location;
    public bool CanPin => !IsPublisher;
    public string PinLabel => IsPinned ? "Pinned" : "Pin";
    public bool CanFlip => !IsPublisher;
    public bool CanEdit => !IsPublisher;
    public bool CanStar => Kind is ComicMetadataEntityKind.Character or ComicMetadataEntityKind.Team;
    public bool CanRemoveFromIssue => Kind is ComicMetadataEntityKind.Character or ComicMetadataEntityKind.Team or ComicMetadataEntityKind.Location;
    public bool HasMergedNames => MergedNames.Count > 0;
    public string MetronUrlLabel => "View on Metron";
    private string? ProviderLink => _facts.FirstOrDefault(f => f.FactKind == EntityFactKind.Link)?.Value;
    public bool HasProviderLink => ProviderLink is not null;
    public string ProviderLinkLabel => ProviderLink?.Contains("comicvine", StringComparison.OrdinalIgnoreCase) == true ? "View on ComicVine" : "View on Metron";
    [RelayCommand] private void OpenProviderPage() { if (ProviderLink is { } link) OpenUrl?.Invoke(link); }
    public bool HasSelectedNode => SelectedNode is not null;
    public bool HasMergeChoice => MergePreview is not null;
    public string SharedHeading => SelectedNode is null ? string.Empty : EntityPageText.Count(SharedIssues.Count, "shared issue", "shared issues");

    public bool HasRelationData => _facts.Any(f => f.FactKind is EntityFactKind.Ally or EntityFactKind.Enemy) && GraphNodes.Any(n => n.Relation != GraphRelation.None);
    public IReadOnlyList<GraphNode> VisibleNodes => GraphFilter == GraphRelation.None ? GraphNodes : GraphNodes.Where(n => n.Relation == GraphFilter).ToList();
    public bool GraphShowsEveryone => GraphFilter == GraphRelation.None;
    public bool GraphShowsAllies => GraphFilter == GraphRelation.Ally;
    public bool GraphShowsEnemies => GraphFilter == GraphRelation.Enemy;

    public bool BioHidden => SpoilerSafeBio && !_bioRevealed && _page is not null && _page.AppearanceCount > 0 && _page.ReadCount == 0;
    public bool ShowBio => HasDescription && !BioHidden;
    public string RealName => _facts.FirstOrDefault(f => f.FactKind == EntityFactKind.RealName)?.Value ?? string.Empty;

    public int ShelfCount => _page?.AppearanceCount ?? 0;
    public int ReadShelfCount => _page?.ReadCount ?? 0;
    public double ReadFraction => ShelfCount == 0 ? 0 : (double)ReadShelfCount / ShelfCount;
    public string ReadRingNumber => ReadShelfCount.ToString("N0", CultureInfo.CurrentCulture);
    public string ReadRingCaption => $"of {ShelfCount:N0} read";
    public bool ShowReadRing => !IsPublisher && ShelfCount > 0;
    public int WorldCount => Math.Max(_state?.CatalogTotal ?? 0, _catalog.Count);
    public bool HasShelfBar => !IsPublisher && WorldCount > 0;
    public double ShelfFraction => WorldCount == 0 ? 0 : Math.Min(1, (double)ShelfCount / WorldCount);
    public double ShelfPercent => ShelfFraction * 100;
    public string ShelfLabel => $"{ShelfCount:N0} of {Math.Max(WorldCount, ShelfCount):N0} {(IsCreator ? "works" : "appearances")} on your shelf";

    public bool MissingShowsAll => MissingFilter == MissingFilter.All;
    public bool MissingShowsMain => MissingFilter == MissingFilter.MainSeries;
    public bool MissingShowsElsewhere => MissingFilter == MissingFilter.Elsewhere;
    public bool MissingShowsWanted => MissingFilter == MissingFilter.Wanted;
    public int MissingCount => _catalog.Count(c => !c.IsOwned);
    public int WantedCount => _catalog.Count(c => !c.IsOwned && c.IsWanted);
    public string MissingAllLabel => $"All {MissingCount:N0}";
    public string MissingWantedLabel => $"Wanted {WantedCount:N0}";
    public bool HasNoMissing => Missing.Count == 0;
    public bool HasMissing => MissingCount > 0;
    public int WantableCount => Math.Min(WantBatch, Missing.Count(m => !m.IsWanted));
    public bool CanWantAll => WantableCount > 0;
    public string WantAllLabel => $"Want all {WantableCount:N0}";
    public string MissingEmptyText => IsCatalogLoading ? "Checking what else is out there…"
        : MissingFilter == MissingFilter.Wanted ? "Nothing here yet. Add an issue to Wanted with the plus on its cover."
        : MissingCount == 0 ? "You have every issue the source lists." : "Nothing matches this filter.";

    public bool ShowOneIssuePrompt => ShelfCount == 1 && MissingCount > 0 && !IsPublisher;
    public string OneIssuePrompt => $"You have one issue with {Name}. {EntityPageText.Count(MissingCount, "more is", "more are")} out there.";
    public string AppearanceResult => $"{VisibleAppearances.Count:N0} of {ShelfCount:N0}";
    public bool HasNoAppearanceMatches => ShelfCount > 0 && VisibleAppearances.Count == 0;

    partial void OnIsPinnedChanged(bool value) => OnPropertyChanged(nameof(PinLabel));
    partial void OnStarringOnlyChanged(bool value) => RebuildAppearances();
    partial void OnAppearanceSearchChanged(string value) => RebuildAppearances();
    partial void OnMissingFilterChanged(MissingFilter value)
    {
        RebuildMissing();
        foreach (string property in new[] { nameof(MissingShowsAll), nameof(MissingShowsMain), nameof(MissingShowsElsewhere), nameof(MissingShowsWanted) })
            OnPropertyChanged(property);
    }

    partial void OnGraphFilterChanged(GraphRelation value)
    {
        OnPropertyChanged(nameof(VisibleNodes));
        OnPropertyChanged(nameof(GraphShowsEveryone)); OnPropertyChanged(nameof(GraphShowsAllies)); OnPropertyChanged(nameof(GraphShowsEnemies));
        if (SelectedNode is null || !VisibleNodes.Contains(SelectedNode)) SelectedNode = VisibleNodes.FirstOrDefault();
    }

    partial void OnSelectedNodeChanged(GraphNode? value) => LoadShared(value);
    partial void OnShowFactsRowChanged(bool value) { OnPropertyChanged(nameof(HasFacts)); SaveSetting(s => s.CastShowFactsRow = value); }
    partial void OnShowMissingOnTimelineChanged(bool value) { RebuildTimeline(); SaveSetting(s => s.CastShowMissing = value); }
    partial void OnSpoilerSafeBioChanged(bool value) { NotifyBio(); SaveSetting(s => s.CastSpoilerSafeBio = value); }
    partial void OnMergeSearchChanged(string value) => RebuildMergeCandidates();

    private bool _applyingSettings;

    private void SaveSetting(Action<AppSettings> change)
    {
        if (_applyingSettings) return;
        using var context = _contexts();
        change(context.GetOrCreateAppSettings());
        context.SaveChanges();
    }

    private void NotifyBio()
    {
        OnPropertyChanged(nameof(BioHidden));
        OnPropertyChanged(nameof(ShowBio));
    }

    private void ClearLongbox()
    {
        _facts = Array.Empty<EntityFact>(); _catalog = Array.Empty<EntityCatalogEntry>(); _state = null; _catalogSupported = false; _bioRevealed = false; _publisher = null;
        FactGroups = Array.Empty<FactGroup>(); Debut = null; CardRows = CardStats = Array.Empty<CardRow>(); Timeline = Array.Empty<TimelineYear>();
        Missing = Array.Empty<MissingItem>(); MissingFilter = MissingFilter.All; CatalogNote = string.Empty; IsCatalogLoading = false;
        StarringOnly = false; AppearanceSearch = string.Empty; GraphNodes = Array.Empty<GraphNode>(); SelectedNode = null; GraphFilter = GraphRelation.None;
        IsPinned = false; MergedNames = Array.Empty<string>();
        IsImageDialogOpen = IsEditDialogOpen = IsMergeDialogOpen = IsWantAllDialogOpen = IsShortcutsOpen = false;
    }

    private static LongboxData LoadLongbox(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id, string name)
    {
        var facts = EntityFactStore.Load(context, kind, id);
        var state = context.EntityPageStates.AsNoTracking().FirstOrDefault(s => s.Kind == kind && s.EntityId == id);
        var provider = EntityCatalog.ProviderFor(kind);
        bool supported = provider is { } p && Paperbunkr.Data.ComicVine.ComicProviderFactory.IsAvailable(context, p)
            && context.ComicMetadataExternalIds.Any(e => e.EntityKind == kind && e.EntityId == id && e.Provider == p);
        var settings = context.GetOrCreateAppSettings();
        var created = kind == ComicMetadataEntityKind.Creator ? EntityFactStore.CreatedBy(context, name, 8) : Array.Empty<string>();
        var linked = new Dictionary<(ComicMetadataEntityKind, string), (int, string?)>();
        facts = LinkFacts(context, facts, created, linked);

        var issueIds = EntityIdentity.IssueIds(context, kind, id).Take(500).ToList();
        string? publisher = kind is ComicMetadataEntityKind.Creator or ComicMetadataEntityKind.Publisher ? null
            : context.Issues.AsNoTracking().Where(i => issueIds.Contains(i.Id) && i.Series!.PublisherEntityId != null)
                .Select(i => i.Series!.PublisherEntityId!.Value).ToList().GroupBy(p => p).OrderByDescending(g => g.Count())
                .Select(g => EntityNameLookup.Name(context, ComicMetadataEntityKind.Publisher, g.Key)).FirstOrDefault();
        return new LongboxData(facts, state, EntityCatalog.Load(context, kind, id), EntityIdentity.MergedNames(context, kind, id), created, publisher,
            settings.CastShowFactsRow, settings.CastShowMissing, settings.CastSpoilerSafeBio, supported, linked);
    }

    private static IReadOnlyList<EntityFact> LinkFacts(PaperbunkrDbContext context, IReadOnlyList<EntityFact> facts, IReadOnlyList<string> created,
        Dictionary<(ComicMetadataEntityKind, string), (int, string?)> linked)
    {
        var known = new Dictionary<ComicMetadataEntityKind, Dictionary<string, (int Id, string? Custom, string? Url)>>();
        Dictionary<string, (int Id, string? Custom, string? Url)> Names(ComicMetadataEntityKind target)
        {
            if (known.TryGetValue(target, out var names)) return names;
            var rows = target switch
            {
                ComicMetadataEntityKind.Creator => context.Creators.AsNoTracking().Select(e => new { e.Id, e.Name, e.CustomImagePath, e.ImageUrl }).ToList()
                    .Select(e => (e.Id, e.Name, e.CustomImagePath, e.ImageUrl)),
                ComicMetadataEntityKind.Team => context.Teams.AsNoTracking().Select(e => new { e.Id, e.Name, e.CustomImagePath, e.ImageUrl }).ToList()
                    .Select(e => (e.Id, e.Name, e.CustomImagePath, e.ImageUrl)),
                _ => context.Characters.AsNoTracking().Select(e => new { e.Id, e.Name, e.CustomImagePath, e.ImageUrl }).ToList()
                    .Select(e => (e.Id, e.Name, e.CustomImagePath, e.ImageUrl)),
            };
            names = new Dictionary<string, (int, string?, string?)>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in rows) names.TryAdd(row.Item2.Trim(), (row.Item1, row.Item3, row.Item4));
            return known[target] = names;
        }

        void Link(ComicMetadataEntityKind target, string label)
        {
            var key = (target, label.ToLowerInvariant());
            if (linked.ContainsKey(key) || !Names(target).TryGetValue(label.Trim(), out var found)) return;
            linked[key] = (found.Id, EntityImageResolver.Choose(label, found.Custom, found.Url, null).Path);
        }

        var ordered = facts.GroupBy(f => f.FactKind).SelectMany(group => FactTarget(group.Key) is { } target && group.Key is not (EntityFactKind.Ally or EntityFactKind.Enemy)
            ? group.OrderByDescending(f => Names(target).ContainsKey(f.Value.Trim())).ThenBy(f => f.Position)
            : group.OrderBy(f => f.Position)).ToList();
        foreach (var fact in ordered.Where(f => f.FactKind is EntityFactKind.Creator or EntityFactKind.Team or EntityFactKind.Member)
                     .GroupBy(f => f.FactKind).SelectMany(g => g.Take(6)))
        {
            Link(FactTarget(fact.FactKind)!.Value, fact.Value);
        }

        foreach (var character in created) Link(ComicMetadataEntityKind.Character, character);
        return ordered;
    }

    private static ComicMetadataEntityKind? FactTarget(EntityFactKind kind) => kind switch
    {
        EntityFactKind.Creator => ComicMetadataEntityKind.Creator,
        EntityFactKind.Team => ComicMetadataEntityKind.Team,
        EntityFactKind.Member or EntityFactKind.Ally or EntityFactKind.Enemy => ComicMetadataEntityKind.Character,
        _ => null,
    };

    private void ApplyLongbox(LongboxData data)
    {
        _facts = data.Facts; _catalog = data.Catalog; _state = data.State; _linked = data.Linked; _catalogSupported = data.CatalogSupported;
        _applyingSettings = true;
        ShowFactsRow = data.ShowFacts; ShowMissingOnTimeline = data.ShowMissing; SpoilerSafeBio = data.SpoilerSafe;
        _applyingSettings = false;
        IsPinned = data.State?.IsPinned == true;
        MergedNames = data.MergedNames;
        _publisher = data.Publisher;
        RebuildFacts(data.Created);
        RebuildGraph();
        RebuildMissing();
        RebuildTimeline();
        RebuildCard();
        NotifyLongbox();
    }

    private void NotifyLongbox()
    {
        foreach (string property in new[] { nameof(HasFacts), nameof(IsCreator), nameof(IsLocation), nameof(CanPin), nameof(CanFlip), nameof(CanEdit), nameof(CanStar),
            nameof(CanRemoveFromIssue), nameof(HasProviderLink), nameof(ProviderLinkLabel), nameof(HasMergedNames), nameof(HasRelationData), nameof(VisibleNodes), nameof(BioHidden), nameof(ShowBio), nameof(RealName), nameof(FanCoverA), nameof(FanCoverB), nameof(CrumbKind), nameof(Eyebrow),
            nameof(ShelfCount), nameof(ReadShelfCount), nameof(ReadFraction), nameof(ReadRingNumber), nameof(ReadRingCaption), nameof(ShowReadRing), nameof(WorldCount),
            nameof(HasShelfBar), nameof(ShelfFraction), nameof(ShelfPercent), nameof(ShelfLabel), nameof(MissingCount), nameof(WantedCount), nameof(MissingAllLabel),
            nameof(MissingWantedLabel), nameof(ShowOneIssuePrompt), nameof(OneIssuePrompt), nameof(AppearanceResult), nameof(HasNoAppearanceMatches), nameof(PrimaryLabel) })
            OnPropertyChanged(property);
    }

    private FactChip NameChip(ComicMetadataEntityKind kind, string value)
    {
        if (_linked.TryGetValue((kind, value.ToLowerInvariant()), out var link))
            return new FactChip(value, new RelayCommand(() => OpenEntity?.Invoke(kind, link.Id, _continuityId)), link.ImagePath, EntityImageResolver.Initials(value), true, $"Open {value}");
        return new FactChip(value, new RelayCommand(() => ShowInLibrary?.Invoke(value)), null, EntityImageResolver.Initials(value), true, $"Search the library for {value}");
    }

    private FactChip MoreChip(IReadOnlyList<string> rest) =>
        new($"+{rest.Count:N0}", FlipCardCommand, null, string.Empty, false, string.Join(", ", rest));

    private FactGroup? Group(string title, ComicMetadataEntityKind? kind, IReadOnlyList<string> values, int limit, bool grows)
    {
        if (values.Count == 0) return null;
        var chips = values.Take(limit).Select(v => kind is { } k ? NameChip(k, v) : new FactChip(v, null, null, string.Empty, false, v)).ToList();
        if (values.Count > limit) chips.Add(MoreChip(values.Skip(limit).ToList()));
        return new FactGroup(title, chips, grows);
    }

    private IReadOnlyList<string> Values(EntityFactKind kind) => _facts.Where(f => f.FactKind == kind).Select(f => f.Value).ToList();

    private void RebuildFacts(IReadOnlyList<string> created)
    {
        var groups = new List<FactGroup?>
        {
            Group("Created by", ComicMetadataEntityKind.Creator, Values(EntityFactKind.Creator), FactChipLimit, false),
            Group("Teams", ComicMetadataEntityKind.Team, Values(EntityFactKind.Team), 1, true),
            Group("Members", ComicMetadataEntityKind.Character, Values(EntityFactKind.Member), 4, true),
            Group("Powers", null, Values(EntityFactKind.Power), 1, true),
        };
        if (Kind == ComicMetadataEntityKind.Location && Related.Count > 0)
            groups.Add(new FactGroup("Most seen here", Related.Take(5).Select(t => new FactChip(t.Name, new RelayCommand(() => OpenTileCommand.Execute(t)), t.ImagePath, t.Initials, true, $"Open {t.Name}")).ToList(), true));
        if (Kind == ComicMetadataEntityKind.Creator)
        {
            groups.Add(Group("Born", null, Values(EntityFactKind.Born), 1, false));
            groups.Add(Group("Created", ComicMetadataEntityKind.Character, created, 5, true));
        }

        FactGroups = groups.OfType<FactGroup>().ToList();
        Debut = BuildDebut();
        OnPropertyChanged(nameof(HasFacts));
    }

    private DebutFact? BuildDebut()
    {
        if (IsPublisher || _page is null) return null;
        string title = IsCreator ? "First work" : IsLocation ? "First seen" : "First appearance";
        var fetched = _facts.FirstOrDefault(f => f.FactKind == EntityFactKind.Debut && f.Detail is not null);
        if (fetched is not null)
        {
            var match = _catalog.FirstOrDefault(c => string.Equals(IssueTitle(c.Issue), fetched.Value, StringComparison.OrdinalIgnoreCase)
                && DateText(fetched.Detail).EndsWith((c.Issue.CoverDate ?? c.Issue.StoreDate)?.Year.ToString(CultureInfo.InvariantCulture) ?? "?", StringComparison.Ordinal));
            ICommand open = match?.OwnedIssueId is int held ? new RelayCommand(() => _goIssue(held)) : ShowMissingTabCommand;
            return new DebutFact(title, fetched.Value, EntityPageText.JoinDetail(DateText(fetched.Detail)),
                match?.OwnedIssueId is int shelved ? EntityTileItem.CoverKeyFor(shelved) : null, match?.Issue.ImageUrl, open);
        }

        bool complete = _state is { CatalogNextPage: null, CatalogCheckedAt: not null };
        var earliest = complete ? _catalog.Where(c => c.Issue.CoverDate is not null).OrderBy(c => c.Issue.CoverDate).FirstOrDefault() : null;
        if (earliest is not null)
        {
            string label = IssueTitle(earliest.Issue);
            string detail = EntityPageText.JoinDetail(earliest.Issue.CoverDate!.Value.ToString("MMM yyyy", CultureInfo.CurrentCulture), "Earliest on Metron",
                earliest.IsOwned ? null : "not on your shelf");
            ICommand command = earliest.OwnedIssueId is int owned ? new RelayCommand(() => _goIssue(owned)) : ShowMissingTabCommand;
            string? cover = earliest.OwnedIssueId is int mine ? EntityTileItem.CoverKeyFor(mine) : null;
            return new DebutFact(title, label, detail, cover, earliest.Issue.ImageUrl, command);
        }

        if (_page.Appearances.FirstOrDefault() is not { } first) return null;
        return new DebutFact("First on your shelf", first.Label, EntityPageText.JoinDetail(first.Year?.ToString() ?? "Undated"),
            EntityTileItem.CoverKeyFor(first.Id), null, new RelayCommand(() => _goIssue(first.Id)));
    }

    private static string DateText(string? value) =>
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date.ToString("MMM yyyy", CultureInfo.CurrentCulture) : string.Empty;

    private static string IssueTitle(EntityCatalogIssue issue) => issue.Number.Length == 0 ? issue.SeriesName : $"{issue.SeriesName} #{issue.Number}";

    private void RebuildCard()
    {
        if (_page is null) return;
        var rows = new List<CardRow>();
        void Row(string label, string value) { if (value.Length > 0) rows.Add(new CardRow(label, value)); }
        string List(EntityFactKind kind, int take)
        {
            var values = Values(kind);
            return values.Count <= take ? string.Join(", ", values) : $"{string.Join(", ", values.Take(take))} +{values.Count - take}";
        }

        if (!BioHidden)
        {
            Row("Real name", RealName);
            Row("Debut", Debut is { Title: not "First on your shelf" } debut ? debut.Name : string.Empty);
            Row("Born", List(EntityFactKind.Born, 1));
            Row("Created by", List(EntityFactKind.Creator, 3));
            Row("Origin", List(EntityFactKind.Origin, 1));
            Row("Powers", List(EntityFactKind.Power, 3));
            Row("Teams", List(EntityFactKind.Team, 3));
            if (rows.Count == 0 && !string.IsNullOrWhiteSpace(_page.Aliases)) Row("Also known as", _page.Aliases);
        }

        if (rows.Count == 0) Row(Profile.Overline, BioHidden ? "Hidden until you read an issue" : "No facts fetched yet");
        CardRows = rows;
        CardStats = new[]
        {
            new CardRow("On shelf", ShelfCount.ToString("N0", CultureInfo.CurrentCulture)),
            new CardRow("Read", ReadShelfCount.ToString("N0", CultureInfo.CurrentCulture)),
            new CardRow("Series", _page.SeriesCount.ToString("N0", CultureInfo.CurrentCulture)),
        };
    }

    private void RebuildTimeline()
    {
        if (_page is null || IsPublisher) { Timeline = Array.Empty<TimelineYear>(); return; }
        int? next = ContinueIssue?.Id;
        var owned = _page.Appearances.GroupBy(i => i.Year).ToDictionary(g => g.Key ?? 0, g => g.ToList());
        var lacking = ShowMissingOnTimeline && _continuityId is null && _role is null
            ? _catalog.Where(c => !c.IsOwned).GroupBy(c => (c.Issue.CoverDate ?? c.Issue.StoreDate)?.Year ?? 0).ToDictionary(g => g.Key, g => g.ToList())
            : new Dictionary<int, List<EntityCatalogEntry>>();
        var years = owned.Keys.Union(lacking.Keys).OrderBy(y => y == 0 ? int.MaxValue : y).ToList();
        var columns = new List<TimelineYear>();
        int previous = 0;
        foreach (int year in years)
        {
            if (previous > 0 && year > previous + 1)
                columns.Add(new TimelineYear(string.Empty, string.Empty, Array.Empty<TimelineCover>(), 0, string.Empty, null, EntityPageText.Count(year - previous - 1, "yr", "yrs")));
            previous = year;
            var mine = owned.GetValueOrDefault(year) ?? new List<EntityPageIssue>();
            var gone = lacking.GetValueOrDefault(year) ?? new List<EntityCatalogEntry>();
            var covers = mine.Take(CoversPerYear).Select(i => new TimelineCover(i.Id, i.Label, i.Id.ToString(), i.IsRead, i.Progress, i.Id == next, new RelayCommand(() => _goIssue(i.Id)))).ToList();
            columns.Add(new TimelineYear(year == 0 ? "Undated" : year.ToString(CultureInfo.InvariantCulture),
                mine.Count == 0 ? string.Empty : EntityPageText.JoinDetail($"{mine.Count(i => i.IsRead):N0}/{mine.Count:N0} read", mine.Count > CoversPerYear ? $"{mine.Count - CoversPerYear:N0} more in Appearances" : null), covers, gone.Count,
                string.Join(", ", gone.Take(8).Select(c => IssueTitle(c.Issue))) + (gone.Count > 8 ? "…" : string.Empty), ShowMissingTabCommand, string.Empty));
        }

        Timeline = columns;
    }

    private void RebuildMissing()
    {
        var lacking = _catalog.Where(c => !c.IsOwned).ToList();
        var shelf = _page?.Series.Select(s => Paperbunkr.Data.Acquisition.SeriesNames.Key(s.Name)).ToHashSet() ?? new HashSet<string>();
        bool Main(EntityCatalogEntry c) => shelf.Contains(Paperbunkr.Data.Acquisition.SeriesNames.Key(c.Issue.SeriesName));
        IEnumerable<EntityCatalogEntry> shown = MissingFilter switch
        {
            MissingFilter.MainSeries => lacking.Where(Main),
            MissingFilter.Elsewhere => lacking.Where(c => !Main(c)),
            MissingFilter.Wanted => lacking.Where(c => c.IsWanted),
            _ => lacking,
        };
        var first = _catalog.Where(c => c.Issue.CoverDate is not null).OrderBy(c => c.Issue.CoverDate).FirstOrDefault();
        var items = new List<MissingItem>();
        foreach (var entry in shown)
        {
            var date = entry.Issue.CoverDate ?? entry.Issue.StoreDate;
            MissingItem item = null!;
            item = new MissingItem(entry, IssueTitle(entry.Issue),
                EntityPageText.JoinDetail(date?.Year.ToString(CultureInfo.InvariantCulture) ?? "Undated", ReferenceEquals(entry, first) ? "first appearance" : null),
                new AsyncRelayCommand(() => ToggleWantedAsync(item)),
                new RelayCommand(() => OpenUrl?.Invoke($"https://metron.cloud/issue/{entry.Issue.ExternalIssueId}/")));
            items.Add(item);
        }

        Missing = items;
        NotifyMissing();
        UpdateTabs();
    }

    private void NotifyMissing()
    {
        foreach (string property in new[] { nameof(HasNoMissing), nameof(MissingEmptyText), nameof(WantableCount), nameof(CanWantAll), nameof(WantAllLabel),
            nameof(MissingCount), nameof(WantedCount), nameof(MissingAllLabel), nameof(MissingWantedLabel), nameof(ShowOneIssuePrompt), nameof(OneIssuePrompt), nameof(HasMissing) })
            OnPropertyChanged(property);
    }

    private async Task<bool> WantAsync(PaperbunkrDbContext context, EntityCatalogIssue row)
    {
        if (row.ExternalSeriesId is not null) return EntityCatalog.Want(context, row);
        if (Paperbunkr.Data.ComicVine.ComicProviderFactory.Create(context, row.Provider) is not Paperbunkr.Data.ComicVine.IComicVineIssueDetailsSource source) return false;
        var details = await source.GetIssueDetailsAsync(row.ExternalIssueId, CancellationToken.None);
        return details is not null && EntityCatalog.Want(context, row, details.VolumeId);
    }

    private async Task ToggleWantedAsync(MissingItem item)
    {
        try
        {
            using var context = _contexts();
            bool wanted = !item.IsWanted;
            bool done = wanted ? await WantAsync(context, item.Entry.Issue) : EntityCatalog.Unwant(context, item.Entry.Issue);
            if (!done)
            {
                Notify?.Invoke(wanted ? "Couldn't add to Wanted" : "Couldn't remove from Wanted",
                    wanted ? $"{item.Title} has no series on {item.Entry.Issue.Provider}." : $"{item.Title} is already being downloaded. Manage it in Wanted.");
                return;
            }

            item.IsWanted = wanted;
            _catalog = _catalog.Select(c => c.Issue.Id == item.Entry.Issue.Id ? c with { IsWanted = wanted } : c).ToList();
            if (MissingFilter == MissingFilter.Wanted) RebuildMissing();
            else NotifyMissing();
        }
        catch (Exception ex)
        {
            Notify?.Invoke("Couldn't update Wanted", ex.Message);
        }
    }

    [RelayCommand]
    private void AskWantAll()
    {
        if (!CanWantAll) return;
        int total = Missing.Count(m => !m.IsWanted);
        int series = Missing.Where(m => !m.IsWanted).Take(WantBatch).Select(m => m.Entry.Issue.SeriesName).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        WantAllSummary = $"{EntityPageText.Count(WantableCount, "issue", "issues")} across {EntityPageText.Count(series, "series", "series")}"
            + (total > WantableCount ? $", the first {WantableCount:N0} of {total:N0}." : ".")
            + " Series you don't follow are added without following new releases.";
        IsWantAllDialogOpen = true;
    }

    [RelayCommand]
    private async Task ConfirmWantAllAsync()
    {
        IsWantAllDialogOpen = false;
        var batch = Missing.Where(m => !m.IsWanted).Take(WantBatch).ToList();
        int added = 0;
        try
        {
            using var context = _contexts();
            foreach (var item in batch)
            {
                if (await WantAsync(context, item.Entry.Issue)) added++;
            }
        }
        catch (Exception ex)
        {
            Notify?.Invoke("Couldn't add everything to Wanted", ex.Message);
        }

        ReloadCatalog();
        Notify?.Invoke("Added to Wanted", EntityPageText.Count(added, "issue", "issues"));
    }

    private static (IReadOnlyList<EntityCatalogEntry> Entries, EntityPageState? State) ReadCatalog(PaperbunkrDbContext context, ComicMetadataEntityKind kind, int id) =>
        (EntityCatalog.Load(context, kind, id), context.EntityPageStates.AsNoTracking().FirstOrDefault(s => s.Kind == kind && s.EntityId == id));

    private void ReloadCatalog()
    {
        using var context = _contexts();
        ApplyCatalog(ReadCatalog(context, Kind, EntityId));
    }

    private async Task ReloadCatalogAsync(ComicMetadataEntityKind kind, int id, int generation, CancellationToken ct)
    {
        var read = await Task.Run(() =>
        {
            using var context = _contexts();
            return ReadCatalog(context, kind, id);
        }, ct);
        await _dispatch(() =>
        {
            if (generation != _generation || ct.IsCancellationRequested) return;
            _catalogSupported = true;
            ApplyCatalog(read);
        });
    }

    private void ApplyCatalog((IReadOnlyList<EntityCatalogEntry> Entries, EntityPageState? State) read)
    {
        (_catalog, _state) = read;
        RebuildMissing();
        RebuildTimeline();
        Debut = BuildDebut();
        RebuildCard();
        NotifyLongbox();
    }

    private void UpdateCatalogNote()
    {
        if (IsCatalogLoading)
        {
            CatalogNote = $"Still loading from {(IsLocation ? "ComicVine" : "Metron")}…";
            return;
        }

        CatalogNote = _state?.CatalogCheckedAt is DateTime checkedAt
            ? EntityPageText.JoinDetail($"From {(IsLocation ? "ComicVine" : "Metron")}, checked {checkedAt.ToLocalTime().ToString("d MMM", CultureInfo.CurrentCulture)}",
                _state.CatalogNextPage is not null && _state.CatalogTotal is int total ? $"{_catalog.Count:N0} of {total:N0} listed so far" : null)
            : string.Empty;
    }

    private async Task LoadCatalogAsync(ComicMetadataEntityKind kind, int id, bool force, int generation, CancellationToken ct)
    {
        if (!_catalogSupported && !force && EntityCatalog.ProviderFor(kind) is null) return;
        try
        {
            await _dispatch(() => { if (generation == _generation) { IsCatalogLoading = true; UpdateCatalogNote(); OnPropertyChanged(nameof(MissingEmptyText)); } });
            var since = System.Diagnostics.Stopwatch.StartNew();
            int pages = 0;
            var outcome = await Task.Run(() => _catalogService.RefreshAsync(kind, id, force, async () =>
            {
                if (pages++ > 0 && since.Elapsed < CatalogRedrawEvery) return;
                await ReloadCatalogAsync(kind, id, generation, ct);
                since.Restart();
            }, ct), ct);
            if (outcome is EntityCatalogOutcome.Loaded or EntityCatalogOutcome.Failed) await ReloadCatalogAsync(kind, id, generation, ct);
            await _dispatch(() =>
            {
                if (generation != _generation || ct.IsCancellationRequested) return;
                IsCatalogLoading = false;
                UpdateCatalogNote();
                if (outcome == EntityCatalogOutcome.Failed) CatalogNote = "Couldn't check for more issues just now. Try Check again later.";
                NotifyMissing();
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            await _dispatch(() => { if (generation == _generation) { IsCatalogLoading = false; CatalogNote = ex.Message; } });
        }
    }

    private void RebuildGraph()
    {
        var allies = Values(EntityFactKind.Ally).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var enemies = Values(EntityFactKind.Enemy).ToHashSet(StringComparer.OrdinalIgnoreCase);
        GraphNodes = IsPublisher ? Array.Empty<GraphNode>() : Related.Select(t => new GraphNode(t, SharedNumber(t.Caption),
            enemies.Contains(t.Name) ? GraphRelation.Enemy : allies.Contains(t.Name) ? GraphRelation.Ally : GraphRelation.None)).ToList();
        SelectedNode = GraphNodes.FirstOrDefault();
        OnPropertyChanged(nameof(VisibleNodes));
        OnPropertyChanged(nameof(HasRelationData));
    }

    private static int SharedNumber(string caption)
    {
        var digits = new string(caption.TakeWhile(c => char.IsDigit(c) || c is ',' or '.' or ' ').Where(char.IsDigit).ToArray());
        return int.TryParse(digits, out int value) ? value : 1;
    }

    private void LoadShared(GraphNode? node)
    {
        if (node is null || _page is null) { SharedIssues = Array.Empty<SharedIssueRow>(); return; }
        using var context = _contexts();
        var theirs = EntityIdentity.IssueIds(context, node.Tile.Kind, node.Tile.Id).ToHashSet();
        SharedIssues = _page.Appearances.Where(i => theirs.Contains(i.Id))
            .Select(i => new SharedIssueRow(i.Id, i.Label, EntityPageText.JoinDetail(i.Year?.ToString() ?? "Undated", i.IsRead ? "Read" : "Unread"),
                i.Id.ToString(), new RelayCommand(() => _goIssue(i.Id)))).ToList();
    }

    [RelayCommand] private void SelectNode(GraphNode? node) { if (node is not null) SelectedNode = node; }
    [RelayCommand] private void FilterGraph(GraphRelation relation) => GraphFilter = relation;
    [RelayCommand] private void OpenSelectedNode() { if (SelectedNode is { } node) OpenTileCommand.Execute(node.Tile); }
    [RelayCommand] private void ReadShared()
    {
        if (SelectedNode is { } node && SharedIssues.Count > 0) ReadOrder(SharedIssues.Select(s => s.IssueId).ToList(), $"{Name} and {node.Tile.Name}");
    }

    [RelayCommand] private void FilterMissing(MissingFilter filter) => MissingFilter = filter;
    [RelayCommand] private void ShowMissingTab() => SelectTab(EntityTabIds.Missing);
    [RelayCommand] private void ShowConnections() => SelectTab(EntityTabIds.Connections);
    [RelayCommand] private void ShowCast() => OpenCast?.Invoke();
    [RelayCommand] private void GoToLibrary() => OpenLibrary?.Invoke();
    [RelayCommand] private void OpenCommandBox() => CommandBoxRequested?.Invoke();
    [RelayCommand] private void RevealBio() { _bioRevealed = true; NotifyBio(); RebuildCard(); }
    [RelayCommand] private void FlipCard() => FlipRequested?.Invoke(this, EventArgs.Empty);
    public event EventHandler? FlipRequested;

    [RelayCommand]
    private void CheckAgain()
    {
        if (_cancellation is not { } source || IsCatalogLoading) return;
        CatalogTask = LoadCatalogAsync(Kind, EntityId, true, _generation, source.Token);
    }

    [RelayCommand]
    private void TogglePin()
    {
        if (!CanPin || _page is null) return;
        using var context = _contexts();
        EntityIdentity.SetPinned(context, Kind, EntityId, !IsPinned);
        IsPinned = !IsPinned;
        Notify?.Invoke(IsPinned ? "Pinned" : "Unpinned", IsPinned ? $"{Name} now leads the cast." : Name);
    }

    [RelayCommand] private void OpenImageDialog() { if (CanChangeImage && ImagePicker is not null) IsImageDialogOpen = true; }
    [RelayCommand] private void CloseImageDialog() => IsImageDialogOpen = false;
    [RelayCommand] private void OpenShortcuts() => IsShortcutsOpen = true;
    [RelayCommand] private void CloseShortcuts() => IsShortcutsOpen = false;
    [RelayCommand] private void CloseWantAll() => IsWantAllDialogOpen = false;

    [RelayCommand]
    private void OpenEdit()
    {
        if (!CanEdit || _page is null) return;
        EditName = Name; EditRealName = RealName; EditAliases = _page.Aliases ?? string.Empty; EditDescription = _page.Description ?? string.Empty;
        EditError = string.Empty;
        IsEditDialogOpen = true;
    }

    [RelayCommand] private void CloseEdit() => IsEditDialogOpen = false;

    [RelayCommand]
    private void SaveEdit()
    {
        if (_page is null) return;
        using var context = _contexts();
        if (!string.Equals(EditName.Trim(), Name, StringComparison.Ordinal) && !EntityIdentity.Rename(context, Kind, EntityId, EditName))
        {
            EditError = "That name is empty, has a comma in it, or already belongs to someone else. Use Merge for the same one twice.";
            return;
        }

        var entity = EntityProfileCompletion.Find(context, Kind, EntityId);
        if (entity is null) return;
        var state = EntityIdentity.State(context, Kind, EntityId);
        string? description = EditDescription.Trim().Length == 0 ? null : EditDescription.Trim();
        string? aliases = EditAliases.Trim().Length == 0 ? null : EditAliases.Trim();
        if (description != entity.Description) { entity.Description = description; state.Edited |= EntityEditedFields.Description; }
        if (aliases != entity.Aliases) { entity.Aliases = aliases; state.Edited |= EntityEditedFields.Aliases; }
        if (EditRealName.Trim() != RealName) { EntityFactStore.SetRealName(context, Kind, EntityId, EditRealName); state.Edited |= EntityEditedFields.RealName; }
        context.SaveChanges();
        IsEditDialogOpen = false;
        EntityChipImages.RaiseChanged();
        Refresh();
    }

    [RelayCommand]
    private void UseFetchedValues()
    {
        using var context = _contexts();
        var state = EntityIdentity.State(context, Kind, EntityId);
        state.Edited &= EntityEditedFields.Name;
        state.FactsCheckedAt = null;
        var entity = EntityProfileCompletion.Find(context, Kind, EntityId);
        if (entity is not null) entity.ImageCheckedAt = null;
        context.SaveChanges();
        IsEditDialogOpen = false;
        Refresh();
    }

    [RelayCommand]
    private void OpenMerge()
    {
        if (!CanEdit || _page is null) return;
        MergePreview = null; MergeSummary = string.Empty; MergeSearch = string.Empty;
        RebuildMergeCandidates();
        IsMergeDialogOpen = true;
    }

    [RelayCommand] private void CloseMerge() => IsMergeDialogOpen = false;

    private void RebuildMergeCandidates()
    {
        using var context = _contexts();
        string query = MergeSearch.Trim();
        MergeCandidates = CastQuery.List(context, Kind, CastSort.Name)
            .Where(m => m.Id != EntityId && (query.Length == 0 || m.Name.Contains(query, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(m => query.Length == 0 && Name.Length > 0 && m.Name.Contains(Name.Split(' ')[0], StringComparison.OrdinalIgnoreCase))
            .Take(8)
            .Select(m => new MergeCandidate(m.Id, m.Name, EntityPageText.Count(m.Count, "issue", "issues"), new RelayCommand(() => ChooseMerge(m.Id))))
            .ToList();
    }

    private void ChooseMerge(int sourceId)
    {
        using var context = _contexts();
        MergePreview = EntityIdentity.PreviewMerge(context, Kind, sourceId);
        MergeSummary = MergePreview is null ? string.Empty
            : $"{EntityPageText.Count(MergePreview.AppearanceCount, "issue", "issues")} in {EntityPageText.Count(MergePreview.SeriesCount, "series", "series")} move to {Name}. “{MergePreview.SourceName}” is remembered, so scans keep them together. Your files are not changed.";
    }

    [RelayCommand]
    private void ConfirmMerge()
    {
        if (MergePreview is not { } preview) return;
        try
        {
            using var context = _contexts();
            if (EntityIdentity.Merge(context, Kind, preview.SourceId, EntityId))
            {
                IsMergeDialogOpen = false;
                EntityChipImages.RaiseChanged();
                Notify?.Invoke("Merged", $"{preview.SourceName} is now part of {Name}.");
                Refresh();
            }
        }
        catch (Exception ex)
        {
            Notify?.Invoke("Couldn't merge", ex.Message);
        }
    }

    [RelayCommand]
    private void Unmerge(string? name)
    {
        if (name is null) return;
        using var context = _contexts();
        if (!EntityIdentity.Unmerge(context, Kind, EntityId, name)) return;
        Notify?.Invoke("Unmerged", $"{name} is separate again.");
        Dispatcher.UIThread.Post(Refresh);
    }

    private bool IsTilePinned(EntityTileItem tile)
    {
        using var context = _contexts();
        return EntityIdentity.IsPinned(context, tile.Kind, tile.Id);
    }

    private void ToggleTilePin(EntityTileItem tile)
    {
        using var context = _contexts();
        bool pinned = !EntityIdentity.IsPinned(context, tile.Kind, tile.Id);
        EntityIdentity.SetPinned(context, tile.Kind, tile.Id, pinned);
        Notify?.Invoke(pinned ? "Pinned" : "Unpinned", tile.Name);
    }

    public bool RemoveFromIssue(int issueId)
    {
        if (!CanRemoveFromIssue) return false;
        using var context = _contexts();
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null) return false;
        var names = EntityIdentity.MergedNames(context, Kind, EntityId).Append(Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        string? before = ReadField(issue);
        var kept = CharacterResolver.ParseNames(before).Where(n => !names.Contains(n)).ToList();
        string? after = kept.Count == 0 ? null : string.Join(", ", kept);
        if (after == before) return false;
        WriteField(issue, after);
        context.SaveChanges();
        EntityIndexSync.SyncIssue(context, issueId);
        EnqueueWriteBack?.Invoke(issueId);
        _removed = (issueId, before);
        OnPropertyChanged(nameof(CanUndoRemove));
        OnPropertyChanged(nameof(RemovedNote));
        Dispatcher.UIThread.Post(Refresh);
        return true;
    }

    private (int IssueId, string? Text)? _removed;
    public bool CanUndoRemove => _removed is not null;
    public string RemovedNote => _removed is null ? string.Empty : $"Removed {Name} from that issue.";

    [RelayCommand]
    private void UndoRemove()
    {
        if (_removed is not { } removed) return;
        using var context = _contexts();
        if (context.Issues.FirstOrDefault(i => i.Id == removed.IssueId) is { } issue)
        {
            WriteField(issue, removed.Text);
            context.SaveChanges();
            EntityIndexSync.SyncIssue(context, removed.IssueId);
            EnqueueWriteBack?.Invoke(removed.IssueId);
        }

        _removed = null;
        OnPropertyChanged(nameof(CanUndoRemove));
        Refresh();
    }

    [RelayCommand]
    private void DismissRemoved()
    {
        _removed = null;
        OnPropertyChanged(nameof(CanUndoRemove));
    }

    private string? ReadField(Issue issue) => Kind switch
    {
        ComicMetadataEntityKind.Team => issue.Teams,
        ComicMetadataEntityKind.Location => issue.Locations,
        _ => issue.Characters,
    };

    private void WriteField(Issue issue, string? value)
    {
        if (Kind == ComicMetadataEntityKind.Team) issue.Teams = value;
        else if (Kind == ComicMetadataEntityKind.Location) issue.Locations = value;
        else issue.Characters = value;
    }

    public bool ToggleRead(int issueId)
    {
        using var context = _contexts();
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null) return false;
        if (issue.HasBeenRead()) IssueReadStateResolver.MarkAsUnread(issue);
        else IssueReadStateResolver.MarkAsRead(issue);
        context.SaveChanges();
        Dispatcher.UIThread.Post(Refresh);
        return true;
    }

    public void StepCast(int direction)
    {
        if (IsPublisher) return;
        var order = CastOrder?.Invoke(Kind);
        if (order is null)
        {
            using var context = _contexts();
            order = CastQuery.List(context, Kind).Select(m => m.Id).ToList();
        }

        if (order.Count < 2) return;
        int index = order.ToList().IndexOf(EntityId);
        OpenEntity?.Invoke(Kind, order[((index < 0 ? 0 : index + direction) + order.Count) % order.Count], null);
    }
}
