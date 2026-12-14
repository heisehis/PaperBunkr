using CommunityToolkit.Mvvm.Input;
using Paperbunkr.App.Models;

namespace Paperbunkr.App.ViewModels;

public partial class LibraryScreenViewModel
{
    partial void OnPreviewSeriesChanged(SeriesCardSample? oldValue, SeriesCardSample? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsPreviewed = false;
        }

        if (newValue is not null)
        {
            newValue.IsPreviewed = IsLibraryPreviewPanelVisible;
        }
    }

    partial void OnPreviewIssueChanged(IssueListRow? oldValue, IssueListRow? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsPreviewed = false;
        }

        if (newValue is not null)
        {
            newValue.IsPreviewed = IsLibraryPreviewPanelVisible;
        }
    }

    private void MarkPreviewed()
    {
        if (PreviewSeries is { } series)
        {
            series.IsPreviewed = IsLibraryPreviewPanelVisible;
        }

        if (PreviewIssue is { } issue)
        {
            issue.IsPreviewed = IsLibraryPreviewPanelVisible;
        }
    }

    [RelayCommand]
    private void ShowDetails(object? card)
    {
        switch (card)
        {
            case SeriesCardSample series:
                ClearPreviewDrill();
                PreviewSeries = series;
                break;
            case IssueListRow issue:
                ClearPreviewDrill();
                PreviewIssue = issue;
                break;
            default:
                return;
        }

        IsLibraryPreviewPanelVisible = true;
    }
}
