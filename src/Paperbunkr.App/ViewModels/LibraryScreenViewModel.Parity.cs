using System;
using System.Linq;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;
using Paperbunkr.Data.Metadata;
using Paperbunkr.Data.Entities;

namespace Paperbunkr.App.ViewModels;

public partial class LibraryScreenViewModel
{
    private int? _stageSeriesId;

    [RelayCommand]
    private void SetStageHero(SeriesCardSample? card)
    {
        if (card is null)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            _stageSeriesId = card.SeriesId;
            RaiseStage();
        });
    }

    private void RaiseStage()
    {
        OnPropertyChanged(nameof(ContinueHero));
        OnPropertyChanged(nameof(ContinueQueue));
        OnPropertyChanged(nameof(HasContinueQueue));
        OnPropertyChanged(nameof(HeroTicks));
        OnPropertyChanged(nameof(HeroTimeLeft));
        OnPropertyChanged(nameof(ShowContinueStrip));
    }

    public string? HeroTimeLeft
    {
        get
        {
            if (ContinueHero?.ContinueReadingIssueId is not int issueId)
            {
                return null;
            }

            try
            {
                using var context = Services.PaperbunkrDb.CreateContext();
                var issue = context.Issues.Find(issueId);
                return issue is null ? null : TimeLeftFormatter.Left(ReadingPaceResolver.Load(context).TimeLeftInIssue(issue));
            }
            catch (Microsoft.Data.Sqlite.SqliteException)
            {
                return null;
            }
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowContinueStrip))]
    private bool _isStageHidden;

    [RelayCommand]
    private void ToggleStage()
    {
        CloseDropdownLater();
        IsStageHidden = !IsStageHidden;
    }

    private const double LargeCovers = 1.0;
    private const double SmallCovers = 0.8;

    [RelayCommand]
    private void ToggleCoverSize()
    {
        CloseDropdownLater();
        GridDensity = GridDensity > 0.9 ? SmallCovers : LargeCovers;
    }

    internal Action? NewsprintRequested { get; set; }

    internal Action? CalmMotionRequested { get; set; }

    [RelayCommand]
    private void ToggleNewsprint()
    {
        CloseDropdownLater();
        NewsprintRequested?.Invoke();
    }

    [RelayCommand]
    private void ToggleCalmMotion()
    {
        CloseDropdownLater();
        CalmMotionRequested?.Invoke();
    }

    [ObservableProperty]
    private bool _isShortcutSheetOpen;

    [RelayCommand]
    private void ShowShortcutSheet()
    {
        CloseDropdownLater();
        IsShortcutSheetOpen = true;
    }

    [RelayCommand]
    private void CloseShortcutSheet() => IsShortcutSheetOpen = false;

    private SeriesCardSample? FocusedSeries => IsSeriesGranularity ? PreviewSeries : null;

    [RelayCommand]
    private void ReadFocused()
    {
        if (FocusedSeries is { } series)
        {
            if (series.HasContinueReading)
            {
                ContinueReadingCommand.Execute(series);
            }
            else
            {
                SelectCardCommand.Execute(series);
            }
        }
        else if (PreviewIssue is { } issue)
        {
            IssueList.OpenIssueCommand.Execute(issue);
        }
    }

    [RelayCommand]
    private void MarkFocusedRead()
    {
        if (HasAnySelection)
        {
            MarkSelectionReadCommand.Execute(null);
        }
        else if (FocusedSeries is not null)
        {
            MarkPreviewSeriesReadCommand.Execute(null);
        }
        else if (PreviewIssue is { } issue)
        {
            MarkPreviewIssueReadCommand.Execute(issue.Id);
        }
    }

    [RelayCommand]
    private void SelectFocused()
    {
        if (FocusedSeries is { } series)
        {
            ToggleSeriesSelection(series, isShiftHeld: false);
        }
        else if (PreviewIssue is { } issue)
        {
            ToggleIssueSelection(issue, isShiftHeld: false);
        }
    }

    public string ShelfCaption => $"{ResultSummary} · {ActiveSortLabel}";

    internal void PeekAt(object? card) => PeekCoverKey = card switch
    {
        SeriesCardSample series => series.CoverKey,
        IssueListRow issue => issue.CoverKey,
        _ => null,
    };
}
