using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class GoalEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<GoalScopeKind> FinishScopeKinds = new[]
    {
        GoalScopeKind.ReadingList, GoalScopeKind.Collection, GoalScopeKind.StoryEvent, GoalScopeKind.Continuity, GoalScopeKind.Creator,
    };

    public static readonly IReadOnlyList<GoalScopeKind> CountScopeKinds = new[]
    {
        GoalScopeKind.Series, GoalScopeKind.Publisher, GoalScopeKind.Genre, GoalScopeKind.ReadingList, GoalScopeKind.Collection,
        GoalScopeKind.StoryEvent, GoalScopeKind.Continuity, GoalScopeKind.Creator, GoalScopeKind.MediaType,
    };

    public static readonly IReadOnlyList<string> MediaTypes = new[] { "Comic", "Manga", "Manhwa", "Manhua", "Novel" };

    private readonly Action _onSaved;
    private readonly Action _onCancel;
    private bool _titleManuallyEdited;
    private bool _settingTitleProgrammatically;

    private readonly Dictionary<GoalScopeKind, IReadOnlyList<string>> _names = new();
    private readonly Dictionary<GoalScopeKind, Dictionary<string, string>> _idByName = new();
    private readonly Dictionary<GoalScopeKind, Dictionary<string, string>> _nameById = new();

    public GoalEditorViewModel(Action onSaved, Action onCancel)
    {
        _onSaved = onSaved;
        _onCancel = onCancel;

        using var context = PaperbunkrDb.CreateContext();
        LoadIdKind(GoalScopeKind.Series, context.Series.Select(s => new KeyValuePair<int, string>(s.Id, s.Name)).ToList());
        LoadIdKind(GoalScopeKind.ReadingList, context.ReadingLists.Select(l => new KeyValuePair<int, string>(l.Id, l.Name)).ToList());
        LoadIdKind(GoalScopeKind.Collection, context.Collections.Select(c => new KeyValuePair<int, string>(c.Id, c.Name)).ToList());
        LoadIdKind(GoalScopeKind.StoryEvent, context.StoryEvents.Select(e => new KeyValuePair<int, string>(e.Id, e.Name)).ToList());
        LoadIdKind(GoalScopeKind.Continuity, context.Continuities.Select(c => new KeyValuePair<int, string>(c.Id, c.Name)).ToList());
        LoadIdKind(GoalScopeKind.Creator, context.Creators.Select(c => new KeyValuePair<int, string>(c.Id, c.Name)).ToList());
        _names[GoalScopeKind.Publisher] = context.Issues.Select(i => i.Publisher).Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct().OrderBy(p => p).Select(p => p!).ToList();
        _names[GoalScopeKind.Genre] = context.IssueTags.Where(t => t.Field == IssueTagField.Genre).Select(t => t.Value)
            .Distinct().OrderBy(g => g).ToList();
        _names[GoalScopeKind.MediaType] = MediaTypes;

        PeriodOptions = new ObservableCollection<GoalPeriodOption>();
        ScopeRows.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(WholeLibrary));
            OnPropertyChanged(nameof(CanCreate));
            OnPropertyChanged(nameof(SummaryLine));
        };
        Reset();
    }

    public bool WholeLibrary => ScopeRows.Count == 0;

    public string SummaryLine => BuildSummary(Kind, Metric, TargetText, PeriodKind, WholeLibrary, ScopeRows.Count);

    public static string BuildSummary(GoalKind kind, GoalMetric metric, string target, GoalPeriodKind period, bool wholeLibrary, int scopeCount)
    {
        string where = wholeLibrary ? "anywhere in your library" : scopeCount == 1 ? "within 1 chosen scope" : $"within {scopeCount} chosen scopes";
        if (kind == GoalKind.Finish)
        {
            return wholeLibrary ? "Finish everything you pick as scope." : $"Finish everything {where}.";
        }

        string unit = metric == GoalMetric.Pages ? "pages" : "issues";
        string when = period switch
        {
            GoalPeriodKind.ThisYear => "this year",
            GoalPeriodKind.ThisMonth => "this month",
            GoalPeriodKind.NoDeadline => "with no deadline",
            _ => "in your chosen dates",
        };
        string count = int.TryParse(target, out int n) && n > 0 ? n.ToString() : "a number of";
        return $"Read {count} {unit} {when}, {where}.";
    }

    private void LoadIdKind(GoalScopeKind kind, List<KeyValuePair<int, string>> rows)
    {
        var byName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var byId = new Dictionary<string, string>();
        foreach (var (id, name) in rows.Where(r => !string.IsNullOrWhiteSpace(r.Value)).OrderBy(r => r.Key))
        {
            byName.TryAdd(name.Trim(), id.ToString());
            byId[id.ToString()] = name.Trim();
        }

        _idByName[kind] = byName;
        _nameById[kind] = byId;
        _names[kind] = byName.Keys.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private bool _isRenewing;

    public string DialogTitle => _isRenewing ? "Renew reading goal" : "New reading goal";

    public void Reset()
    {
        _isRenewing = false;
        OnPropertyChanged(nameof(DialogTitle));
        Kind = GoalKind.Count;
        Metric = GoalMetric.Items;
        TargetText = string.Empty;
        PeriodKind = GoalPeriodKind.ThisYear;
        CustomStart = null;
        CustomEnd = null;
        DistinctOnly = false;
        ScopeRows.Clear();
        _titleManuallyEdited = false;
        RebuildOptions();
        UpdateSuggestedTitle();
        NotifyShape();
    }

    public bool StartFinishGoal(GoalScopeKind kind, int id)
    {
        Reset();
        if (!FinishScopeKinds.Contains(kind) || !_nameById.TryGetValue(kind, out var names) || !names.TryGetValue(id.ToString(), out string? name))
        {
            return false;
        }

        SetKind(GoalKind.Finish);
        ScopeRows.Clear();
        ScopeRows.Add(NewRow(kind, name));
        UpdateSuggestedTitle();
        NotifyShape();
        return true;
    }

    public bool LoadFrom(int goalId)
    {
        Reset();

        using var context = PaperbunkrDb.CreateContext();
        var goal = context.ReadingGoals.Include(g => g.Scopes).AsNoTracking().FirstOrDefault(g => g.Id == goalId);
        if (goal is null)
        {
            return false;
        }

        _isRenewing = true;
        OnPropertyChanged(nameof(DialogTitle));
        SetKind(goal.Kind);
        ScopeRows.Clear();
        SetMetric(goal.Metric);
        TargetText = goal.Kind == GoalKind.Finish ? string.Empty : goal.Target.ToString();
        DistinctOnly = goal.DistinctOnly;
        SetPeriod(goal.PeriodKind);
        if (goal.PeriodKind == GoalPeriodKind.Custom)
        {
            int length = Math.Max(1, goal.PeriodEnd.DayNumber - goal.PeriodStart.DayNumber);
            CustomStart = DateTime.Today;
            CustomEnd = DateTime.Today.AddDays(length);
        }

        foreach (var (kind, value, label) in Paperbunkr.Data.Metadata.GoalResolver.FiltersOf(goal))
        {
            string? text = kind is GoalScopeKind.Publisher or GoalScopeKind.Genre or GoalScopeKind.MediaType
                ? value
                : value is not null && _nameById.TryGetValue(kind, out var names) && names.TryGetValue(value, out string? current) ? current : label;
            if (!string.IsNullOrWhiteSpace(text))
            {
                ScopeRows.Add(NewRow(kind, text));
            }
        }

        UpdateSuggestedTitle();
        NotifyShape();
        return true;
    }

    public ObservableCollection<GoalScopeRowViewModel> ScopeRows { get; } = new();

    public IReadOnlyList<GoalKindOption> KindOptions { get; } = new[]
    {
        new GoalKindOption(GoalKind.Count, "Count", "Read N issues or pages in a period"),
        new GoalKindOption(GoalKind.Finish, "Finish", "Finish everything in a list, collection, event or continuity"),
    };

    public IReadOnlyList<GoalMetricOption> MetricOptions { get; } = new[]
    {
        new GoalMetricOption(GoalMetric.Items, "Issues"),
        new GoalMetricOption(GoalMetric.Pages, "Pages"),
    };

    public ObservableCollection<GoalPeriodOption> PeriodOptions { get; }

    public IReadOnlyList<string> ScopeKindLabels
        => (Kind == GoalKind.Finish ? FinishScopeKinds : CountScopeKinds).Select(ScopeKindLabel).ToList();

    public static string ScopeKindLabel(GoalScopeKind kind) => kind switch
    {
        GoalScopeKind.Series => "Series",
        GoalScopeKind.Publisher => "Publisher",
        GoalScopeKind.Genre => "Genre",
        GoalScopeKind.ReadingList => "Reading list",
        GoalScopeKind.Collection => "Collection",
        GoalScopeKind.StoryEvent => "Story event",
        GoalScopeKind.Continuity => "Continuity",
        GoalScopeKind.Creator => "Creator",
        GoalScopeKind.MediaType => "Media type",
        _ => "Whole library",
    };

    internal static GoalScopeKind? ScopeKindFromLabel(string? label)
        => CountScopeKinds.Cast<GoalScopeKind?>().FirstOrDefault(k => string.Equals(ScopeKindLabel(k!.Value), label?.Trim(), StringComparison.OrdinalIgnoreCase));

    internal IReadOnlyList<string> NamesFor(GoalScopeKind kind) => _names.GetValueOrDefault(kind, Array.Empty<string>());

    internal (string Value, string Label)? Resolve(GoalScopeKind kind, string? text)
    {
        string trimmed = (text ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return null;
        }

        switch (kind)
        {
            case GoalScopeKind.Publisher:
            case GoalScopeKind.Genre:
                return (trimmed, trimmed);
            case GoalScopeKind.MediaType:
                string? media = MediaTypes.FirstOrDefault(m => string.Equals(m, trimmed, StringComparison.OrdinalIgnoreCase));
                return media is null ? null : (media, media);
            default:
                return _idByName.TryGetValue(kind, out var ids) && ids.TryGetValue(trimmed, out string? id) ? (id, _nameById[kind][id]) : null;
        }
    }

    private GoalScopeRowViewModel NewRow(GoalScopeKind kind, string text)
    {
        var row = new GoalScopeRowViewModel(this, kind, text);
        row.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(CanCreate));
            UpdateSuggestedTitle();
        };
        return row;
    }

    [RelayCommand]
    private void AddScope()
    {
        var first = (Kind == GoalKind.Finish ? FinishScopeKinds : CountScopeKinds)[0];
        ScopeRows.Add(NewRow(first, string.Empty));
        OnPropertyChanged(nameof(CanCreate));
    }

    [RelayCommand]
    private void RemoveScope(GoalScopeRowViewModel? row)
    {
        if (row is null)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            ScopeRows.Remove(row);
            OnPropertyChanged(nameof(CanCreate));
            UpdateSuggestedTitle();
        });
    }

    [RelayCommand]
    private void SetKind(GoalKind value)
    {
        Kind = value;
        if (value == GoalKind.Finish)
        {
            Metric = GoalMetric.Items;
            DistinctOnly = false;
            foreach (var stale in ScopeRows.Where(r => !FinishScopeKinds.Contains(r.Kind)).ToList())
            {
                ScopeRows.Remove(stale);
            }

            if (ScopeRows.Count == 0)
            {
                ScopeRows.Add(NewRow(FinishScopeKinds[0], string.Empty));
            }

            PeriodKind = GoalPeriodKind.NoDeadline;
        }
        else if (PeriodKind == GoalPeriodKind.NoDeadline)
        {
            PeriodKind = GoalPeriodKind.ThisYear;
        }

        RebuildOptions();
        UpdateSuggestedTitle();
        NotifyShape();
    }

    [RelayCommand]
    private void SetMetric(GoalMetric value)
    {
        Metric = value;
        foreach (var o in MetricOptions) o.IsActive = o.Value == value;
        UpdateSuggestedTitle();
    }

    [RelayCommand]
    private void SetPeriod(GoalPeriodKind value)
    {
        PeriodKind = value;
        foreach (var o in PeriodOptions) o.IsActive = o.Value == value;
        OnPropertyChanged(nameof(IsCustomPeriod));
        OnPropertyChanged(nameof(CanCreate));
        UpdateSuggestedTitle();
    }

    private void RebuildOptions()
    {
        foreach (var o in KindOptions) o.IsActive = o.Value == Kind;
        foreach (var o in MetricOptions) o.IsActive = o.Value == Metric;

        PeriodOptions.Clear();
        PeriodOptions.Add(new GoalPeriodOption(GoalPeriodKind.ThisYear, "This year"));
        PeriodOptions.Add(new GoalPeriodOption(GoalPeriodKind.ThisMonth, "This month"));
        PeriodOptions.Add(new GoalPeriodOption(GoalPeriodKind.Custom, "Custom range"));
        if (Kind == GoalKind.Finish)
        {
            PeriodOptions.Add(new GoalPeriodOption(GoalPeriodKind.NoDeadline, "No deadline"));
        }

        foreach (var o in PeriodOptions) o.IsActive = o.Value == PeriodKind;
    }

    private void NotifyShape()
    {
        OnPropertyChanged(nameof(IsFinishGoal));
        OnPropertyChanged(nameof(IsCountGoal));
        OnPropertyChanged(nameof(ScopeKindLabels));
        OnPropertyChanged(nameof(IsCustomPeriod));
        OnPropertyChanged(nameof(ScopeSectionHint));
        OnPropertyChanged(nameof(CanCreate));
        foreach (var row in ScopeRows)
        {
            row.RefreshKinds();
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SummaryLine))]
    private GoalKind _kind;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SummaryLine))]
    private GoalMetric _metric;

    [ObservableProperty]
    private string _targetText = string.Empty;

    partial void OnTargetTextChanged(string value)
    {
        OnPropertyChanged(nameof(SummaryLine));
        OnPropertyChanged(nameof(CanCreate));
        UpdateSuggestedTitle();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SummaryLine))]
    private GoalPeriodKind _periodKind;

    [ObservableProperty]
    private bool _distinctOnly;

    [ObservableProperty]
    private DateTime? _customStart;

    partial void OnCustomStartChanged(DateTime? value)
    {
        OnPropertyChanged(nameof(CanCreate));
        UpdateSuggestedTitle();
    }

    [ObservableProperty]
    private DateTime? _customEnd;

    partial void OnCustomEndChanged(DateTime? value)
    {
        OnPropertyChanged(nameof(CanCreate));
        UpdateSuggestedTitle();
    }

    [ObservableProperty]
    private string _title = string.Empty;

    partial void OnTitleChanged(string value)
    {
        if (!_settingTitleProgrammatically)
        {
            _titleManuallyEdited = true;
        }
    }

    public bool IsFinishGoal => Kind == GoalKind.Finish;

    public bool IsCountGoal => Kind == GoalKind.Count;

    public bool IsCustomPeriod => PeriodKind == GoalPeriodKind.Custom;

    public string ScopeSectionHint => Kind == GoalKind.Finish
        ? "What to finish. A goal finishes when every issue in all of these has been read."
        : "Optional. Every row has to match, e.g. Publisher + Reading list.";

    public bool CanCreate
    {
        get
        {
            if (ScopeRows.Any(r => !r.IsValid) || (Kind == GoalKind.Finish && ScopeRows.Count == 0))
            {
                return false;
            }

            if (Kind == GoalKind.Count && !(long.TryParse(TargetText, out long target) && target > 0))
            {
                return false;
            }

            return !IsCustomPeriod || (CustomStart is not null && CustomEnd is not null && CustomEnd > CustomStart);
        }
    }

    private void UpdateSuggestedTitle()
    {
        if (_titleManuallyEdited)
        {
            return;
        }

        string? scope = ScopeRows.Select(r => r.ValueText.Trim()).FirstOrDefault(t => t.Length > 0);
        string period = PeriodKind switch
        {
            GoalPeriodKind.ThisYear => " this year",
            GoalPeriodKind.ThisMonth => " this month",
            GoalPeriodKind.Custom when CustomEnd is { } end => $" by {end:MMM d, yyyy}",
            GoalPeriodKind.Custom => " by a set date",
            _ => string.Empty,
        };

        string text;
        if (Kind == GoalKind.Finish)
        {
            text = $"Finish {scope ?? "…"}{period}";
        }
        else
        {
            string unit = Metric == GoalMetric.Items ? "issues" : "pages";
            string target = long.TryParse(TargetText, out long t) ? t.ToString("N0") : "N";
            text = $"Read {target} {unit}{(scope is null ? string.Empty : $" from {scope}")}{period}";
        }

        _settingTitleProgrammatically = true;
        Title = text;
        _settingTitleProgrammatically = false;
    }

    [RelayCommand]
    private void Create()
    {
        if (!CanCreate)
        {
            return;
        }

        var today = DateOnly.FromDateTime(DateTime.Now);
        DateOnly periodStart, periodEnd;
        switch (PeriodKind)
        {
            case GoalPeriodKind.ThisYear:
                periodStart = new DateOnly(today.Year, 1, 1);
                periodEnd = new DateOnly(today.Year, 12, 31);
                break;
            case GoalPeriodKind.ThisMonth:
                periodStart = new DateOnly(today.Year, today.Month, 1);
                periodEnd = periodStart.AddMonths(1).AddDays(-1);
                break;
            case GoalPeriodKind.NoDeadline:
                periodStart = today;
                periodEnd = DateOnly.MaxValue;
                break;
            default:
                periodStart = DateOnly.FromDateTime(CustomStart!.Value.Date);
                periodEnd = DateOnly.FromDateTime(CustomEnd!.Value.Date);
                break;
        }

        var scopes = new List<ReadingGoalScope>();
        foreach (var row in ScopeRows)
        {
            if (row.Resolved is not { } resolved)
            {
                return;
            }

            scopes.Add(new ReadingGoalScope { Kind = row.Kind, Value = resolved.Value, Label = resolved.Label });
        }

        bool finish = Kind == GoalKind.Finish;
        using var context = PaperbunkrDb.CreateContext();
        context.ReadingGoals.Add(new ReadingGoal
        {
            Title = string.IsNullOrWhiteSpace(Title) ? "Reading goal" : Title.Trim(),
            Kind = Kind,
            Metric = finish ? GoalMetric.Items : Metric,
            Target = finish ? 0 : long.Parse(TargetText),
            DistinctOnly = !finish && DistinctOnly,
            PeriodKind = PeriodKind,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
            ScopeKind = GoalScopeKind.Library,
            Scopes = scopes,
            CreatedUtc = DateTime.UtcNow,
        });
        context.SaveChanges();

        _onSaved();
    }

    [RelayCommand]
    private void Cancel() => _onCancel();
}

public sealed partial class GoalScopeRowViewModel : ObservableObject
{
    private readonly GoalEditorViewModel _owner;
    private bool _syncing;

    internal GoalScopeRowViewModel(GoalEditorViewModel owner, GoalScopeKind kind, string valueText)
    {
        _owner = owner;
        _syncing = true;
        Kind = kind;
        KindLabel = GoalEditorViewModel.ScopeKindLabel(kind);
        ValueText = valueText;
        _syncing = false;
    }

    public GoalScopeKind Kind { get; private set; }

    [ObservableProperty]
    private string _kindLabel = string.Empty;

    partial void OnKindLabelChanged(string value)
    {
        if (_syncing || GoalEditorViewModel.ScopeKindFromLabel(value) is not { } kind || kind == Kind)
        {
            return;
        }

        Kind = kind;
        ValueText = string.Empty;
        OnPropertyChanged(nameof(Kind));
        OnPropertyChanged(nameof(Suggestions));
        OnPropertyChanged(nameof(Watermark));
        OnPropertyChanged(nameof(IsValid));
    }

    [ObservableProperty]
    private string _valueText = string.Empty;

    partial void OnValueTextChanged(string value) => OnPropertyChanged(nameof(IsValid));

    public IReadOnlyList<string> KindLabels => _owner.ScopeKindLabels;

    internal void RefreshKinds() => OnPropertyChanged(nameof(KindLabels));

    public IReadOnlyList<string> Suggestions => _owner.NamesFor(Kind);

    public string Watermark => Kind switch
    {
        GoalScopeKind.Series => "Series name",
        GoalScopeKind.Publisher => "Publisher",
        GoalScopeKind.Genre => "Genre",
        GoalScopeKind.ReadingList => "Reading list name",
        GoalScopeKind.Collection => "Collection name",
        GoalScopeKind.StoryEvent => "Story event name",
        GoalScopeKind.Continuity => "Continuity name",
        GoalScopeKind.Creator => "Creator name",
        GoalScopeKind.MediaType => "Comic, Manga, Novel…",
        _ => string.Empty,
    };

    internal (string Value, string Label)? Resolved => _owner.Resolve(Kind, ValueText);

    public bool IsValid => Resolved is not null;
}

public sealed partial class GoalKindOption : ObservableObject
{
    public GoalKindOption(GoalKind value, string label, string description)
    {
        Value = value;
        Label = label;
        Description = description;
    }

    public GoalKind Value { get; }

    public string Label { get; }

    public string Description { get; }

    [ObservableProperty]
    private bool _isActive;
}

public sealed partial class GoalMetricOption : ObservableObject
{
    public GoalMetricOption(GoalMetric value, string label)
    {
        Value = value;
        Label = label;
    }

    public GoalMetric Value { get; }

    public string Label { get; }

    [ObservableProperty]
    private bool _isActive;
}

public sealed partial class GoalPeriodOption : ObservableObject
{
    public GoalPeriodOption(GoalPeriodKind value, string label)
    {
        Value = value;
        Label = label;
    }

    public GoalPeriodKind Value { get; }

    public string Label { get; }

    [ObservableProperty]
    private bool _isActive;
}
