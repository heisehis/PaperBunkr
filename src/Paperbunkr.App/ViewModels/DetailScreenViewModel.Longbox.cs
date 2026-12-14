using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class DetailScreenViewModel : IDetailStageSource
{
    private string? _focusedTitle;
    private bool _allRead;

    public DetailStageViewModel Stage { get; private set; } = null!;

    public Action<ToastRequest>? ShowToast { get; set; }

    public int? CurrentSeriesId => _seriesId;

    private void InitializeStage(Action<int>? onQuickRate)
    {
        Stage = new DetailStageViewModel(this, MarkReadFromStage, () => Tabs.ClearSelectionCommand.Execute(null), () =>
        {
            if (_focusedIssueId is int id)
            {
                onQuickRate?.Invoke(id);
            }
        });
        Tabs.Band = Band;
        Tabs.Missing.PropertyChanged += OnMissingChanged;
    }

    private void OnMissingChanged(object? sender, PropertyChangedEventArgs e) => RefreshMissingLabel();

    private void RefreshMissingLabel()
    {
        int missing = Tabs.Missing.IsTracked ? Tabs.Missing.MissingCount : 0;
        Stage.MissingLabel = missing > 0 ? $"{missing:N0} missing" : string.Empty;
    }

    private void LoadStage(Series series)
    {
        var owned = series.Issues.Where(i => !i.IsPlaceholder).ToList();
        int read = owned.Count(i => i.HasBeenRead());
        _allRead = owned.Count > 0 && read == owned.Count;
        _focusedTitle = null;
        Stage.SeriesName = series.Name;
        Stage.KindLabel = "COMIC SERIES";
        Stage.SetProgress(read, owned.Count);
        Stage.TimeLeftLabel = _allRead
            ? "All caught up"
            : TimeLeftFormatter.ToFinishSeries(LoadReadingPace().TimeToFinishSeries(series.Issues)) ?? string.Empty;
        Stage.SetTrackers(LoadStageTrackers(series.Id, owned.Count));
        RefreshStageFocus(null);
        RefreshMissingLabel();
        Tabs.SetNextUp(_continueIssueId);
        OnPropertyChanged(nameof(HeaderTitle));
        Stage.RefreshActions();
    }

    private static IReadOnlyList<StageTracker> LoadStageTrackers(int seriesId, int total)
    {
        using var context = PaperbunkrDb.CreateContext(includeRemote: true);
        return context.TrackingLinks.AsNoTracking()
            .Where(t => t.SeriesId == seriesId && t.LastSyncedIssueNumber != null)
            .OrderBy(t => t.Id)
            .ToList()
            .Select(t => new StageTracker(t.Service.ToString(), $"{t.LastSyncedIssueNumber} / {total:N0}"))
            .ToList();
    }

    private void RefreshStageFocus(Issue? issue)
    {
        bool focused = issue is not null;
        Stage.IsIssueFocused = focused;
        if (issue is null)
        {
            _focusedTitle = null;
            Stage.FocusLabel = string.Empty;
            Stage.MarkLabel = _allRead ? "Mark all unread" : "Mark all read";
        }
        else
        {
            string? number = issue.EffectiveNumber();
            _focusedTitle = string.IsNullOrWhiteSpace(issue.EffectiveTitle())
                ? string.IsNullOrWhiteSpace(number) ? SeriesTitle : $"{SeriesTitle} #{number}"
                : issue.EffectiveTitle();
            Stage.FocusLabel = string.Join("  ·  ", new[]
            {
                string.IsNullOrWhiteSpace(number) ? string.Empty : $"ISSUE #{number}",
                issue.ReleasedTime?.ToString("MMM yyyy").ToUpperInvariant() ?? string.Empty,
            }.Where(s => s.Length > 0));
            Stage.MarkLabel = issue.HasBeenRead() ? "Mark unread" : "Mark read";
        }

        Stage.CanMark = !IsRemoteSeries;
        OnPropertyChanged(nameof(HeaderTitle));
    }

    private void MarkReadFromStage()
    {
        if (_seriesId is not int seriesId)
        {
            return;
        }

        if (_focusedIssueId is int focusedId)
        {
            var card = Tabs.Issues.Concat(Tabs.Specials).FirstOrDefault(c => c.Id == focusedId);
            if (card is null)
            {
                return;
            }

            if (card.IsRead)
            {
                Tabs.MarkIssueUnreadCommand.Execute(card);
            }
            else
            {
                Tabs.MarkIssueReadCommand.Execute(card);
            }

            return;
        }

        MarkSeries(seriesId, markRead: !_allRead);
    }

    public void MarkSeries(int seriesId, bool markRead)
    {
        var before = new Dictionary<int, int?>();
        using (var context = PaperbunkrDb.CreateContext(includeRemote: true))
        {
            var issues = context.Issues.Where(i => i.SeriesId == seriesId).ToList().Where(i => !i.IsPlaceholder).ToList();
            foreach (var issue in issues)
            {
                before[issue.Id] = issue.LastPageRead;
                if (markRead)
                {
                    IssueReadStateResolver.MarkAsRead(issue);
                }
                else
                {
                    IssueReadStateResolver.MarkAsUnread(issue);
                }
            }

            context.SaveChanges();
        }

        if (markRead)
        {
            _ = _trackerAutoSync.OnIssuesMarkedReadAsync(new[] { seriesId });
        }

        ReloadCurrentSeries();
        ShowToast?.Invoke(new ToastRequest(
            markRead ? "Marked all read" : "Marked all unread",
            $"{before.Count:N0} issues",
            Actions: new[] { new ToastAction("Undo", new RelayCommand(() => RestoreReadState(before))) }));
    }

    private void RestoreReadState(IReadOnlyDictionary<int, int?> before)
    {
        using (var context = PaperbunkrDb.CreateContext(includeRemote: true))
        {
            var ids = before.Keys.ToList();
            foreach (var issue in context.Issues.Where(i => ids.Contains(i.Id)).ToList())
            {
                issue.LastPageRead = before[issue.Id];
            }

            context.SaveChanges();
        }

        ReloadCurrentSeries();
    }
}
