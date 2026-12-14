using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Plugins;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Plugins;
using Paperbunkr.Plugins.Hooks;

namespace Paperbunkr.App.ViewModels;

public partial class SmartScreenViewModel
{
    private readonly Dictionary<int, Command> _pluginListCommands = new();
    private int? _activePluginListId;
    private PluginHostService? _pluginHost;
    private Command? _groupedReviewCommand;
    private DispatcherTimer? _resolveArmRevertTimer;

    public ObservableCollection<SmartListSummary> PluginLists { get; } = new();

    public bool HasPluginHost => _pluginHost is not null;

    public ObservableCollection<PluginGroupRowViewModel> GroupedReviewRows { get; } = new();

    [ObservableProperty]
    private bool _isGroupedReviewOpen;

    [ObservableProperty]
    private bool _isResolveArmed;

    public int GroupedReviewDeleteCount => GroupedReviewRows.Sum(r => r.DeleteCount);

    public bool HasGroupedReviewDeletions => GroupedReviewDeleteCount > 0;

    public string ResolveAllLabel => IsResolveArmed
        ? $"Confirm delete {GroupedReviewDeleteCount} file{(GroupedReviewDeleteCount == 1 ? "" : "s")}?"
        : $"Delete {GroupedReviewDeleteCount} duplicate file{(GroupedReviewDeleteCount == 1 ? "" : "s")}";

    private void NotifyGroupedReviewChanged()
    {
        OnPropertyChanged(nameof(GroupedReviewDeleteCount));
        OnPropertyChanged(nameof(HasGroupedReviewDeletions));
        OnPropertyChanged(nameof(ResolveAllLabel));
    }

    [RelayCommand]
    private void CloseGroupedReview()
    {
        IsGroupedReviewOpen = false;
        CancelResolveArm();
        GroupedReviewRows.Clear();
        _groupedReviewCommand = null;
    }

    private void CancelResolveArm()
    {
        _resolveArmRevertTimer?.Stop();
        _resolveArmRevertTimer = null;
        IsResolveArmed = false;
    }

    [RelayCommand]
    private async Task ResolveAll()
    {
        if (!IsResolveArmed)
        {
            IsResolveArmed = true;
            OnPropertyChanged(nameof(ResolveAllLabel));
            _resolveArmRevertTimer?.Stop();
            _resolveArmRevertTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            _resolveArmRevertTimer.Tick += (_, _) =>
            {
                CancelResolveArm();
                OnPropertyChanged(nameof(ResolveAllLabel));
            };
            _resolveArmRevertTimer.Start();
            return;
        }

        CancelResolveArm();

        var command = _groupedReviewCommand;
        var rows = GroupedReviewRows.Where(r => !r.IsSkipped).ToList();

        using (var context = PaperbunkrDb.CreateContext())
        {
            foreach (var row in rows)
            {
                foreach (var book in row.Books.Where(b => b.Id != row.SelectedKeepIssueId))
                {
                    var issue = context.Issues.Find(book.Id);
                    if (issue is not null)
                    {
                        LibraryDeletionHelper.RemoveIssue(context, issue);
                    }
                }
            }

            context.SaveChanges();
        }

        CloseGroupedReview();
        if (command is not null)
        {
            await LoadPluginListAsync(_pluginListCommands.FirstOrDefault(kv => kv.Value == command).Key);
        }
    }

    public void AttachHost(PluginHostService host)
    {
        _pluginHost = host;
        OnPropertyChanged(nameof(HasPluginHost));
        _pluginListCommands.Clear();
        int syntheticId = -1;
        foreach (var command in host.Engine.GetCommands(PluginHooks.CreateBookList))
        {
            _pluginListCommands[syntheticId--] = command;
        }

        RebuildSummaries();
    }

    private List<SmartListSummary> PluginSummaries() => _pluginListCommands
        .Select(pair => new SmartListSummary
        {
            Id = pair.Key,
            Name = pair.Value.Name,
            TargetKind = SmartListTargetKind.Issue,
            IsSystem = true,
            IsActive = pair.Key == _activePluginListId && IsPluginList,
            ChipBrush = SeriesCardSample.CoverBrushFor(pair.Value.Name),
            Description = "Recomputed by the plugin each time you open it",
            CountNoun = "plugin list",
        })
        .ToList();

    private async Task LoadPluginListAsync(int syntheticId)
    {
        if (_pluginHost is null || !_pluginListCommands.TryGetValue(syntheticId, out var command) || command.Environment is null)
        {
            return;
        }

        _loadGeneration++;
        _activeSmartListId = null;
        _activePluginListId = syntheticId;
        _workingList = null;
        RootGroup = null;
        IsDirty = false;
        IsWallOpen = false;
        IsPluginList = true;
        IsReadOnly = true;
        ResetResultState(SmartListTargetKind.Issue);
        ListName = command.Name;
        ListBrush = SeriesCardSample.CoverBrushFor(command.Name);
        Eyebrow = "PLUGIN LIST";
        TotalLabel = "recomputed each time it opens";
        Sentence.Clear();
        NotifyListStateChanged();

        var result = await _pluginHost.RunCommandAsync(command, new CreateBookListHookGlobals { Environment = command.Environment! }).ConfigureAwait(true);

        if (result.ReturnValue is IEnumerable<PluginBookGroup> groups)
        {
            GroupedReviewRows.Clear();
            foreach (var group in groups)
            {
                var books = group.Books.Select(issue => new IssueCardSample
                {
                    Id = issue.Id,
                    SeriesId = issue.SeriesId,
                    Title = string.IsNullOrWhiteSpace(issue.EffectiveNumber()) ? "#?" : $"#{issue.EffectiveNumber()}",
                    IsUnread = issue.LastPageRead is null or 0,
                    CoverBrush = SeriesCardSample.CoverBrushFor(issue.Series?.Name ?? "Unknown"),
                    CoverIssueId = issue.Id,
                    CoverKey = CoverFingerprint.Stem(issue.Id, issue.FilePath, issue.FileSize),
                }).ToList();

                if (books.Count == 0)
                {
                    continue;
                }

                GroupedReviewRows.Add(new PluginGroupRowViewModel(group.Label, books, group.SuggestedKeepIssueId, NotifyGroupedReviewChanged));
            }

            _groupedReviewCommand = command;
            ShowCards([], listChanged: true);
            IsGroupedReviewOpen = true;
            NotifyGroupedReviewChanged();
            RebuildSummaries();
            return;
        }

        var ids = result.ReturnValue is IEnumerable<Issue> issues ? issues.Select(i => i.Id).ToList() : new List<int>();
        _matcher = new SmartListMatcher();
        _cards.Clear();
        ShowCards(SortIds(SmartListTargetKind.Issue, ids, DefaultSort(SmartListTargetKind.Issue)).ToList(), listChanged: true);
        RebuildSummaries();
    }

    public async Task OpenPluginListByKey(string pluginKeyAndCommandKey)
    {
        string[] parts = pluginKeyAndCommandKey.Split('|', 2);
        if (parts.Length != 2)
        {
            return;
        }

        var match = _pluginListCommands.FirstOrDefault(kv => kv.Value.PluginKey == parts[0] && kv.Value.Key == parts[1]);
        if (match.Value is null)
        {
            return;
        }

        await LoadPluginListAsync(match.Key);
    }
}
