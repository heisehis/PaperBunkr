using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public sealed record StageTick(bool IsRead, bool IsNext);

public partial class LibraryScreenViewModel
{
    private const int MaxStageTicks = 28;

    public IReadOnlyList<StageTick> HeroTicks
    {
        get
        {
            if (ContinueHero is not { IssueCount: > 0 } hero)
            {
                return Array.Empty<StageTick>();
            }

            int shown = Math.Min(hero.IssueCount, MaxStageTicks);
            int read = (int)Math.Round((double)(hero.IssueCount - hero.UnreadCount) / hero.IssueCount * shown);
            return Enumerable.Range(0, shown).Select(i => new StageTick(i < read, i == read)).ToList();
        }
    }

    public string ShelfTitle => _activeCollectionId is not null
        ? ActiveCollectionName ?? "Collection"
        : ActiveLens switch
        {
            LibraryLens.Reading => "Reading",
            LibraryLens.Unread => "Unread",
            LibraryLens.Read => "Finished",
            _ => "Everything",
        };

    public IReadOnlyList<SeriesCardSample> BannerFan => Covers.Take(3).ToList();

    public string ReadNextLabel => Covers.FirstOrDefault(c => c.HasContinueReading) is { } next ? $"Read next: {next.Name}" : "Read next";

    internal void RaiseShelf()
    {
        OnPropertyChanged(nameof(ReadNextLabel));
        OnPropertyChanged(nameof(ShelfTitle));
        OnPropertyChanged(nameof(BannerFan));
        OnPropertyChanged(nameof(HeroTicks));
    }

    [RelayCommand]
    private void ReadNextInCollection()
    {
        var next = Covers.FirstOrDefault(c => c.HasContinueReading);
        if (next is not null)
        {
            ContinueReadingCommand.Execute(next);
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPeeking))]
    private string? _peekCoverKey;

    public bool IsPeeking => PeekCoverKey is not null;

    [RelayCommand]
    private void TogglePeek()
    {
        if (PeekCoverKey is not null)
        {
            PeekCoverKey = null;
            return;
        }

        PeekCoverKey = IsSeriesGranularity ? PreviewSeries?.CoverKey : PreviewIssue?.CoverKey;
    }

    [RelayCommand]
    private void ClosePeek() => PeekCoverKey = null;

    internal Action<ToastRequest>? ActionToast { get; set; }

    internal Action<ToastRequest>? CloseActionToast { get; set; }

    private readonly HashSet<int> _justFinished = new();

    internal bool ConsumeJustFinished(int seriesId) => _justFinished.Remove(seriesId);

    internal bool OfferUndoRead(IReadOnlyDictionary<int, int?> before, IReadOnlyCollection<int> seriesIds)
    {
        foreach (int id in seriesIds)
        {
            _justFinished.Add(id);
        }

        if (ActionToast is null || before.Count == 0)
        {
            return false;
        }

        ToastRequest? request = null;
        ICommand undo = new RelayCommand(() =>
        {
            RestoreReadState(before);
            if (request is not null)
            {
                CloseActionToast?.Invoke(request);
            }
        });

        string message = before.Count == 1 ? "Marked 1 issue as read." : $"Marked {before.Count} issues as read.";
        request = new ToastRequest("Marked as read", message, ToastSeverity.Success, new[] { new ToastAction("Undo", undo) }) { Expires = true };
        ActionToast(request);
        return true;
    }

    private void RestoreReadState(IReadOnlyDictionary<int, int?> before)
    {
        using (var context = Services.PaperbunkrDb.CreateContext(includeRemote: true))
        {
            foreach (var (id, page) in before)
            {
                if (context.Issues.Find(id) is { } issue)
                {
                    issue.LastPageRead = page;
                }
            }

            context.SaveChanges();
        }

        _justFinished.Clear();
        Dispatcher.UIThread.Post(ReloadAfterChange);
    }

    private DispatcherTimer? _surpriseTimer;

    private void SpinTo(IReadOnlyList<SeriesCardSample> pool, SeriesCardSample pick)
    {
        _surpriseTimer?.Stop();
        void Land()
        {
            ShowDetailsCommand.Execute(pick);
            _showToast("Tonight", pick.Name);
        }

        if (pool.Count < 3 || !Theming.Motion.MotionPolicy.AllowsMotion(Theming.Motion.MotionRole.Travel))
        {
            Land();
            return;
        }

        int step = 0;
        _surpriseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        _surpriseTimer.Tick += (sender, _) =>
        {
            var timer = (DispatcherTimer)sender!;
            if (++step >= 12)
            {
                timer.Stop();
                Land();
                return;
            }

            PreviewSeries = pool[Random.Shared.Next(pool.Count)];
            timer.Interval = TimeSpan.FromMilliseconds(60 + (step * 14));
        };
        _surpriseTimer.Start();
    }
}
