using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json.Nodes;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.CeMigration;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Plugins;

namespace Paperbunkr.App.ViewModels;

public partial class IssuePropertiesScreenViewModel : ViewModelBase
{
    private readonly Action _goBack;
    private readonly Func<PaperbunkrDbContext> _contextFactory;
    private readonly Action<string, string>? _notify;
    private readonly Action<int>? _enqueueMetadataWriteBack;
    private int? _issueId;

    private bool _deleteIfUnedited;

    private string _seriesName = string.Empty;

    private readonly MetadataEditHistoryService _history;

    private Dictionary<string, string?> _beforeSnapshot = new();

    public IssuePropertiesScreenViewModel(Action goBack, Action<string, string>? notify = null, MetadataEditHistoryService? history = null, Action<int>? enqueueMetadataWriteBack = null)
        : this(goBack, PaperbunkrDb.CreateContext, notify, history, enqueueMetadataWriteBack)
    {
    }

    internal IssuePropertiesScreenViewModel(Action goBack, Func<PaperbunkrDbContext> contextFactory, Action<string, string>? notify = null, MetadataEditHistoryService? history = null, Action<int>? enqueueMetadataWriteBack = null)
    {
        _goBack = goBack;
        _contextFactory = contextFactory;
        _notify = notify;
        _history = history ?? MetadataEditHistoryService.Shared;
        _enqueueMetadataWriteBack = enqueueMetadataWriteBack;
        PropertyChanged += (_, e) =>
        {
            if (_isLoading || e.PropertyName is null || NonDataProperties.Contains(e.PropertyName))
            {
                return;
            }

            _isDirty = true;
        };
        _clipboard.Changed += OnClipboardChanged;
    }

    private static readonly HashSet<string> NonDataProperties = new()
    {
        nameof(ActiveTab), nameof(IsSummaryTab), nameof(IsDetailsTab), nameof(IsPlotNotesTab),
        nameof(HasClipboard), nameof(Vocabulary),
    };

    private bool _isLoading;
    private bool _isDirty;

    public bool HasUnsavedChanges() => _isDirty;

    [ObservableProperty]
    private string _activeTab = "summary";

    public bool IsSummaryTab => ActiveTab == "summary";
    public bool IsDetailsTab => ActiveTab == "details";
    public bool IsPlotNotesTab => ActiveTab == "plotNotes";

    partial void OnActiveTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsSummaryTab));
        OnPropertyChanged(nameof(IsDetailsTab));
        OnPropertyChanged(nameof(IsPlotNotesTab));
    }

    [RelayCommand]
    private void GoSummary() => ActiveTab = "summary";

    [RelayCommand]
    private void GoDetails() => ActiveTab = "details";

    [RelayCommand]
    private void GoPlotNotes() => ActiveTab = "plotNotes";

    [ObservableProperty]
    private string _headerLabel = string.Empty;

    [ObservableProperty]
    private Bitmap? _coverImage;

    [ObservableProperty]
    private IBrush _coverBrush = SeriesCardSample.Gradient("#442a1c", "#c9803f");

    [ObservableProperty]
    private string _typeLabel = "Comic Book";

    [ObservableProperty]
    private string _filePathLabel = string.Empty;

    [ObservableProperty]
    private string _pageCountLabel = "Unknown";

    [ObservableProperty]
    private string _fileSizeLabel = string.Empty;

    [ObservableProperty]
    private int? _myRating;

    [ObservableProperty]
    private int? _communityRating;

    public bool MyRatingStar1 => (MyRating ?? 0) >= 1;
    public bool MyRatingStar2 => (MyRating ?? 0) >= 2;
    public bool MyRatingStar3 => (MyRating ?? 0) >= 3;
    public bool MyRatingStar4 => (MyRating ?? 0) >= 4;
    public bool MyRatingStar5 => (MyRating ?? 0) >= 5;

    public bool CommunityRatingStar1 => (CommunityRating ?? 0) >= 1;
    public bool CommunityRatingStar2 => (CommunityRating ?? 0) >= 2;
    public bool CommunityRatingStar3 => (CommunityRating ?? 0) >= 3;
    public bool CommunityRatingStar4 => (CommunityRating ?? 0) >= 4;
    public bool CommunityRatingStar5 => (CommunityRating ?? 0) >= 5;

    partial void OnMyRatingChanged(int? value)
    {
        OnPropertyChanged(nameof(MyRatingStar1));
        OnPropertyChanged(nameof(MyRatingStar2));
        OnPropertyChanged(nameof(MyRatingStar3));
        OnPropertyChanged(nameof(MyRatingStar4));
        OnPropertyChanged(nameof(MyRatingStar5));
    }

    partial void OnCommunityRatingChanged(int? value)
    {
        OnPropertyChanged(nameof(CommunityRatingStar1));
        OnPropertyChanged(nameof(CommunityRatingStar2));
        OnPropertyChanged(nameof(CommunityRatingStar3));
        OnPropertyChanged(nameof(CommunityRatingStar4));
        OnPropertyChanged(nameof(CommunityRatingStar5));
    }

    private static int? ToggleStar(int? current, int star) => current == star ? null : star;

    [RelayCommand] private void SetMyRating1() => MyRating = ToggleStar(MyRating, 1);
    [RelayCommand] private void SetMyRating2() => MyRating = ToggleStar(MyRating, 2);
    [RelayCommand] private void SetMyRating3() => MyRating = ToggleStar(MyRating, 3);
    [RelayCommand] private void SetMyRating4() => MyRating = ToggleStar(MyRating, 4);
    [RelayCommand] private void SetMyRating5() => MyRating = ToggleStar(MyRating, 5);

    [RelayCommand] private void SetCommunityRating1() => CommunityRating = ToggleStar(CommunityRating, 1);
    [RelayCommand] private void SetCommunityRating2() => CommunityRating = ToggleStar(CommunityRating, 2);
    [RelayCommand] private void SetCommunityRating3() => CommunityRating = ToggleStar(CommunityRating, 3);
    [RelayCommand] private void SetCommunityRating4() => CommunityRating = ToggleStar(CommunityRating, 4);
    [RelayCommand] private void SetCommunityRating5() => CommunityRating = ToggleStar(CommunityRating, 5);

    [ObservableProperty] private string _number = string.Empty;
    [ObservableProperty] private string _upcText = string.Empty;
    [ObservableProperty] private string _isbn = string.Empty;
    [ObservableProperty] private string _verseDbLookupStatus = string.Empty;
    [ObservableProperty] private bool _isVerseDbLookupBusy;
    [ObservableProperty] private bool _hasVerseDbFieldReview;
    public ObservableCollection<VerseDbIssueCandidate> VerseDbCandidates { get; } = new();
    public ObservableCollection<VerseDbIssueFieldReview> VerseDbFieldReview { get; } = new();
    private string? _pendingVerseDbIssueId;

    [RelayCommand]
    private Task LookupVerseDbUpcAsync() => LookupVerseDbAsync(UpcText, isIsbn: false);

    [RelayCommand]
    private Task LookupVerseDbIsbnAsync() => LookupVerseDbAsync(Isbn, isIsbn: true);

    private async Task LookupVerseDbAsync(string barcode, bool isIsbn)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            VerseDbLookupStatus = isIsbn ? "Enter an ISBN first." : "Enter a UPC first.";
            return;
        }

        using var context = _contextFactory();
        var client = VerseDbClient.FromContext(context);
        if (client is null)
        {
            VerseDbLookupStatus = "Connect VerseDB in Preferences → Connections first.";
            return;
        }

        IsVerseDbLookupBusy = true;
        VerseDbCandidates.Clear();
        VerseDbFieldReview.Clear();
        HasVerseDbFieldReview = false;
        _pendingVerseDbIssueId = null;
        VerseDbLookupStatus = "Searching VerseDB…";
        try
        {
            var response = isIsbn
                ? await client.LookupIsbnAsync(barcode.Trim(), CancellationToken.None).ConfigureAwait(true)
                : await client.LookupUpcAsync(barcode.Trim(), CancellationToken.None).ConfigureAwait(true);
            if (response.Status == Paperbunkr.Data.Metadata.VerseDbLookupStatus.NotFound)
            {
                VerseDbLookupStatus = "VerseDB did not find an issue for that code.";
                return;
            }

            if (response.Status == Paperbunkr.Data.Metadata.VerseDbLookupStatus.Matched && response.Body?["data"] is JsonObject match)
            {
                VerseDbCandidates.Add(Candidate(match));
                VerseDbLookupStatus = "One match found. Choose it to review available fields.";
            }
            else
            {
                foreach (var row in (response.Body?["matches"] as JsonArray)?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
                {
                    string id = Text(row["issue_id"]) ?? string.Empty;
                    if (id.Length == 0) continue;
                    VerseDbCandidates.Add(new VerseDbIssueCandidate(id,
                        $"{Text(row["series_name"]) ?? "Unknown series"} #{Text(row["issue_number"]) ?? "?"}",
                        Text(row["cover_url"]), null));
                }
                VerseDbLookupStatus = VerseDbCandidates.Count == 0 ? "VerseDB returned no selectable matches." : $"{VerseDbCandidates.Count} matches found. Select one to review.";
            }
        }
        catch (VerseDbApiException ex)
        {
            VerseDbLookupStatus = ex.Message;
        }
        finally
        {
            IsVerseDbLookupBusy = false;
        }
    }

    [RelayCommand]
    private async Task ReviewVerseDbCandidateAsync(VerseDbIssueCandidate? candidate)
    {
        if (candidate is null) return;
        using var context = _contextFactory();
        var client = VerseDbClient.FromContext(context);
        if (client is null) return;
        try
        {
            JsonObject? issueRoot = candidate.Details ?? await client.GetIssueAsync(candidate.Id, CancellationToken.None).ConfigureAwait(true);
            JsonObject? issue = issueRoot?["data"] as JsonObject;
            if (issue is null)
            {
                VerseDbLookupStatus = "VerseDB no longer has details for that issue.";
                return;
            }

            VerseDbFieldReview.Clear();
            AddReviewField("Number", Number, Text(issue["issue_number"]), nameof(Number));
            AddReviewField("Title", Title, Text(issue["name"]), nameof(Title));
            AddReviewField("Year", YearText, ParseYear(Text(issue["release_date"])), nameof(YearText));
            AddReviewField("Summary", Summary, Text(issue["solicitation"]), nameof(Summary));
            AddReviewField("Publisher", Publisher, Text(issue["publisher"]?["name"]), nameof(Publisher));
            AddReviewField("UPC", UpcText, Text(issue["upc"]), nameof(UpcText));
            AddReviewField("ISBN", Isbn, Text(issue["isbn"]), nameof(Isbn));
            AddReviewField("Age rating", AgeRating, Text(issue["content_rating_label"]), nameof(AgeRating));
            _pendingVerseDbIssueId = Text(issue["id"]) ?? candidate.Id;
            HasVerseDbFieldReview = VerseDbFieldReview.Count > 0;
            VerseDbLookupStatus = "Review each field, then apply selected values to this issue.";
        }
        catch (VerseDbApiException ex)
        {
            VerseDbLookupStatus = ex.Message;
        }
    }

    [RelayCommand]
    private void ApplyVerseDbFields()
    {
        if (string.IsNullOrWhiteSpace(_pendingVerseDbIssueId)) return;
        foreach (var field in VerseDbFieldReview.Where(row => row.IsIncluded))
        {
            switch (field.PropertyName)
            {
                case nameof(Number): Number = field.ProposedValue; break;
                case nameof(Title): Title = field.ProposedValue; break;
                case nameof(YearText): YearText = field.ProposedValue; break;
                case nameof(Summary): Summary = field.ProposedValue; break;
                case nameof(Publisher): Publisher = field.ProposedValue; break;
                case nameof(UpcText): UpcText = field.ProposedValue; break;
                case nameof(Isbn): Isbn = field.ProposedValue; break;
                case nameof(AgeRating): AgeRating = field.ProposedValue; break;
            }
        }
        VerseDbLookupStatus = "Selected values applied to the editor. Save the issue to keep them.";
        VerseDbCandidates.Clear();
        VerseDbFieldReview.Clear();
        HasVerseDbFieldReview = false;
    }

    private void AddReviewField(string name, string current, string? proposed, string propertyName)
    {
        if (string.IsNullOrWhiteSpace(proposed)) return;
        VerseDbFieldReview.Add(new VerseDbIssueFieldReview(name, current, proposed, propertyName, string.IsNullOrWhiteSpace(current)));
    }

    private static VerseDbIssueCandidate Candidate(JsonObject issue) => new(
        Text(issue["id"]) ?? string.Empty,
        $"{Text(issue["series"]?["name"]) ?? "Unknown series"} #{Text(issue["issue_number"]) ?? "?"} · {Text(issue["name"]) ?? "Untitled"}",
        Text(issue["cover_url"]),
        new JsonObject { ["data"] = issue.DeepClone() });

    private static string? Text(JsonNode? node) => node is null ? null : string.IsNullOrWhiteSpace(node.ToString()) ? null : node.ToString().Trim();
    private static string? ParseYear(string? date) => DateTime.TryParse(date, out var parsed) ? parsed.Year.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
    [ObservableProperty] private string _volumeText = string.Empty;
    [ObservableProperty] private string _countText = string.Empty;
    [ObservableProperty] private string _title = string.Empty;
    [ObservableProperty] private string _alternateSeries = string.Empty;
    [ObservableProperty] private string _alternateNumber = string.Empty;
    [ObservableProperty] private string _alternateCountText = string.Empty;
    [ObservableProperty] private string _storyArc = string.Empty;
    [ObservableProperty] private string _storyArcNumber = string.Empty;
    [ObservableProperty] private string _seriesGroup = string.Empty;
    [ObservableProperty] private string _publisher = string.Empty;
    [ObservableProperty] private string _imprint = string.Empty;
    [ObservableProperty] private string _format = string.Empty;

    public static IReadOnlyList<string> FormatOptions { get; } =
        FormatSignalCatalog.CeDefaultFormats.Union(SpecialFormatCatalog.KavitaOnlyAdditions, StringComparer.OrdinalIgnoreCase).ToList();

    [RelayCommand]
    private async Task LookUpStoryArc()
    {
        if (_issueId is not int issueId)
        {
            return;
        }

        using var context = _contextFactory();
        var issue = context.Issues.FirstOrDefault(i => i.Id == issueId);
        if (issue is null || string.IsNullOrWhiteSpace(issue.StoryArc))
        {
            _notify?.Invoke("No Story Arc set", "Set a Story Arc value and Save before looking it up.");
            return;
        }

        var candidates = StoryArcGroupingResolver.GetCandidates(context)
            .Where(c => c.Members.Any(m => m.Issue.Id == issueId))
            .ToList();

        if (candidates.Count == 0)
        {
            _notify?.Invoke("No story-event match", "No other issues in your library share this Story Arc yet.");
            return;
        }

        var verified = await ArcExternalVerificationService.VerifyAsync(context, candidates, CancellationToken.None);

        int linked = 0;
        var linkedEventIds = new List<int>();
        foreach (var candidate in verified)
        {
            var storyEvent = StoryEventResolver.GetOrCreateForIssues(context, candidate.ArcName, candidate.Members.Select(m => m.Issue.Id));
            linkedEventIds.Add(storyEvent.Id);
            storyEvent.ComicVineArcId ??= candidate.ComicVineArcId;
            storyEvent.MetronArcId ??= candidate.MetronArcId;
            context.SaveChanges();

            MemberRoleDetection.AddDetectedMembers(
                context, storyEvent.Id,
                candidate.Members.OrderBy(m => m.Position ?? int.MaxValue).ThenBy(m => m.Issue.Year ?? int.MaxValue).Select(m => m.Issue.Id).ToList());

            linked++;
        }

        _notify?.Invoke("Story event linked", linked == 1 ? "Linked to 1 story event." : $"Linked to {linked} story events.");

        var contextFactory = _contextFactory;
        _ = Task.Run(async () =>
        {
            try
            {
                IReadOnlyDictionary<ComicProvider, IArcIdentitySource> sources;
                using (var sourceContext = contextFactory())
                {
                    sources = ProviderArcIdentitySource.CreateAvailable(sourceContext);
                }

                var summary = await StoryEventIdentitySweep.RunAsync(contextFactory, sources, linkedEventIds, linkedEventIds.Count, null, CancellationToken.None);
                if (summary.Merges.Count > 0)
                {
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => _notify?.Invoke("Duplicate story event merged", summary.MergeDetails));
                }
            }
            catch (Exception ex)
            {
                DiagnosticsService.LogMilestone($"Story event identity check after look-up failed ({ex.GetType().Name}: {ex.Message}).");
            }
        });
    }

    [ObservableProperty]
    private MetadataVocabulary _vocabulary = MetadataVocabulary.Empty;

    internal Task? VocabularyLoadTask { get; private set; }

    partial void OnVocabularyChanged(MetadataVocabulary value) => OnPropertyChanged((string?)null);

    public IReadOnlyList<string> TitleVocab => Vocabulary[VocabField.Title];
    public IReadOnlyList<string> AlternateSeriesVocab => Vocabulary[VocabField.AlternateSeries];
    public IReadOnlyList<string> StoryArcVocab => Vocabulary[VocabField.StoryArc];
    public IReadOnlyList<string> SeriesGroupVocab => Vocabulary[VocabField.SeriesGroup];
    public IReadOnlyList<string> PublisherVocab => Vocabulary[VocabField.Publisher];
    public IReadOnlyList<string> ImprintVocab => Vocabulary[VocabField.Imprint];
    public IReadOnlyList<string> FormatVocab => Vocabulary[VocabField.Format];
    public IReadOnlyList<string> AgeRatingVocab => Vocabulary[VocabField.AgeRating];
    public IReadOnlyList<string> BookAgeVocab => Vocabulary[VocabField.BookAge];
    public IReadOnlyList<string> LanguageVocab => Vocabulary[VocabField.LanguageIso];
    public IReadOnlyList<string> WriterVocab => Vocabulary[VocabField.Writer];
    public IReadOnlyList<string> PencillerVocab => Vocabulary[VocabField.Penciller];
    public IReadOnlyList<string> InkerVocab => Vocabulary[VocabField.Inker];
    public IReadOnlyList<string> ColoristVocab => Vocabulary[VocabField.Colorist];
    public IReadOnlyList<string> LettererVocab => Vocabulary[VocabField.Letterer];
    public IReadOnlyList<string> CoverArtistVocab => Vocabulary[VocabField.CoverArtist];
    public IReadOnlyList<string> EditorVocab => Vocabulary[VocabField.Editor];
    public IReadOnlyList<string> TranslatorVocab => Vocabulary[VocabField.Translator];
    public IReadOnlyList<string> GenreVocab => Vocabulary[VocabField.Genre];
    public IReadOnlyList<string> TagsVocab => Vocabulary[VocabField.Tags];
    public IReadOnlyList<string> CharactersVocab => Vocabulary[VocabField.Characters];
    public IReadOnlyList<string> TeamsVocab => Vocabulary[VocabField.Teams];
    public IReadOnlyList<string> MainCharacterOrTeamVocab => Vocabulary[VocabField.MainCharacterOrTeam];
    public IReadOnlyList<string> LocationsVocab => Vocabulary[VocabField.Locations];

    private async Task LoadVocabularyAsync()
    {
        var vocab = await Task.Run(() =>
        {
            using var context = _contextFactory();
            return MetadataVocabularyService.Build(context);
        });

        Vocabulary = vocab;
    }

    [ObservableProperty] private string _bookAge = string.Empty;

    public static IReadOnlyList<string> BookAgeOptions { get; } =
        Enum.GetValues<ComicAge>().Select(a => ComicAgeCatalog.All[a].CeListLabel).ToArray();
    [ObservableProperty] private string _yearText = string.Empty;
    [ObservableProperty] private string _monthText = string.Empty;
    [ObservableProperty] private string _dayText = string.Empty;
    [ObservableProperty] private string _genre = string.Empty;
    [ObservableProperty] private string _tags = string.Empty;

    public ObservableCollection<TagEditRowViewModel> GenreTagRows { get; } = new();

    public ObservableCollection<TagEditRowViewModel> TagsTagRows { get; } = new();

    public bool HasGenreTagRows => GenreTagRows.Count > 0;

    public bool HasTagsTagRows => TagsTagRows.Count > 0;
    [ObservableProperty] private string _writer = string.Empty;
    [ObservableProperty] private string _penciller = string.Empty;
    [ObservableProperty] private string _inker = string.Empty;
    [ObservableProperty] private string _colorist = string.Empty;
    [ObservableProperty] private string _letterer = string.Empty;
    [ObservableProperty] private string _coverArtist = string.Empty;
    [ObservableProperty] private string _editor = string.Empty;
    [ObservableProperty] private string _translator = string.Empty;
    [ObservableProperty] private string _ageRating = string.Empty;
    [ObservableProperty] private string _languageIso = string.Empty;

    [ObservableProperty] private string _colorModeText = nameof(ColorMode.Unknown);

    public static string[] ColorModeOptions { get; } = Enum.GetNames<ColorMode>();

    [ObservableProperty] private bool? _isFinalIssue;

    [ObservableProperty] private string _characters = string.Empty;
    [ObservableProperty] private string _teams = string.Empty;
    [ObservableProperty] private string _mainCharacterOrTeam = string.Empty;
    [ObservableProperty] private string _locations = string.Empty;
    [ObservableProperty] private string _web = string.Empty;
    [ObservableProperty] private string _scanInformation = string.Empty;
    [ObservableProperty] private string _summary = string.Empty;
    [ObservableProperty] private string _notes = string.Empty;
    [ObservableProperty] private string _review = string.Empty;

    internal MetadataClipboardService Clipboard
    {
        get => _clipboard;
        set
        {
            _clipboard.Changed -= OnClipboardChanged;
            _clipboard = value;
            _clipboard.Changed += OnClipboardChanged;
            OnClipboardChanged(this, EventArgs.Empty);
        }
    }

    private MetadataClipboardService _clipboard = MetadataClipboardService.Shared;

    public bool HasClipboard => _clipboard.HasContent;

    private void OnClipboardChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(HasClipboard));
        PasteFieldsCommand.NotifyCanExecuteChanged();
    }

    private PluginHostService? _pluginHost;

    public bool HasPluginHost => _pluginHost is not null;

    public void AttachHost(PluginHostService host)
    {
        _pluginHost = host;
        OnPropertyChanged(nameof(HasPluginHost));
    }

    public IReadOnlyList<Command> EditorPluginCommands => _pluginHost?.GetEditorCommands().ToList() ?? new List<Command>();

    public bool HasEditorPluginCommands => EditorPluginCommands.Count > 0;

    [ObservableProperty]
    private bool _isEditorPluginMenuOpen;

    [RelayCommand]
    private void ToggleEditorPluginMenu() => IsEditorPluginMenuOpen = !IsEditorPluginMenuOpen;

    [RelayCommand]
    private async Task RunEditorPlugin(Command command)
    {
        Dispatcher.UIThread.Post(() => IsEditorPluginMenuOpen = false);
        if (_pluginHost is null || _issueId is not int issueId)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var issue = context.Issues.Find(issueId);
        if (issue is null)
        {
            return;
        }

        await _pluginHost.RunEditorCommandAsync(command, new[] { issue });
    }

    [RelayCommand]
    private void CopyFields()
    {
        static string? N(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
        var fields = new Dictionary<string, string?>
        {
            ["My Rating"] = MyRating?.ToString(),
            ["Community Rating"] = CommunityRating?.ToString(),
            ["Number"] = N(Number),
            ["Volume"] = N(VolumeText),
            ["Count"] = N(CountText),
            ["Title"] = N(Title),
            ["Alternate Series"] = N(AlternateSeries),
            ["Alternate Number"] = N(AlternateNumber),
            ["Alternate Count"] = N(AlternateCountText),
            ["Story Arc"] = N(StoryArc),
            [MetadataClipboardService.StoryArcNumberKey] = N(StoryArcNumber),
            ["Series Group"] = N(SeriesGroup),
            ["Publisher"] = N(Publisher),
            ["Imprint"] = N(Imprint),
            ["Format"] = N(Format),
            ["Book Age"] = N(BookAge),
            ["Year"] = N(YearText),
            ["Month"] = N(MonthText),
            ["Day"] = N(DayText),
            ["Genre"] = N(Genre),
            ["Tags"] = N(Tags),
            ["Writer"] = N(Writer),
            ["Penciller"] = N(Penciller),
            ["Inker"] = N(Inker),
            ["Colorist"] = N(Colorist),
            ["Letterer"] = N(Letterer),
            ["Cover Artist"] = N(CoverArtist),
            ["Editor"] = N(Editor),
            ["Translator"] = N(Translator),
            ["Age Rating"] = N(AgeRating),
            ["Language (ISO)"] = N(LanguageIso),
            ["Color Mode"] = N(ColorModeText),
            [MetadataClipboardService.FinalIssueKey] = IsFinalIssue?.ToString(),
            ["Characters"] = N(Characters),
            ["Teams"] = N(Teams),
            ["Main Character or Team"] = N(MainCharacterOrTeam),
            ["Locations"] = N(Locations),
            ["Web"] = N(Web),
            ["Scan Information"] = N(ScanInformation),
            ["Summary"] = N(Summary),
            ["Notes"] = N(Notes),
            ["Review"] = N(Review),
        };
        _clipboard.Set(new MetadataClipboardContent(HeaderLabel, fields));
    }

    private bool CanPasteFields() => HasClipboard;

    [RelayCommand(CanExecute = nameof(CanPasteFields))]
    private void PasteFields()
    {
        if (_clipboard.Content is not { } content)
        {
            return;
        }

        var c = content.Fields;
        void Text(string key, Action<string> set)
        {
            if (c.TryGetValue(key, out var value))
            {
                set(value ?? string.Empty);
            }
        }

        if (c.TryGetValue("My Rating", out var myRating))
        {
            MyRating = int.TryParse(myRating, out int r) ? r : null;
        }

        if (c.TryGetValue("Community Rating", out var communityRating))
        {
            CommunityRating = int.TryParse(communityRating, out int r) ? r : null;
        }

        Text("Number", v => Number = v);
        Text("Volume", v => VolumeText = v);
        Text("Count", v => CountText = v);
        Text("Title", v => Title = v);
        Text("Alternate Series", v => AlternateSeries = v);
        Text("Alternate Number", v => AlternateNumber = v);
        Text("Alternate Count", v => AlternateCountText = v);
        Text("Story Arc", v => StoryArc = v);
        Text(MetadataClipboardService.StoryArcNumberKey, v => StoryArcNumber = v);
        Text("Series Group", v => SeriesGroup = v);
        Text("Publisher", v => Publisher = v);
        Text("Imprint", v => Imprint = v);
        Text("Format", v => Format = v);
        Text("Book Age", v => BookAge = v);
        Text("Year", v => YearText = v);
        Text("Month", v => MonthText = v);
        Text("Day", v => DayText = v);
        Text("Genre", v => Genre = v);
        Text("Tags", v => Tags = v);
        Text("Writer", v => Writer = v);
        Text("Penciller", v => Penciller = v);
        Text("Inker", v => Inker = v);
        Text("Colorist", v => Colorist = v);
        Text("Letterer", v => Letterer = v);
        Text("Cover Artist", v => CoverArtist = v);
        Text("Editor", v => Editor = v);
        Text("Translator", v => Translator = v);
        Text("Age Rating", v => AgeRating = v);
        Text("Language (ISO)", v => LanguageIso = v);
        if (c.TryGetValue("Color Mode", out var colorMode) && !string.IsNullOrEmpty(colorMode))
        {
            ColorModeText = colorMode;
        }

        if (c.TryGetValue(MetadataClipboardService.FinalIssueKey, out var finalIssue))
        {
            IsFinalIssue = bool.TryParse(finalIssue, out bool f) ? f : null;
        }

        Text("Characters", v => Characters = v);
        Text("Teams", v => Teams = v);
        Text("Main Character or Team", v => MainCharacterOrTeam = v);
        Text("Locations", v => Locations = v);
        Text("Web", v => Web = v);
        Text("Scan Information", v => ScanInformation = v);
        Text("Summary", v => Summary = v);
        Text("Notes", v => Notes = v);
        Text("Review", v => Review = v);
    }

    public static IReadOnlyList<string> TokenOptions => TemplateTokenCatalog.Names;

    private string ResolveTokenNow(string token) => token switch
    {
        "Series" => _seriesName,
        "Number" => Number,
        "Volume" => VolumeText,
        "Year" => YearText,
        "Title" => Title,
        "Publisher" => Publisher,
        _ => string.Empty,
    };

    [RelayCommand] private void InsertTokenIntoTitle(string token) => Title += ResolveTokenNow(token);
    [RelayCommand] private void InsertTokenIntoAlternateSeries(string token) => AlternateSeries += ResolveTokenNow(token);
    [RelayCommand] private void InsertTokenIntoStoryArc(string token) => StoryArc += ResolveTokenNow(token);
    [RelayCommand] private void InsertTokenIntoSeriesGroup(string token) => SeriesGroup += ResolveTokenNow(token);

    private Paperbunkr.Data.Metadata.Manga.MangaSeriesInheritance? _seriesInheritance;

    [ObservableProperty]
    private bool _isInheritingFromSeries;

    public ObservableCollection<ChapterExceptionRowViewModel> ChapterExceptions { get; } = new();

    public bool HasChapterExceptions => ChapterExceptions.Count > 0;

    private void LoadChapterInheritance(PaperbunkrDbContext context, Issue issue)
    {
        _seriesInheritance = Paperbunkr.Data.Metadata.Manga.MangaSeriesInheritance.Load(context, issue.SeriesId);
        IsInheritingFromSeries = _seriesInheritance is not null;
        ChapterExceptions.Clear();
        if (_seriesInheritance is not null)
        {
            foreach (var field in Paperbunkr.Data.Metadata.Manga.MangaInheritedFields.All.Where(f => issue.FieldOverrides.Any(o => o.FieldKey == f.Key)))
            {
                string seriesText = SeriesValueText(_seriesInheritance.Values, field);
                if (seriesText.Length > 0)
                {
                    ChapterExceptions.Add(new ChapterExceptionRowViewModel(field.Key, field.Label, seriesText, ResetFieldToSeries));
                }
            }
        }

        OnPropertyChanged(nameof(HasChapterExceptions));
    }

    private static string SeriesValueText(Paperbunkr.Data.Metadata.Manga.MangaFieldValues values, Paperbunkr.Data.Metadata.Manga.MangaField field) => field.Kind switch
    {
        Paperbunkr.Data.Metadata.Manga.MangaFieldKind.Tags => string.Join(", ", (field.TagField == IssueTagField.Genre ? values.Genres : values.Tags).Select(t => t.Value)),
        _ => Paperbunkr.Data.Metadata.Manga.MangaInheritedFields.IssueTextFor(values, field) ?? string.Empty,
    };

    private void ResetFieldToSeries(ChapterExceptionRowViewModel row)
    {
        if (_seriesInheritance is null)
        {
            return;
        }

        var field = Paperbunkr.Data.Metadata.Manga.MangaInheritedFields.Find(row.Key);
        if (field is null)
        {
            return;
        }

        string text = SeriesValueText(_seriesInheritance.Values, field);
        switch (row.Key)
        {
            case "Publisher": Publisher = text; break;
            case "Imprint": Imprint = text; break;
            case "AgeRating": AgeRating = text; break;
            case "Writer": Writer = text; break;
            case "Penciller": Penciller = text; break;
            case "Inker": Inker = text; break;
            case "Colorist": Colorist = text; break;
            case "Letterer": Letterer = text; break;
            case "CoverArtist": CoverArtist = text; break;
            case "Editor": Editor = text; break;
            case "Genre": Genre = text; break;
            case "Tags": Tags = text; break;
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            ChapterExceptions.Remove(row);
            OnPropertyChanged(nameof(HasChapterExceptions));
        });
    }

    public void Load(int issueId, bool deleteIfUnedited = false)
    {
        _isLoading = true;
        _issueId = issueId;
        _deleteIfUnedited = deleteIfUnedited;

        using var context = _contextFactory();
        var issue = context.Issues.Include(i => i.Series).Include(i => i.MetadataProposals).Include(i => i.Tags).Include(i => i.FieldOverrides).FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            _isLoading = false;
            return;
        }

        LoadChapterInheritance(context, issue);

        _seriesName = issue.Series?.Name ?? string.Empty;
        _beforeSnapshot = MetadataEditHistoryService.CaptureSnapshot(issue);
        HeaderLabel = $"{issue.Series?.Name ?? "Unknown Series"} #{issue.EffectiveNumber()}";
        CoverImage = CoverImageCache.Get(issue.Id, issue.FilePath, issue.FileSize);
        CoverBrush = SeriesCardSample.CoverBrushFor(issue.Series?.Name ?? string.Empty);
        FilePathLabel = issue.FilePath ?? string.Empty;
        PageCountLabel = issue.PageCount?.ToString() ?? "Unknown";
        FileSizeLabel = issue.FileSize is long bytes ? Paperbunkr.App.Services.Compare.EditionFacts.FormatBytes(bytes) : string.Empty;

        MyRating = issue.Rating.HasValue ? (int)issue.Rating.Value : null;
        CommunityRating = issue.CommunityRating.HasValue ? (int)issue.CommunityRating.Value : null;

        Number = issue.EffectiveNumber() ?? string.Empty;
        UpcText = issue.Upc ?? string.Empty;
        Isbn = issue.ISBN ?? string.Empty;
        VolumeText = issue.EffectiveVolume() ?? string.Empty;
        CountText = issue.Count?.ToString() ?? string.Empty;
        Title = issue.Title ?? string.Empty;
        AlternateSeries = issue.AlternateSeries ?? string.Empty;
        AlternateNumber = issue.AlternateNumber ?? string.Empty;
        AlternateCountText = issue.AlternateCount?.ToString() ?? string.Empty;
        StoryArc = issue.StoryArc ?? string.Empty;
        StoryArcNumber = issue.StoryArcNumber ?? string.Empty;
        SeriesGroup = issue.SeriesGroup ?? string.Empty;
        Publisher = issue.Publisher ?? string.Empty;
        Imprint = issue.Imprint ?? string.Empty;
        Format = issue.Format ?? string.Empty;
        BookAge = issue.BookAge ?? string.Empty;
        YearText = issue.EffectiveYear()?.ToString() ?? string.Empty;
        MonthText = issue.Month?.ToString() ?? string.Empty;
        DayText = issue.Day?.ToString() ?? string.Empty;
        Genre = issue.JoinedGenre() ?? string.Empty;
        Tags = issue.JoinedTags() ?? string.Empty;
        LoadTagRows(GenreTagRows, issue.Tags, IssueTagField.Genre);
        LoadTagRows(TagsTagRows, issue.Tags, IssueTagField.Tags);
        OnPropertyChanged(nameof(HasGenreTagRows));
        OnPropertyChanged(nameof(HasTagsTagRows));
        Writer = issue.Writer ?? string.Empty;
        Penciller = issue.Penciller ?? string.Empty;
        Inker = issue.Inker ?? string.Empty;
        Colorist = issue.Colorist ?? string.Empty;
        Letterer = issue.Letterer ?? string.Empty;
        CoverArtist = issue.CoverArtist ?? string.Empty;
        Editor = issue.Editor ?? string.Empty;
        Translator = issue.Translator ?? string.Empty;
        AgeRating = issue.AgeRating ?? string.Empty;
        LanguageIso = issue.LanguageISO ?? string.Empty;
        ColorModeText = issue.ColorMode.ToString();
        IsFinalIssue = issue.IsFinalIssue;

        Characters = issue.Characters ?? string.Empty;
        Teams = issue.Teams ?? string.Empty;
        MainCharacterOrTeam = issue.MainCharacterOrTeam ?? string.Empty;
        Locations = issue.Locations ?? string.Empty;
        Web = issue.Web ?? string.Empty;
        ScanInformation = issue.ScanInformation ?? string.Empty;
        Summary = issue.Summary ?? string.Empty;
        Notes = issue.Notes ?? string.Empty;
        Review = issue.Review ?? string.Empty;

        ActiveTab = "summary";
        _isLoading = false;
        _isDirty = false;

        Vocabulary = MetadataVocabulary.Empty;
        VocabularyLoadTask = LoadVocabularyAsync();
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static int? ParseInt(string value) => int.TryParse(value, out int result) ? result : null;

    private static void LoadTagRows(ObservableCollection<TagEditRowViewModel> target, IEnumerable<IssueTag> tags, IssueTagField field)
    {
        target.Clear();
        foreach (var tag in tags.Where(t => t.Field == field).OrderBy(t => t.Value, StringComparer.OrdinalIgnoreCase))
        {
            target.Add(new TagEditRowViewModel(tag.Value, tag.Category, tag.Weight));
        }
    }

    private static void ApplyTagRows(Issue issue, IReadOnlyList<TagEditRowViewModel> rows, IssueTagField field)
    {
        var byValue = issue.Tags.Where(t => t.Field == field)
            .GroupBy(t => t.Value, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (byValue.TryGetValue(row.Value, out var tag))
            {
                tag.Category = NullIfEmpty(row.Category);
                tag.Weight = row.Weight;
            }
        }
    }

    [RelayCommand]
    private void Save()
    {
        if (_issueId is not int issueId)
        {
            return;
        }

        using var context = _contextFactory();
        var issue = context.Issues.Include(i => i.Series).Include(i => i.Tags).Include(i => i.FieldOverrides).FirstOrDefault(i => i.Id == issueId);
        if (issue is null)
        {
            _goBack();
            return;
        }

        var identityBefore = ReadingListHealingCoordinator.Capture(context, [issueId]);

        var writeBackBefore = MetadataFileFieldSnapshot.Capture(issue);

        issue.Rating = MyRating.HasValue ? (float?)MyRating.Value : null;
        issue.CommunityRating = CommunityRating.HasValue ? (float?)CommunityRating.Value : null;

        issue.Number = NullIfEmpty(Number);
        issue.Upc = NullIfEmpty(UpcText);
        issue.ISBN = NullIfEmpty(Isbn);
        issue.Volume = NullIfEmpty(VolumeText);
        issue.Count = ParseInt(CountText);
        issue.Title = NullIfEmpty(Title);
        issue.AlternateSeries = NullIfEmpty(AlternateSeries);
        issue.AlternateNumber = NullIfEmpty(AlternateNumber);
        issue.AlternateCount = ParseInt(AlternateCountText);
        issue.StoryArc = NullIfEmpty(StoryArc);
        issue.StoryArcNumber = NullIfEmpty(StoryArcNumber);
        issue.SeriesGroup = NullIfEmpty(SeriesGroup);
        issue.Publisher = NullIfEmpty(Publisher);
        issue.Imprint = NullIfEmpty(Imprint);
        issue.Format = NullIfEmpty(Format);
        issue.BookAge = NullIfEmpty(BookAge);
        issue.Year = ParseInt(YearText);
        issue.Month = ParseInt(MonthText);
        issue.Day = ParseInt(DayText);

        issue.MergeFrom(IssueTagField.Genre, new[] { NullIfEmpty(Genre) });
        issue.MergeFrom(IssueTagField.Tags, new[] { NullIfEmpty(Tags) });
        ApplyTagRows(issue, GenreTagRows, IssueTagField.Genre);
        ApplyTagRows(issue, TagsTagRows, IssueTagField.Tags);

        issue.Writer = NullIfEmpty(Writer);
        issue.Penciller = NullIfEmpty(Penciller);
        issue.Inker = NullIfEmpty(Inker);
        issue.Colorist = NullIfEmpty(Colorist);
        issue.Letterer = NullIfEmpty(Letterer);
        issue.CoverArtist = NullIfEmpty(CoverArtist);
        issue.Editor = NullIfEmpty(Editor);
        issue.Translator = NullIfEmpty(Translator);
        issue.AgeRating = NullIfEmpty(AgeRating);
        issue.LanguageISO = LanguageNormalizer.Normalize(LanguageIso);
        issue.ColorMode = Enum.Parse<ColorMode>(ColorModeText);
        issue.IsFinalIssue = IsFinalIssue;

        issue.Characters = NullIfEmpty(Characters);
        issue.Teams = NullIfEmpty(Teams);
        issue.MainCharacterOrTeam = NullIfEmpty(MainCharacterOrTeam);
        issue.Locations = NullIfEmpty(Locations);
        issue.Web = NullIfEmpty(Web);
        issue.ScanInformation = NullIfEmpty(ScanInformation);
        issue.Summary = NullIfEmpty(Summary);
        issue.Notes = NullIfEmpty(Notes);
        issue.Review = NullIfEmpty(Review);

        if (int.TryParse(_pendingVerseDbIssueId, out int verseDbIssueId))
        {
            ComicMetadataExternalIdSync.AttachEntityId(context, ComicMetadataEntityKind.Issue, ComicProvider.VerseDB, issueId, verseDbIssueId);
        }

        Paperbunkr.Data.Metadata.Manga.MangaChapterOverrides.SyncAfterEdit(context, issue);

        context.SaveChanges();
        _isDirty = false;

        var identityAfter = ReadingListHealingCoordinator.Capture(context, [issueId]);
        var healed = ReadingListHealingCoordinator.Recheck(_contextFactory, ReadingListHealingCoordinator.Changed(identityBefore, identityAfter));
        ReadingListHealingCoordinator.Report(healed);

        EntityIndexSync.SyncIssue(context, issueId);

        _history.Record($"Edited {HeaderLabel}", new() { [issueId] = _beforeSnapshot },
            new() { [issueId] = MetadataEditHistoryService.CaptureSnapshot(issue) });

        if (MetadataFileFieldSnapshot.Differ(writeBackBefore, MetadataFileFieldSnapshot.Capture(issue)))
        {
            _enqueueMetadataWriteBack?.Invoke(issueId);
        }

        _goBack();
    }

    [RelayCommand]
    private void Cancel()
    {
        if (_deleteIfUnedited && !HasUnsavedChanges() && _issueId is int issueId)
        {
            using var context = _contextFactory();
            var issue = context.Issues.Find(issueId);
            if (issue is not null)
            {
                context.Issues.Remove(issue);
                context.SaveChanges();
                CoverImageCache.Invalidate(issueId);
            }
        }

        _goBack();
    }
}

public sealed record VerseDbIssueCandidate(string Id, string Label, string? CoverUrl, JsonObject? Details);

public sealed class VerseDbIssueFieldReview(string fieldName, string currentValue, string proposedValue, string propertyName, bool isIncluded)
{
    public string FieldName { get; } = fieldName;
    public string CurrentValue { get; } = currentValue;
    public string ProposedValue { get; } = proposedValue;
    public string PropertyName { get; } = propertyName;
    public bool IsIncluded { get; set; } = isIncluded;
}
