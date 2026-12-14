using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using Avalonia.Threading;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Organizing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.Data;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Naming;
using Paperbunkr.Plugins.Automation;

namespace Paperbunkr.App.Scraper;

public sealed record InsertableToken(string Token, IRelayCommand<string> InsertIntoFolder, IRelayCommand<string> InsertIntoFile);

public sealed partial class ExcludeConditionRowViewModel : ObservableObject
{
    private readonly Action<ExcludeConditionRowViewModel> _onRemove;

    public static IReadOnlyList<SmartListField> AllFields { get; } = Enum.GetValues<SmartListField>();

    public static IReadOnlyList<SmartListOperator> AllOperators { get; } = Enum.GetValues<SmartListOperator>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FieldText))]
    private SmartListField _field;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OperatorText))]
    private SmartListOperator _op;

    public static IReadOnlyList<string> FieldNames { get; } = Enum.GetNames<SmartListField>();

    public static IReadOnlyList<string> OperatorNames { get; } = Enum.GetNames<SmartListOperator>();

    public string FieldText
    {
        get => Field.ToString();
        set
        {
            if (Enum.TryParse<SmartListField>(value, ignoreCase: true, out var parsed))
            {
                Field = parsed;
            }
        }
    }

    public string OperatorText
    {
        get => Op.ToString();
        set
        {
            if (Enum.TryParse<SmartListOperator>(value, ignoreCase: true, out var parsed))
            {
                Op = parsed;
            }
        }
    }

    [ObservableProperty]
    private string _value;

    [ObservableProperty]
    private bool _not;

    public ExcludeConditionRowViewModel(SmartListField field, SmartListOperator op, string value, bool not, Action<ExcludeConditionRowViewModel> onRemove)
    {
        _field = field;
        _op = op;
        _value = value;
        _not = not;
        _onRemove = onRemove;
    }

    public PluginCondition ToCondition() => new(Field, Op, Value ?? string.Empty, Not: Not);

    [RelayCommand]
    private void Remove() => _onRemove(this);
}

public sealed partial class MonthNameRowViewModel : ObservableObject
{
    public MonthNameRowViewModel(int number, string name)
    {
        Number = number;
        _name = name;
    }

    public int Number { get; }

    public string Label => Number <= 12 ? Number.ToString(System.Globalization.CultureInfo.InvariantCulture) : $"Season {Number - 12}";

    public string DefaultName => FieldResolvers.DefaultMonthNames[Number];

    [ObservableProperty]
    private string _name;
}

public sealed partial class OrganizerProfileRowViewModel : ObservableObject
{
    public int Id { get; }

    public IReadOnlyList<MonthNameRowViewModel> MonthNames { get; }

    [RelayCommand]
    private void ResetMonthNames()
    {
        foreach (var row in MonthNames)
        {
            row.Name = row.DefaultName;
        }
    }

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private string _folderTemplate;

    [ObservableProperty]
    private string _fileTemplate;

    [ObservableProperty]
    private string _baseFolder;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ModeText))]
    private OrganizerMode _mode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CollisionPolicyText))]
    private AutomationCollisionPolicy _automationCollisionPolicy;

    public static IReadOnlyList<string> ModeNames { get; } = Enum.GetNames<OrganizerMode>();

    public static IReadOnlyList<string> CollisionPolicyNames { get; } = Enum.GetNames<AutomationCollisionPolicy>();

    public string ModeText
    {
        get => Mode.ToString();
        set
        {
            if (Enum.TryParse<OrganizerMode>(value, ignoreCase: true, out var parsed))
            {
                Mode = parsed;
            }
        }
    }

    public string CollisionPolicyText
    {
        get => AutomationCollisionPolicy.ToString();
        set
        {
            if (Enum.TryParse<AutomationCollisionPolicy>(value, ignoreCase: true, out var parsed))
            {
                AutomationCollisionPolicy = parsed;
            }
        }
    }

    [ObservableProperty]
    private bool _removeEmptyFolders;

    [ObservableProperty]
    private bool _useForScheduledRun;

    [ObservableProperty]
    private bool _useFolder;

    [ObservableProperty]
    private bool _useFileName;

    [ObservableProperty]
    private string _emptyFolder;

    [ObservableProperty]
    private string _emptyDataText;

    [ObservableProperty]
    private bool _failEmptyValues;

    [ObservableProperty]
    private string _failedFieldsText;

    [ObservableProperty]
    private string _excludeFoldersText;

    public ExcludeGroupViewModel RootGroup { get; }

    public ObservableCollection<ExcludeConditionRowViewModel> ExcludeConditions => RootGroup.Conditions;

    public bool ExcludeMatchAny
    {
        get => RootGroup.MatchAny;
        set => RootGroup.MatchAny = value;
    }

    public OrganizerProfileRowViewModel(OrganizerProfile profile)
    {
        Id = profile.Id;
        _name = profile.Name;
        _folderTemplate = profile.FolderTemplate;
        _fileTemplate = profile.FileTemplate;
        _baseFolder = profile.BaseFolder;
        _mode = profile.Mode;
        _automationCollisionPolicy = profile.AutomationCollisionPolicy;
        _removeEmptyFolders = profile.RemoveEmptyFolders;
        _useForScheduledRun = profile.UseForScheduledRun;
        _useFolder = profile.UseFolder;
        _useFileName = profile.UseFileName;
        _emptyFolder = profile.EmptyFolder;
        _emptyDataText = string.Join(Environment.NewLine, profile.EmptyData.Select(e => $"{e.Key}={e.Value}"));
        _failEmptyValues = profile.FailEmptyValues;
        _failedFieldsText = string.Join(", ", profile.FailedFields);
        _excludeFoldersText = string.Join(Environment.NewLine, profile.ExcludeFolders);

        PluginConditionGroup? rule = null;
        if (!string.IsNullOrEmpty(profile.ExcludeRuleJson))
        {
            try
            {
                rule = JsonSerializer.Deserialize<PluginConditionGroup>(profile.ExcludeRuleJson);
            }
            catch (JsonException)
            {
            }
        }

        RootGroup = rule is null ? new ExcludeGroupViewModel(matchAny: true) : ExcludeGroupViewModel.From(rule);

        var saved = profile.MonthNames;
        MonthNames = FieldResolvers.DefaultMonthNames.OrderBy(m => m.Key)
            .Select(m => new MonthNameRowViewModel(m.Key, saved.TryGetValue(m.Key, out string? name) && !string.IsNullOrWhiteSpace(name) ? name : m.Value))
            .ToList();
    }

    private Dictionary<int, string> MonthNamesForSave()
    {
        var names = MonthNames.ToDictionary(m => m.Number, m => string.IsNullOrWhiteSpace(m.Name) ? m.DefaultName : m.Name.Trim());
        return names.All(n => n.Value == FieldResolvers.DefaultMonthNames[n.Key]) ? new Dictionary<int, string>() : names;
    }

    public void AddExcludeCondition() => RootGroup.AddConditionCommand.Execute(null);

    public OrganizerProfile ToProfile() => new()
    {
        Id = Id,
        Name = Name,
        FolderTemplate = FolderTemplate,
        FileTemplate = FileTemplate,
        BaseFolder = BaseFolder,
        Mode = Mode,
        AutomationCollisionPolicy = AutomationCollisionPolicy,
        RemoveEmptyFolders = RemoveEmptyFolders,
        UseForScheduledRun = UseForScheduledRun,
        UseFolder = UseFolder,
        UseFileName = UseFileName,
        EmptyFolder = EmptyFolder ?? string.Empty,
        EmptyData = ParseEmptyData(EmptyDataText),
        FailEmptyValues = FailEmptyValues,
        FailedFields = SplitList(FailedFieldsText, ',').ToList(),
        ExcludeFolders = SplitList(ExcludeFoldersText, '\n', '\r').ToList(),
        ExcludeRuleJson = RootGroup.IsEmpty ? null : JsonSerializer.Serialize(RootGroup.ToGroup()),
        MonthNames = MonthNamesForSave(),
    };

    private static IEnumerable<string> SplitList(string? text, params char[] separators) =>
        (text ?? string.Empty).Split(separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static Dictionary<string, string> ParseEmptyData(string? text)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in SplitList(text, '\n', '\r'))
        {
            int equals = line.IndexOf('=');
            if (equals > 0 && line[(equals + 1)..].Trim() is { Length: > 0 } value)
            {
                result[line[..equals].Trim().Trim('<', '>')] = value;
            }
        }

        return result;
    }
}

public sealed partial class ProfileManagerViewModel : ObservableObject
{
    private readonly OrganizerProfileStore _store;
    private readonly Action? _onProfilesChanged;
    private readonly LibraryOrganizerService? _organizerService;
    private readonly Func<PaperbunkrDbContext>? _createDbContext;
    private readonly IActivityService? _activity;
    private readonly IFilePickerService? _filePicker;

    public ObservableCollection<OrganizerProfileRowViewModel> Profiles { get; } = new();

    [ObservableProperty]
    private OrganizerProfileRowViewModel? _selected;

    [ObservableProperty]
    private bool _isUndoing;

    [ObservableProperty]
    private string? _undoStatusMessage;

    [ObservableProperty]
    private string? _saveStatusMessage;

    public IReadOnlyList<OrganizerMode> AvailableModes { get; } = Enum.GetValues<OrganizerMode>();

    public IReadOnlyList<AutomationCollisionPolicy> AvailableCollisionPolicies { get; } = Enum.GetValues<AutomationCollisionPolicy>();

    public IReadOnlyList<InsertableToken> InsertableTokens { get; }

    public ProfileManagerViewModel(
        OrganizerProfileStore store,
        Action? onProfilesChanged = null,
        LibraryOrganizerService? organizerService = null,
        Func<PaperbunkrDbContext>? createDbContext = null,
        IActivityService? activity = null,
        IFilePickerService? filePicker = null)
    {
        _activity = activity;
        _filePicker = filePicker;
        _store = store;
        _onProfilesChanged = onProfilesChanged;
        _organizerService = organizerService;
        _createDbContext = createDbContext;

        string[] tokens =
        [
            "{<series>}", "{ Vol.<volume>}", "{ #<number2>}", "{ (of <count2>)}", "{ ({<month>, }<year>)}",
            "{<publisher>}", "{<imprint>}", "{<format>}", "{<genre(, )>}", "{<tags(, )>}",
        ];
        InsertableTokens = tokens.Select(t => new InsertableToken(t, InsertFolderTokenCommand, InsertFileTokenCommand)).ToList();

        Refresh();
    }

    public void Reload()
    {
        Refresh();
        _previewSample = null;
        SchedulePreview();
    }

    private void Refresh()
    {
        int? previouslySelectedId = Selected?.Id;
        _suspendPreview = true;
        try
        {
            Profiles.Clear();
            foreach (OrganizerProfile profile in _store.GetAll())
            {
                Profiles.Add(new OrganizerProfileRowViewModel(profile));
            }

            Selected = Profiles.FirstOrDefault(p => p.Id == previouslySelectedId) ?? Profiles.FirstOrDefault();
        }
        finally
        {
            _suspendPreview = false;
        }

        _onProfilesChanged?.Invoke();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPathTab))]
    [NotifyPropertyChangedFor(nameof(IsBehaviorTab))]
    [NotifyPropertyChangedFor(nameof(IsRulesTab))]
    private string _profileTab = "path";

    public bool IsPathTab => ProfileTab == "path";

    public bool IsBehaviorTab => ProfileTab == "behavior";

    public bool IsRulesTab => ProfileTab == "rules";

    [RelayCommand]
    private void ShowProfileTab(string? tab) => ProfileTab = tab is "behavior" or "rules" ? tab : "path";

    public ObservableCollection<PreviewRowViewModel> PreviewRows { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreviewMessage))]
    private string? _previewMessage;

    public bool HasPreviewMessage => !string.IsNullOrEmpty(PreviewMessage);

    internal TimeSpan PreviewDelay { get; set; } = TimeSpan.FromMilliseconds(350);

    private static readonly HashSet<string> PreviewInputs = new(StringComparer.Ordinal)
    {
        nameof(OrganizerProfileRowViewModel.FolderTemplate), nameof(OrganizerProfileRowViewModel.FileTemplate),
        nameof(OrganizerProfileRowViewModel.BaseFolder), nameof(OrganizerProfileRowViewModel.UseFolder),
        nameof(OrganizerProfileRowViewModel.UseFileName), nameof(OrganizerProfileRowViewModel.EmptyFolder),
        nameof(OrganizerProfileRowViewModel.EmptyDataText), nameof(OrganizerProfileRowViewModel.FailEmptyValues),
        nameof(OrganizerProfileRowViewModel.FailedFieldsText), nameof(OrganizerProfileRowViewModel.ExcludeFoldersText),
    };

    internal Task? PreviewTask { get; private set; }

    private bool _suspendPreview;
    private CancellationTokenSource? _previewCts;
    private List<Issue>? _previewSample;

    partial void OnSelectedChanged(OrganizerProfileRowViewModel? oldValue, OrganizerProfileRowViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= OnSelectedRowPropertyChanged;
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += OnSelectedRowPropertyChanged;
        }

        if (!_suspendPreview)
        {
            SchedulePreview();
        }
    }

    private void OnSelectedRowPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not null && PreviewInputs.Contains(e.PropertyName))
        {
            SchedulePreview();
        }
    }

    private void SchedulePreview()
    {
        if (_organizerService is null || _createDbContext is null || Selected is null)
        {
            return;
        }

        _previewCts?.Cancel();
        var cts = _previewCts = new CancellationTokenSource();
        var snapshot = Selected.ToProfile();
        var delay = PreviewDelay;
        PreviewTask = Task.Run(async () =>
        {
            try
            {
                if (delay > TimeSpan.Zero)
                {
                    await Task.Delay(delay, cts.Token).ConfigureAwait(false);
                }

                await ComputePreviewAsync(snapshot, cts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                ShowPreview(Array.Empty<PreviewRowViewModel>(), $"The preview could not be computed: {ex.Message}");
            }
        });
    }

    [RelayCommand]
    private async Task RefreshPreview()
    {
        if (Selected is null)
        {
            ShowPreview(Array.Empty<PreviewRowViewModel>(), null);
            return;
        }

        _previewSample = null;
        await ComputePreviewAsync(Selected.ToProfile(), CancellationToken.None).ConfigureAwait(false);
    }

    private async Task ComputePreviewAsync(OrganizerProfile profile, CancellationToken cancellationToken)
    {
        if (_organizerService is null || _createDbContext is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(profile.BaseFolder))
        {
            ShowPreview(Array.Empty<PreviewRowViewModel>(), "Set a base folder to see where the files would go.");
            return;
        }

        if (TemplateProblem(profile) is { } problem)
        {
            ShowPreview(Array.Empty<PreviewRowViewModel>(), problem);
            return;
        }

        if (_previewSample is null)
        {
            using var context = _createDbContext();
            _previewSample = OrganizerPreviewSample.Pick(context);
        }

        var sample = _previewSample;
        if (sample.Count == 0)
        {
            ShowPreview(Array.Empty<PreviewRowViewModel>(), "Add comics to your library to see a preview.");
            return;
        }

        var plan = await _organizerService.PreviewAsync(sample, profile, _createDbContext).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        ShowPreview(sample.Select(issue => DescribePreview(issue, plan, profile)).ToList(), null);
    }

    private static PreviewRowViewModel DescribePreview(Issue issue, OrganizePlan plan, OrganizerProfile profile)
    {
        var move = plan.Moves.FirstOrDefault(m => m.Issue.Id == issue.Id);
        string label = move is not null ? OrganizePlanSummary.Describe(move) : $"{issue.Series?.Name} #{issue.Number}".Trim();
        if (move is null)
        {
            return new PreviewRowViewModel(label, "Left where it is - it is in an excluded folder.", isProblem: false);
        }

        if (move.Problem is not null)
        {
            return new PreviewRowViewModel(label, move.Problem, isProblem: true);
        }

        if (move.SkipReason is not null)
        {
            return new PreviewRowViewModel(label, $"Left where it is - {move.SkipReason}.", isProblem: false);
        }

        if (move.IsAlreadyInPlace)
        {
            return new PreviewRowViewModel(label, "Already in the right place.", isProblem: false);
        }

        string relative = System.IO.Path.GetRelativePath(profile.BaseFolder, move.DestinationPath);
        return new PreviewRowViewModel(label, "→ " + (relative.StartsWith("..", StringComparison.Ordinal) ? move.DestinationPath : relative), isProblem: false);
    }

    private void ShowPreview(IReadOnlyList<PreviewRowViewModel> rows, string? message)
    {
        void Apply()
        {
            PreviewRows.Clear();
            foreach (var row in rows)
            {
                PreviewRows.Add(row);
            }

            PreviewMessage = message;
        }

        if (Dispatcher.UIThread.CheckAccess())
        {
            Apply();
        }
        else
        {
            Dispatcher.UIThread.Post(Apply);
        }
    }

    private static string? TemplateProblem(OrganizerProfile profile)
    {
        string? problem = profile.UseFolder && TemplateValidator.Validate(profile.FolderTemplate, allowEmpty: true) is { } folderProblem ? $"Folder template: {folderProblem}" : null;
        return problem ?? (profile.UseFileName && TemplateValidator.Validate(profile.FileTemplate, allowEmpty: false) is { } fileProblem ? $"File template: {fileProblem}" : null);
    }

    [RelayCommand]
    private void AddProfile()
    {
        OrganizerProfile saved = _store.Save(new OrganizerProfile { Name = "New Profile" });
        Refresh();
        Selected = Profiles.FirstOrDefault(p => p.Id == saved.Id);
    }

    public bool CanImport => _filePicker is not null;

    [ObservableProperty]
    private string? _importStatusMessage;

    public ObservableCollection<string> ImportNotes { get; } = new();

    public bool HasImportNotes => ImportNotes.Count > 0;

    [RelayCommand]
    private void DismissImportNotes()
    {
        ImportNotes.Clear();
        OnPropertyChanged(nameof(HasImportNotes));
    }

    [RelayCommand]
    private async Task ImportProfiles()
    {
        if (_filePicker is null)
        {
            return;
        }

        IReadOnlyList<string> paths = await _filePicker.PickOpenFilesAsync("Import Library Organizer profiles", "lop", "Library Organizer profiles (.lop)");
        if (paths.Count == 0)
        {
            return;
        }

        Paperbunkr.App.Scraper.Import.LopImportSummary summary = Paperbunkr.App.Scraper.Import.LopProfileImporter.Import(_store, paths);
        Refresh();
        if (summary.Saved.Count > 0)
        {
            Selected = Profiles.FirstOrDefault(p => p.Id == summary.Saved[0].Id);
        }

        ImportNotes.Clear();
        foreach (string note in summary.Notes)
        {
            ImportNotes.Add(note);
        }

        OnPropertyChanged(nameof(HasImportNotes));
        ImportStatusMessage = summary.Failed
            ? "Nothing was imported."
            : summary.FilesFailed == 0
                ? summary.Rejected == 0
                    ? $"Imported {summary.Saved.Count} profile{(summary.Saved.Count == 1 ? "" : "s")}."
                    : $"Imported {summary.Saved.Count}; {summary.Rejected} not imported (see the notes)."
                : $"Imported {summary.Saved.Count} profile{(summary.Saved.Count == 1 ? "" : "s")}" +
                  (summary.Rejected > 0 ? $"; {summary.Rejected} not imported" : "") +
                  $"; {summary.FilesFailed} file{(summary.FilesFailed == 1 ? " failed" : "s failed")} (see the notes).";
    }

    [RelayCommand]
    private void SaveSelected()
    {
        if (Selected is null)
        {
            return;
        }

        string? problem = TemplateProblem(Selected.ToProfile());
        SaveStatusMessage = problem;
        if (problem is not null)
        {
            return;
        }

        _store.Save(Selected.ToProfile());
        Refresh();
    }

    [RelayCommand]
    private void DeleteSelected()
    {
        if (Selected is null)
        {
            return;
        }

        _store.Delete(Selected.Id);
        Refresh();
    }

    [RelayCommand]
    private void AddExcludeCondition() => Selected?.AddExcludeCondition();

    [RelayCommand]
    private void InsertFolderToken(string token)
    {
        if (Selected is not null)
        {
            Selected.FolderTemplate += token;
        }
    }

    [RelayCommand]
    private void InsertFileToken(string token)
    {
        if (Selected is not null)
        {
            Selected.FileTemplate += token;
        }
    }

    [RelayCommand]
    private async Task UndoLastOrganize()
    {
        if (_organizerService is null || _createDbContext is null || IsUndoing)
        {
            return;
        }

        IsUndoing = true;
        UndoStatusMessage = null;
        using var job = _activity?.StartJob(ActivityJobKind.Import, "Undoing the last organize", cancellable: false);
        try
        {
            UndoResult result = await _organizerService.UndoLastOrganizeAsync(_createDbContext);
            UndoStatusMessage = result switch
            {
                { Reversed: 0, Failed: 0 } => "Nothing to undo - no recent organize batch found.",
                { Failed: 0 } => $"Reversed {result.Reversed} file(s).",
                _ => $"Reversed {result.Reversed} file(s); {result.Failed} failed: {string.Join("; ", result.Errors)}",
            };
            job?.Succeed(UndoStatusMessage, itemsProcessed: result.Reversed, itemsFailed: result.Failed);
        }
        catch (Exception ex)
        {
            UndoStatusMessage = $"Undo failed: {ex.Message}";
            job?.Fail(UndoStatusMessage, ex: ex);
        }
        finally
        {
            IsUndoing = false;
        }
    }
}
