using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.ReadingLists;
using Paperbunkr.Data.ReadingLists.Sources;

namespace Paperbunkr.App.ViewModels;

public partial class NewReadingListViewModel : ViewModelBase
{
    public Func<PreparedImport, Task>? RequestImportReview { get; set; }
    public enum BuildMethod { Blank, Import, Arc, Event }

    private const string DefaultName = "New Reading List";

    private readonly IFilePickerService _filePicker;
    private readonly Action<int> _onCreated;
    private readonly Action _onCancel;
    private readonly IActivityService? _activity;

    public NewReadingListViewModel(IFilePickerService filePicker, Action<int> onCreated, Action onCancel, IActivityService? activity = null)
    {
        _filePicker = filePicker;
        _onCreated = onCreated;
        _onCancel = onCancel;
        _activity = activity;
        ArcSourceOptions = ReadingListsScreenViewModel.ArcSourceOptions;
        ArcSourceNames = ArcSourceOptions.Select(o => o.DisplayName).ToArray();
        _selectedArcSource = ArcSourceOptions[0];
    }

    [RelayCommand]
    private void Cancel() => _onCancel();

    public ObservableCollection<StoryEventRow> StoryEventRows { get; } = new();

    [RelayCommand]
    private void SelectEventRow(StoryEventRow? row)
    {
        if (row is null)
        {
            return;
        }

        SelectedStoryEvent = row.Option;
        foreach (var other in StoryEventRows)
        {
            other.IsChosen = ReferenceEquals(other, row);
        }
    }

    public IReadOnlyList<string> BlankCovers { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<string> ImportCovers { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<string> ArcCovers { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<string> EventCovers { get; private set; } = Array.Empty<string>();

    private void LoadMethodCovers(PaperbunkrDbContext context)
    {
        var keys = context.Issues.AsNoTracking().Where(i => i.FilePath != null && !i.IsPlaceholder).OrderByDescending(i => i.Id).Take(12)
            .Select(i => i.Id).ToList().Select(id => CoverFingerprint.Stem(id, null, null)).ToList();
        IReadOnlyList<string> Slice(int n) => keys.Skip(n * 3).Take(3).ToList();
        BlankCovers = Slice(0);
        ImportCovers = Slice(1);
        ArcCovers = Slice(2);
        EventCovers = Slice(3);
        OnPropertyChanged(nameof(BlankCovers));
        OnPropertyChanged(nameof(ImportCovers));
        OnPropertyChanged(nameof(ArcCovers));
        OnPropertyChanged(nameof(EventCovers));
    }

    public void Reset()
    {
        Name = DefaultName;
        SelectedMethod = null;
        StatusMessage = null;
        ArcSearchQuery = string.Empty;
        ArcSearchResults.Clear();
        SelectedStoryEvent = null;
        StoryEventOptions.Clear();
        using var context = PaperbunkrDb.CreateContext();
        LoadMethodCovers(context);
        foreach (var e in context.StoryEvents.OrderBy(e => e.Name)
                     .Select(e => new { e.Id, e.Name, Types = e.TypeAssignments.Select(t => t.Type).ToList() })
                     .AsEnumerable()
                     .Select(e => new StoryEventOption(e.Id, e.Name, string.Join(" · ", e.Types.Select(t => t switch
                     {
                         StoryEventType.LimitedSeries => "Limited Series",
                         StoryEventType.StoryArc => "Story Arc",
                         StoryEventType.OneShotOrSpecial => "One-shot / Special",
                         _ => t.ToString(),
                     })))))
        {
            StoryEventOptions.Add(e);
        }

        OnPropertyChanged(nameof(StoryEventNames));
        StoryEventRows.Clear();
        foreach (var option in StoryEventOptions)
        {
            StoryEventRows.Add(new StoryEventRow(option));
        }
    }

    [ObservableProperty]
    private string _name = DefaultName;

    [ObservableProperty]
    private BuildMethod? _selectedMethod;

    partial void OnSelectedMethodChanged(BuildMethod? value)
    {
        OnPropertyChanged(nameof(IsBlankMethod));
        OnPropertyChanged(nameof(IsImportMethod));
        OnPropertyChanged(nameof(IsArcMethod));
        OnPropertyChanged(nameof(IsEventMethod));
        OnPropertyChanged(nameof(CreateLabel));
        OnPropertyChanged(nameof(CanCreate));
    }

    public string CreateLabel => SelectedMethod == BuildMethod.Import ? "Choose a file" : "Create";

    public bool IsBlankMethod => SelectedMethod == BuildMethod.Blank;
    public bool IsImportMethod => SelectedMethod == BuildMethod.Import;
    public bool IsArcMethod => SelectedMethod == BuildMethod.Arc;
    public bool IsEventMethod => SelectedMethod == BuildMethod.Event;

    [RelayCommand]
    private void SelectMethod(string method) =>
        SelectedMethod = Enum.Parse<BuildMethod>(method, ignoreCase: true);

    [ObservableProperty]
    private string? _statusMessage;

    public bool CanCreate => SelectedMethod is BuildMethod.Blank or BuildMethod.Import
        || (SelectedMethod == BuildMethod.Event && SelectedStoryEvent is not null);

    [RelayCommand]
    private async Task Create()
    {
        switch (SelectedMethod)
        {
            case BuildMethod.Blank:
                CreateBlank();
                break;
            case BuildMethod.Import:
                await ImportFileAsync();
                break;
            case BuildMethod.Event:
                CreateFromEvent();
                break;
        }
    }

    private string ResolvedName => string.IsNullOrWhiteSpace(Name) ? DefaultName : Name.Trim();

    private bool NameWasCustomised => !string.Equals(ResolvedName, DefaultName, StringComparison.Ordinal);

    private void CreateBlank()
    {
        using var context = PaperbunkrDb.CreateContext();
        var now = DateTime.UtcNow;
        var list = new ReadingList
        {
            Name = ResolvedName,
            SortOrder = context.ReadingLists.Count(),
            Type = ReadingListType.User,
            CreatedAt = now,
            UpdatedAt = now,
        };
        context.ReadingLists.Add(list);
        context.SaveChanges();
        _onCreated(list.Id);
    }

    private async Task ImportFileAsync()
    {
        string? path = await _filePicker.PickOpenFileAsync("Import Reading List", "cbl", "Reading List (.cbl / .csv)");
        if (path is null)
        {
            return;
        }

        if (RequestImportReview is not null && (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) || CblFile.Detect(path) == CblFileKind.ReadingList))
        {
            try
            {
                var prepared = await Task.Run(() => path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? CsvReadingListIO.Prepare(path) : CblReadingListIO.Prepare(path));
                if (NameWasCustomised) prepared = prepared with { Name = ResolvedName };
                await RequestImportReview(new PreparedImport(new[] { prepared }, Array.Empty<string>()));
            }
            catch (Exception ex) { StatusMessage = ex.Message; }
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        int listId;
        if (path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
        {
            var result = CsvReadingListIO.Import(context, path, NameWasCustomised ? ResolvedName : null);
            listId = result.List.Id;
        }
        else
        {
            CblImportResult imported = CblImport.ImportAny(context, path);
            if (imported.Kind == CblFileKind.SmartList)
            {
                ReportSmartListImport(imported);
                return;
            }

            var list = imported.ReadingList!;
            if (NameWasCustomised)
            {
                list.Name = ResolvedName;
                context.SaveChanges();
            }

            listId = list.Id;
        }

        _onCreated(listId);
    }

    private void ReportSmartListImport(CblImportResult imported)
    {
        var notes = imported.Warnings.Select(w => w.ToString()).ToList();
        if (imported.Refused)
        {
            notes.Add(imported.RefusedReason!);
            StatusMessage = imported.RefusedReason;
        }
        else
        {
            StatusMessage = $"That file is a ComicRack smart list. Imported it as the smart list '{imported.SmartList!.Name}' - find it on the Smart screen.";
        }

        CeImportAlerts.RaiseIfAny(_activity, notes, "smart list");
    }

    private void CreateFromEvent()
    {
        if (SelectedStoryEvent is not { } option)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var storyEvent = context.StoryEvents
            .Include(e => e.Members)
            .FirstOrDefault(e => e.Id == option.Id);
        if (storyEvent is null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var list = new ReadingList
        {
            Name = NameWasCustomised ? ResolvedName : storyEvent.Name,
            SortOrder = context.ReadingLists.Count(),
            Type = ReadingListType.Event,
            StoryEventId = storyEvent.Id,
            CreatedAt = now,
            UpdatedAt = now,
        };

        int sortOrder = 0;
        foreach (var member in storyEvent.Members.OrderBy(m => m.Position))
        {
            list.Items.Add(new ReadingListItem
            {
                IssueId = member.IssueId, SortOrder = sortOrder++, Role = member.Role,
                RoleSource = member.RoleSource, RoleReason = member.RoleReason,
                SuggestedRole = member.SuggestedRole, SuggestedReason = member.SuggestedReason, RoleSuggestionDismissed = member.RoleSuggestionDismissed,
            });
        }

        context.ReadingLists.Add(list);

        ReadingListManager.RecordCreatedWithItems(context, list, Paperbunkr.Data.Events.ReadingListChangeKind.Added);
        context.SaveChanges();
        _onCreated(list.Id);
    }

    public ObservableCollection<StoryEventOption> StoryEventOptions { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedStoryEventText))]
    private StoryEventOption? _selectedStoryEvent;

    partial void OnSelectedStoryEventChanged(StoryEventOption? value) => OnPropertyChanged(nameof(CanCreate));

    public IReadOnlyList<string> StoryEventNames => StoryEventOptions.Select(o => o.DisplayLabel).ToList();

    public string SelectedStoryEventText
    {
        get => SelectedStoryEvent?.DisplayLabel ?? string.Empty;
        set => SelectedStoryEvent = StoryEventOptions.FirstOrDefault(o => o.DisplayLabel == value || o.Name == value);
    }

    public ArcSourceOption[] ArcSourceOptions { get; }

    public string[] ArcSourceNames { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedArcSourceText))]
    [NotifyPropertyChangedFor(nameof(ArcSourceMarkKey))]
    private ArcSourceOption _selectedArcSource;

    public string? ArcSourceMarkKey => ReadingListSourceRegistry.GetMarkKey(SelectedArcSource.Key);

    public string SelectedArcSourceText
    {
        get => SelectedArcSource.DisplayName;
        set
        {
            var match = ArcSourceOptions.FirstOrDefault(o => o.DisplayName == value);
            if (match is not null)
            {
                SelectedArcSource = match;
            }
        }
    }

    [ObservableProperty]
    private string _arcSearchQuery = string.Empty;

    public ObservableCollection<ArcSearchResultRow> ArcSearchResults { get; } = new();

    [RelayCommand]
    private async Task SearchArc()
    {
        if (string.IsNullOrWhiteSpace(ArcSearchQuery))
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var source = ReadingListSourceRegistry.Get(context, SelectedArcSource.Key);
        if (source is null)
        {
            StatusMessage = $"{SelectedArcSource.DisplayName} needs credentials — set them in Preferences → Connections.";
            return;
        }

        ArcSearchResults.Clear();
        StatusMessage = "Searching…";
        try
        {
            var results = await source.SearchAsync(ArcSearchQuery, CancellationToken.None);
            foreach (var result in results)
            {
                ArcSearchResults.Add(new ArcSearchResultRow(result));
            }

            StatusMessage = results.Count == 0 ? $"{SelectedArcSource.DisplayName} returned nothing for \"{ArcSearchQuery.Trim()}\"." : null;
        }
        catch (ReadingListSourceException ex)
        {
            StatusMessage = ex.Message;
        }
    }

    [RelayCommand]
    private async Task UseArc(ArcSearchResultRow? row)
    {
        if (row is null)
        {
            return;
        }

        using var context = PaperbunkrDb.CreateContext();
        var source = ReadingListSourceRegistry.Get(context, SelectedArcSource.Key);
        if (source is null)
        {
            return;
        }

        try
        {
            if (RequestImportReview is not null)
            {
                var prepared = await ArcReadingListBuilder.PrepareAsync(source, row.Result, CancellationToken.None);
                if (NameWasCustomised) prepared = prepared with { Name = ResolvedName };
                await RequestImportReview(new PreparedImport(new[] { prepared }, Array.Empty<string>()));
                return;
            }
            var list = await ArcReadingListBuilder.CreateFromArcAsync(context, source, row.Result, CancellationToken.None);
            if (NameWasCustomised)
            {
                list.Name = ResolvedName;
                context.SaveChanges();
            }

            _onCreated(list.Id);
        }
        catch (Exception ex) when (ex is ReadingListSourceException or InvalidOperationException)
        {
            StatusMessage = ex.Message;
        }
    }

    public sealed partial class StoryEventRow : ObservableObject
{
    public StoryEventRow(StoryEventOption option) => Option = option;

    public StoryEventOption Option { get; }

    public string Name => Option.Name;

    public string TypeLabel => Option.TypeLabel;

    [ObservableProperty]
    private bool _isChosen;
}

public sealed record StoryEventOption(int Id, string Name, string TypeLabel = "")
    {
        public string DisplayLabel => string.IsNullOrWhiteSpace(TypeLabel) ? Name : $"{Name} · {TypeLabel}";
        public override string ToString() => Name;
    }
}
