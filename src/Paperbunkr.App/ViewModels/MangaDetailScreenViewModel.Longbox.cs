using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Paperbunkr.App.ContextMenus;
using Paperbunkr.App.Models;
using Paperbunkr.App.Services;
using Paperbunkr.Data.Entities;
using Paperbunkr.Data.Metadata;

namespace Paperbunkr.App.ViewModels;

public partial class MangaDetailScreenViewModel : IDetailStageSource
{
    private bool _allRead;

    public DetailStageViewModel Stage { get; private set; } = null!;

    public Action<ToastRequest>? ShowToast { get; set; }

    public int? CurrentSeriesId => _seriesId;

    public string ChapterGroupButtonLabel => $"Group: {CreateDetailListOptions(() => { }).GroupBy}";

    private void InitializeStage()
    {
        Stage = new DetailStageViewModel(this, MarkReadFromStage);
        Tabs.Band = Band;
    }

    private void LoadStage(Series series)
    {
        var owned = series.Issues.Where(i => !i.IsPlaceholder).ToList();
        int read = owned.Count(i => i.HasBeenRead());
        _allRead = owned.Count > 0 && read == owned.Count;
        Stage.SeriesName = series.Name;
        Stage.KindLabel = "MANGA";
        Stage.SetProgress(read, owned.Count);
        Stage.MarkLabel = _allRead ? "Mark all unread" : "Mark all read";
        Stage.CanMark = !IsRemoteSeries && owned.Count > 0;
        Stage.TimeLeftLabel = _allRead ? "All caught up" : TimeLeftLabelFor(series);
        int missing = series.Issues.Count(i => i.FileIsMissing);
        Stage.MissingLabel = missing > 0 ? $"{missing:N0} missing" : string.Empty;

        using (var context = PaperbunkrDb.CreateContext(includeRemote: true))
        {
            Stage.SetTrackers(context.TrackingLinks.AsNoTracking()
                .Where(t => t.SeriesId == series.Id && t.LastSyncedIssueNumber != null)
                .OrderBy(t => t.Id)
                .ToList()
                .Select(t => new StageTracker(t.Service.ToString(), $"{t.LastSyncedIssueNumber} / {owned.Count:N0}")));
        }

        Stage.RefreshActions();
    }

    private static string TimeLeftLabelFor(Series series)
    {
        try
        {
            using var context = PaperbunkrDb.CreateContext();
            return TimeLeftFormatter.ToFinishSeries(ReadingPaceResolver.Load(context).TimeToFinishSeries(series.Issues)) ?? string.Empty;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    public IReadOnlyList<ContextMenuEntry> ChapterGroupMenu()
    {
        var options = CreateDetailListOptions(() => { });
        return options.GroupChoices.Select(name => ContextMenuEntry.Item(name, new RelayCommand(() =>
        {
            options.GroupBy = name;
            options.ApplyCommand.Execute(null);
            OnPropertyChanged(nameof(ChapterGroupButtonLabel));
        }), isChecked: name == options.GroupBy)).ToList();
    }

    private void FinishGroups()
    {
        foreach (var group in ChapterGroups)
        {
            var chapters = group.Chapters;
            group.CoverKey = chapters.OrderBy(c => c.NumberSortKey).FirstOrDefault()?.CoverKey;
            group.TotalCount = chapters.Count;
            group.ReadCount = chapters.Count(c => c.IsRead);
            group.ReadCommand = new RelayCommand(() =>
            {
                var next = chapters.OrderBy(c => c.NumberSortKey).FirstOrDefault(c => !c.IsRead && !c.IsMissing)
                    ?? chapters.OrderBy(c => c.NumberSortKey).FirstOrDefault(c => !c.IsMissing);
                if (next is not null)
                {
                    _goToReader(next.Id);
                }
            });
        }

        OnPropertyChanged(nameof(ChapterGroupButtonLabel));
    }

    private void MarkReadFromStage()
    {
        if (_seriesId is int seriesId)
        {
            MarkSeries(seriesId, markRead: !_allRead);
        }
    }

    public void MarkSeries(int seriesId, bool markRead)
    {
        var before = new Dictionary<int, int?>();
        using (var context = PaperbunkrDb.CreateContext(includeRemote: true))
        {
            foreach (var issue in context.Issues.Where(i => i.SeriesId == seriesId).ToList().Where(i => !i.IsPlaceholder))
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
            $"{before.Count:N0} chapters",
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
